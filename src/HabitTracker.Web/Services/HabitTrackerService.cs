using HabitTracker.Domain;
using HabitTracker.Web.Browser;
using HabitTracker.Web.Storage;

namespace HabitTracker.Web.Services;

/// <summary>Holds the habit log and the date on screen, and applies user commands to them (ADR-0006).</summary>
public sealed class HabitTrackerService : IDisposable
{
    private readonly IHabitStore _store;
    private readonly TimeProvider _timeProvider;
    private readonly IAppFocusEvents _focusEvents;
    private Task? _initialization;

    public HabitTrackerService(IHabitStore store, TimeProvider timeProvider, IAppFocusEvents focusEvents)
    {
        _store = store;
        _timeProvider = timeProvider;
        _focusEvents = focusEvents;
        DisplayedDate = timeProvider.GetLocalToday();
        _focusEvents.FocusRegained += RefreshDisplayedDate;
    }

    public HabitLog Log { get; private set; } = HabitLog.Empty;

    public DateOnly DisplayedDate { get; private set; }

    public DateChangeNotice? Notice { get; private set; }

    public DailyProgress Progress => Log.ProgressOn(DisplayedDate);

    /// <summary>Monday to Sunday of the week containing the displayed date (US-06).</summary>
    public IReadOnlyList<DateOnly> DisplayedWeek => Week.DaysContaining(DisplayedDate);

    public WeekProgress WeekProgress => Log.WeekProgress(DisplayedDate);

    /// <summary>False until the stored data has been loaded, so the empty state doesn't flash.</summary>
    public bool IsLoaded { get; private set; }

    public LoadStatus? LoadStatus { get; private set; }

    /// <summary>Corrupt-data backups to offer for download (US-04 AC3, AC7).</summary>
    public IReadOnlyList<StoredBackup> Backups { get; private set; } = [];

    /// <summary>Shows the "changes won't be saved" warning (US-04 AC4, AC9, AC10).</summary>
    public bool ChangesAreNotSaved { get; private set; }

    public event Action? Changed;

    /// <summary>Loads once, even if called concurrently. If loading fails, the next call tries again.</summary>
    public Task InitializeAsync()
    {
        if (_initialization is null || _initialization.IsFaulted)
        {
            _initialization = LoadAndListenAsync();
        }
        return _initialization;
    }

    public bool IsDone(Habit habit) => Log.IsCompleted(habit.Id, DisplayedDate);

    public bool IsPaused(Habit habit) => Log.IsPaused(habit.Id);

    /// <summary>False only when the clock has gone back to before the habit was created (US-03 AC7).</summary>
    public bool HasStarted(Habit habit) => habit.IsActiveOn(DisplayedDate);

    public bool CanToggle(Habit habit) => Log.CanToggle(habit, DisplayedDate, DisplayedDate);

    public bool CanToggle(Habit habit, DateOnly day) => Log.CanToggle(habit, day, DisplayedDate);

    public DayState StateOn(Habit habit, DateOnly day) => Log.StateOn(habit, day, DisplayedDate);

    public WeekProgress WeekProgressFor(Habit habit) => Log.WeekProgressFor(habit, DisplayedDate);

    public MonthProgress MonthProgressFor(Habit habit, DateOnly month) => Log.MonthProgressFor(habit, month, DisplayedDate);

    public HabitStats StatsFor(Habit habit) => Log.StatsFor(habit, DisplayedDate);

    /// <summary>The months the habit's history can show, up to the month of the displayed date (US-08 AC2).</summary>
    public HistoryMonths HistoryMonthsFor(Habit habit) => HistoryMonths.For(habit, DisplayedDate);

    public async Task<AddHabitOutcome> AddHabitAsync(string name)
    {
        Notice = null;
        var today = _timeProvider.GetLocalToday();

        var result = Log.AddHabit(name, today);
        if (result.Outcome == AddHabitOutcome.Added)
        {
            Log = result.Log;
            await SaveAsync();
        }

        DisplayedDate = today;
        Changed?.Invoke();
        return result.Outcome;
    }

    /// <summary>Toggles the date on screen, even if the real date has moved on since (US-03 AC6).</summary>
    public Task ToggleAsync(HabitId habitId) => ToggleAsync(habitId, DisplayedDate);

