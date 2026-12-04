using HabitTracker.Domain;
using HabitTracker.Web.Browser;
using HabitTracker.Web.Storage;

namespace HabitTracker.Web.Services;

/// <summary>Holds the habit log and the date on screen, and applies user commands to them (ADR-0006).</summary>
public sealed class HabitTrackerService(IHabitStore store, TimeProvider timeProvider, IAppFocusEvents focusEvents)
    : IDisposable
{
    private bool _initialized;

    public HabitLog Log { get; private set; } = HabitLog.Empty;

    public DateOnly DisplayedDate { get; private set; } = timeProvider.GetLocalToday();

    public DateChangeNotice? Notice { get; private set; }

    public DailyProgress Progress => Log.ProgressOn(DisplayedDate);

    public event Action? Changed;

    public async Task InitializeAsync()
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;
        Log = await store.LoadAsync();
        focusEvents.FocusRegained += RefreshDisplayedDate;
        await focusEvents.StartAsync();
        Changed?.Invoke();
    }

    public bool IsDone(Habit habit) => Log.IsCompleted(habit.Id, DisplayedDate);

    public bool CanToggle(Habit habit) => habit.IsActiveOn(DisplayedDate);

    public async Task<AddHabitOutcome> AddHabitAsync(string name)
    {
        Notice = null;
        var today = timeProvider.GetLocalToday();

        var result = Log.AddHabit(name, today);
        if (result.Outcome == AddHabitOutcome.Added)
        {
            Log = result.Log;
            await store.SaveAsync(Log);
        }

        DisplayedDate = today;
        Changed?.Invoke();
        return result.Outcome;
    }

    /// <summary>Toggles the date on screen, even if the real date has moved on since (US-03 AC6).</summary>
    public async Task ToggleAsync(HabitId habitId)
    {
        Notice = null;
        var today = timeProvider.GetLocalToday();
        var shownDate = DisplayedDate;

        var result = Log.Toggle(habitId, shownDate, today);
        var saved = result.Outcome == ToggleOutcome.Toggled;
        if (saved)
        {
            Log = result.Log;
            await store.SaveAsync(Log);
        }

        if (shownDate != today)
        {
            DisplayedDate = today;
            Notice = new DateChangeNotice(shownDate, today, saved);
        }

        Changed?.Invoke();
    }

    public void DismissNotice()
    {
        Notice = null;
        Changed?.Invoke();
    }

    public void Dispose() => focusEvents.FocusRegained -= RefreshDisplayedDate;

    private void RefreshDisplayedDate()
    {
        var today = timeProvider.GetLocalToday();
        if (today == DisplayedDate)
        {
            return;
        }

        DisplayedDate = today;
        Notice = null; // Its "It's now ..." date is out of date.
        Changed?.Invoke();
    }
}
