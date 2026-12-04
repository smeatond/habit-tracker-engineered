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

    public bool CanToggle(Habit habit) => habit.IsActiveOn(DisplayedDate);

    public async Task<AddHabitOutcome> AddHabitAsync(string name)
    {
        Notice = null;
        var today = _timeProvider.GetLocalToday();

        var result = Log.AddHabit(name, today);
        if (result.Outcome == AddHabitOutcome.Added)
        {
            Log = result.Log;
            await _store.SaveAsync(Log);
        }

        DisplayedDate = today;
        Changed?.Invoke();
        return result.Outcome;
    }

    /// <summary>Toggles the date on screen, even if the real date has moved on since (US-03 AC6).</summary>
    public async Task ToggleAsync(HabitId habitId)
    {
        Notice = null;
        var today = _timeProvider.GetLocalToday();
        var shownDate = DisplayedDate;

        var result = Log.Toggle(habitId, shownDate, today);
        var saved = result.Outcome == ToggleOutcome.Toggled;
        if (saved)
        {
            Log = result.Log;
            await _store.SaveAsync(Log);
        }

        if (shownDate != today)
        {
            DisplayedDate = today;
            // A shown date later than today means the clock went back: no message (US-03 AC7).
            Notice = shownDate < today ? new DateChangeNotice(shownDate, today, saved) : null;
        }

        Changed?.Invoke();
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
        Log = await _store.LoadAsync();
        await _focusEvents.StartAsync();
        Changed?.Invoke();
    }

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
