using HabitTracker.Domain;
using HabitTracker.Tests;
using HabitTracker.Web.Services;

namespace HabitTracker.Web.Tests;

/// <summary>US-06 (weekly progress) and US-07 (backfill).</summary>
public class HabitTrackerServiceWeekTests
{
    private static readonly DateOnly Monday = new(2026, 11, 30);
    private static readonly DateOnly Wednesday = new(2026, 12, 2);
    private static readonly DateOnly Thursday = new(2026, 12, 3);
    private static readonly DateOnly NextMonday = new(2026, 12, 7);

    private readonly InMemoryHabitStore _store = new();
    private readonly TestTimeProvider _time = TestTimeProvider.AtMiddayOn(Monday);
    private readonly FakeAppFocusEvents _focusEvents = new();
    private readonly HabitTrackerService _service;

    public HabitTrackerServiceWeekTests()
    {
        _service = new HabitTrackerService(_store, _time, _focusEvents);
    }

    private async Task<Habit> AddHabitOnMondayThenMoveToThursdayAsync()
    {
        await _service.AddHabitAsync("Read");
        _time.SetMiddayOn(Thursday);
        _focusEvents.RaiseFocusRegained();
        return _service.Log.Habits.Single();
    }

    [Fact]
    public async Task The_displayed_week_is_the_week_of_the_displayed_date()
    {
        await AddHabitOnMondayThenMoveToThursdayAsync();

        Assert.Equal(Week.DaysContaining(Thursday), _service.DisplayedWeek);
    }

    [Fact]
    public async Task Backfilling_a_day_this_week_saves_it_and_updates_week_progress()
    {
        var habit = await AddHabitOnMondayThenMoveToThursdayAsync();

        await _service.ToggleAsync(habit.Id, Wednesday);

        Assert.Equal(DayState.Completed, _service.StateOn(habit, Wednesday));
        Assert.True((await _store.LoadAsync()).Log.IsCompleted(habit.Id, Wednesday));
        Assert.Equal(new WeekProgress(1, 4), _service.WeekProgressFor(habit));
        Assert.Equal(new WeekProgress(1, 4), _service.WeekProgress);
        Assert.Null(_service.Notice);
    }

    [Fact]
    public async Task Tapping_a_backfilled_day_again_uncompletes_it()
    {
        var habit = await AddHabitOnMondayThenMoveToThursdayAsync();
        await _service.ToggleAsync(habit.Id, Wednesday);

        await _service.ToggleAsync(habit.Id, Wednesday);

        Assert.Equal(DayState.Missed, _service.StateOn(habit, Wednesday));
    }

    [Fact]
    public async Task Toggling_today_from_the_week_matches_the_today_view()
    {
        var habit = await AddHabitOnMondayThenMoveToThursdayAsync();

        await _service.ToggleAsync(habit.Id, Thursday);

        Assert.True(_service.IsDone(habit));
        Assert.Equal(new DailyProgress(1, 1), _service.Progress);
    }

    [Fact]
    public async Task Future_days_and_days_before_creation_cannot_be_toggled()
    {
        var habit = await AddHabitOnMondayThenMoveToThursdayAsync();

        Assert.False(_service.CanToggle(habit, Monday.AddDays(-1)));
        Assert.False(_service.CanToggle(habit, Thursday.AddDays(1)));
        Assert.True(_service.CanToggle(habit, Monday));
        Assert.True(_service.CanToggle(habit, Thursday));
    }

    [Fact]
    public async Task A_tap_on_a_future_day_changes_nothing()
    {
        var habit = await AddHabitOnMondayThenMoveToThursdayAsync();

        await _service.ToggleAsync(habit.Id, Thursday.AddDays(1));

        Assert.Empty(_service.Log.Completions);
        Assert.Null(_service.Notice);
    }

    [Fact]
    public async Task A_tap_after_midnight_applies_to_the_tapped_day_then_refreshes_with_a_message()
    {
        var habit = await AddHabitOnMondayThenMoveToThursdayAsync();
        _time.SetMiddayOn(NextMonday);

        await _service.ToggleAsync(habit.Id, Wednesday);

        Assert.True(_service.Log.IsCompleted(habit.Id, Wednesday));
        Assert.Equal(NextMonday, _service.DisplayedDate);
        Assert.Equal(Week.DaysContaining(NextMonday), _service.DisplayedWeek);
        Assert.Equal(new DateChangeNotice(Wednesday, NextMonday, Saved: true), _service.Notice);
    }

    [Fact]
    public async Task A_tap_after_midnight_on_a_day_that_left_the_editable_window_is_ignored_with_a_message()
    {
        var habit = await AddHabitOnMondayThenMoveToThursdayAsync();
        var oneDayTooLate = Monday.AddDays(HabitLog.EditableWindowDays + 1);
        _time.SetMiddayOn(oneDayTooLate);

        await _service.ToggleAsync(habit.Id, Monday);

        Assert.False(_service.Log.IsCompleted(habit.Id, Monday));
        Assert.Equal(oneDayTooLate, _service.DisplayedDate);
        Assert.Equal(new DateChangeNotice(Monday, oneDayTooLate, Saved: false), _service.Notice);
    }

    [Fact]
    public async Task Week_progress_includes_today_before_it_is_done()
    {
        var habit = await AddHabitOnMondayThenMoveToThursdayAsync();

        Assert.Equal(DayState.TodayNotDone, _service.StateOn(habit, Thursday));
        Assert.Equal(new WeekProgress(0, 4), _service.WeekProgressFor(habit));
    }
}