    /// <summary>
    /// Toggles a day the user tapped, e.g. in the week view (US-07). If the real date has moved on since the
    /// screen was drawn, it then refreshes with the same message as a stale tap on today (US-03 AC6, ADR-0009).
    /// </summary>
    public async Task ToggleAsync(HabitId habitId, DateOnly day)
    {
        Notice = null;
        var today = _timeProvider.GetLocalToday();
        var shownDate = DisplayedDate;

        var result = Log.Toggle(habitId, day, today);
        var saved = result.Outcome == ToggleOutcome.Toggled;
        if (saved)
        {
            Log = result.Log;
            await SaveAsync();
        }

        if (shownDate != today)
        {
            DisplayedDate = today;
            // A shown date later than today means the clock went back: no message (US-03 AC7).
            Notice = shownDate < today ? new DateChangeNotice(day, today, saved) : null;
        }

        Changed?.Invoke();
    }

    /// <summary>Deletes the habit and its history (US-05). A repeated delete, e.g. from a double tap, does nothing.</summary>
    public async Task DeleteHabitAsync(HabitId habitId)
    {
        Notice = null;
        DisplayedDate = _timeProvider.GetLocalToday();

        var log = Log.DeleteHabit(habitId);
        if (!ReferenceEquals(log, Log))
        {
            Log = log;
            await SaveAsync();
        }

        Changed?.Invoke();
    }

    /// <summary>Pauses the habit from today (US-11 AC2). Pausing a paused habit, e.g. from a double tap, does nothing.</summary>
    public Task PauseAsync(HabitId habitId) => ChangeFromTodayAsync((log, today) => log.Pause(habitId, today));

    /// <summary>Resumes the habit from today (US-11 AC2). Resuming an active habit does nothing.</summary>
    public Task ResumeAsync(HabitId habitId) => ChangeFromTodayAsync((log, today) => log.Resume(habitId, today));

    /// <summary>Replaces all habits and completions with a checked backup (US-10 AC2).</summary>
    public async Task ImportAsync(HabitLog log)
    {
        Notice = null;
        DisplayedDate = _timeProvider.GetLocalToday();
        Log = log;
        await SaveAsync();
        Changed?.Invoke();
    }

    /// <summary>Deletes the corrupt-data backups on offer, which hides the message about them (US-10 AC6).</summary>
    /// <returns>False if they couldn't all be deleted; they're still offered then.</returns>
    public async Task<bool> DeleteBackupsAsync()
    {
        // Until the first save, the corrupt data is still stored and the next load would back it up again.
        // Replacing it is safe: its only other copy is the backup being deleted.
        if (LoadStatus == Storage.LoadStatus.Corrupt)
        {
            await SaveAsync();
            if (ChangesAreNotSaved)
            {
                Changed?.Invoke();
                return false;
            }
        }

        var deleted = await _store.DeleteBackupsAsync(Backups);
        if (deleted)
        {
            Backups = [];
            Changed?.Invoke();
        }
        return deleted;
    }

    public void DismissNotice()
    {
        Notice = null;
        DisplayedDate = _timeProvider.GetLocalToday();
        Changed?.Invoke();
    }

    public void Dispose() => _focusEvents.FocusRegained -= RefreshDisplayedDate;

    private async Task LoadAndListenAsync()
    {
        var result = await _store.LoadAsync();
        Log = result.Log;
        LoadStatus = result.Status;
        Backups = result.Backups;
        ChangesAreNotSaved = !result.CanSave;
        IsLoaded = true;
        await _focusEvents.StartAsync();
        Changed?.Invoke();
    }

    /// <summary>Applies a change dated by the real today, then refreshes to it, as adding a habit does (US-01 AC6).</summary>
    private async Task ChangeFromTodayAsync(Func<HabitLog, DateOnly, HabitLog> change)
    {
        Notice = null;
        var today = _timeProvider.GetLocalToday();
        DisplayedDate = today;

        var log = change(Log, today);
        if (!ReferenceEquals(log, Log))
        {
            Log = log;
            await SaveAsync();
        }

        Changed?.Invoke();
    }

    /// <summary>A failed save keeps the change on screen and tries again on the next change (US-04 AC10).</summary>
    private async Task SaveAsync() => ChangesAreNotSaved = !await _store.SaveAsync(Log);

    private void RefreshDisplayedDate()
    {
        var today = _timeProvider.GetLocalToday();
        if (today == DisplayedDate)
        {
            return;
        }

        DisplayedDate = today;
        Notice = null; // Its "It's now ..." date is out of date.
        Changed?.Invoke();
    }
}
