using HabitTracker.Domain;
using HabitTracker.Tests;
using HabitTracker.Web.Services;

namespace HabitTracker.Web.Tests;

public class HabitTrackerServiceTests
{
    private static readonly DateOnly Thursday = new(2026, 12, 3);
    private static readonly DateOnly Friday = new(2026, 12, 4);

    private readonly InMemoryHabitStore _store = new();
    private readonly TestTimeProvider _time = TestTimeProvider.AtMiddayOn(Thursday);
    private readonly FakeAppFocusEvents _focusEvents = new();
    private readonly HabitTrackerService _service;

    public HabitTrackerServiceTests()
    {
        _service = new HabitTrackerService(_store, _time, _focusEvents);
    }

    private async Task<Habit> AddHabitAsync(string name)
    {
        await _service.AddHabitAsync(name);
        return _service.Log.Habits.Single(h => h.Name == name);
    }

    [Fact]
    public void The_displayed_date_starts_as_today()
    {
        Assert.Equal(Thursday, _service.DisplayedDate);
    }

    [Fact]
    public async Task Initialize_loads_the_store_and_starts_listening_for_focus()
    {
        await _store.SaveAsync(HabitLog.Empty.AddHabit("Read", Thursday).Log);

        await _service.InitializeAsync();

        Assert.Single(_service.Log.Habits);
        Assert.True(_focusEvents.Started);
    }

    [Fact]
    public async Task Adding_a_habit_saves_it()
    {
        var outcome = await _service.AddHabitAsync("Read");

        Assert.Equal(AddHabitOutcome.Added, outcome);
        Assert.Single((await _store.LoadAsync()).Log.Habits);
    }

    [Fact]
    public async Task A_rejected_habit_is_not_saved()
    {
        await AddHabitAsync("Read");

        var outcome = await _service.AddHabitAsync(" read ");

        Assert.Equal(AddHabitOutcome.Duplicate, outcome);
        Assert.Single((await _store.LoadAsync()).Log.Habits);
    }

    [Fact]
    public async Task Toggling_today_saves_the_completion_and_updates_progress()
    {
        var habit = await AddHabitAsync("Read");

        await _service.ToggleAsync(habit.Id);

        Assert.True(_service.IsDone(habit));
        Assert.True((await _store.LoadAsync()).Log.IsCompleted(habit.Id, Thursday));
        Assert.Equal(new DailyProgress(1, 1), _service.Progress);
        Assert.Null(_service.Notice);
    }

    [Fact]
    public async Task Commands_raise_changed()
    {
        var changes = 0;
        _service.Changed += () => changes++;

        var habit = await AddHabitAsync("Read");
        await _service.ToggleAsync(habit.Id);

        Assert.Equal(2, changes);
    }

    [Fact]
    public async Task A_tap_after_midnight_applies_to_the_date_on_screen_then_refreshes()
    {
        var habit = await AddHabitAsync("Read");
        await _service.AddHabitAsync("Run");
        _time.SetMiddayOn(Friday);

        await _service.ToggleAsync(habit.Id);

        Assert.True(_service.Log.IsCompleted(habit.Id, Thursday));
        Assert.False(_service.Log.IsCompleted(habit.Id, Friday));
        Assert.Equal(Friday, _service.DisplayedDate);
        Assert.Equal(new DateChangeNotice(Thursday, Friday, Saved: true), _service.Notice);
    }

    [Fact]
    public async Task A_tap_on_a_date_outside_the_editable_window_is_ignored_then_refreshes()
    {
        var habit = await AddHabitAsync("Read");
        var nineDaysLater = Thursday.AddDays(HabitLog.EditableWindowDays + 1);
        _time.SetMiddayOn(nineDaysLater);

        await _service.ToggleAsync(habit.Id);

        Assert.False(_service.Log.IsCompleted(habit.Id, Thursday));
        Assert.Equal(nineDaysLater, _service.DisplayedDate);
        Assert.Equal(new DateChangeNotice(Thursday, nineDaysLater, Saved: false), _service.Notice);
    }

    [Fact]
    public async Task The_next_action_clears_the_notice()
    {
        var habit = await AddHabitAsync("Read");
        _time.SetMiddayOn(Friday);
        await _service.ToggleAsync(habit.Id);

        await _service.ToggleAsync(habit.Id);

        Assert.Null(_service.Notice);
    }

    [Fact]
    public async Task Dismissing_clears_the_notice()
    {
        var habit = await AddHabitAsync("Read");
        _time.SetMiddayOn(Friday);
        await _service.ToggleAsync(habit.Id);

        _service.DismissNotice();

        Assert.Null(_service.Notice);
    }

    [Fact]
    public async Task A_habit_added_while_the_screen_shows_yesterday_is_created_today_and_refreshes()
    {
        _time.SetMiddayOn(Friday);

        var habit = await AddHabitAsync("Read");

        Assert.Equal(Friday, habit.CreatedOn);
        Assert.Equal(Friday, _service.DisplayedDate);
        Assert.Null(_service.Notice);
    }

    [Fact]
    public async Task Regaining_focus_after_midnight_updates_the_displayed_date()
    {
        await _service.InitializeAsync();
        var changes = 0;
        _service.Changed += () => changes++;
        _time.SetMiddayOn(Friday);

        _focusEvents.RaiseFocusRegained();

        Assert.Equal(Friday, _service.DisplayedDate);
        Assert.Equal(1, changes);
    }

    [Fact]
    public async Task Initialize_loads_once_when_called_concurrently()
    {
        var store = new FailingOnceHabitStore();
        var service = new HabitTrackerService(store, _time, _focusEvents);
        await Assert.ThrowsAsync<InvalidOperationException>(service.InitializeAsync);
        var loadsBefore = store.LoadCount;

        await Task.WhenAll(service.InitializeAsync(), service.InitializeAsync());

        Assert.Equal(loadsBefore + 1, store.LoadCount);
    }

    [Fact]
    public async Task Initialize_can_be_retried_after_a_failed_load()
    {
        var store = new FailingOnceHabitStore();
        await store.SaveAsync(HabitLog.Empty.AddHabit("Read", Thursday).Log);
        var service = new HabitTrackerService(store, _time, _focusEvents);

        await Assert.ThrowsAsync<InvalidOperationException>(service.InitializeAsync);
        Assert.False(_focusEvents.Started);

        await service.InitializeAsync();

        Assert.Single(service.Log.Habits);
        Assert.True(_focusEvents.Started);
    }

    [Fact]
    public async Task A_tap_after_the_clock_goes_back_refreshes_without_a_message()
    {
        var habit = await AddHabitAsync("Read");
        _time.SetMiddayOn(Thursday.AddDays(-1));

        await _service.ToggleAsync(habit.Id);

        Assert.False(_service.Log.IsCompleted(habit.Id, Thursday));
        Assert.Equal(Thursday.AddDays(-1), _service.DisplayedDate);
        Assert.Null(_service.Notice);
    }

    [Fact]
    public async Task Dismissing_after_midnight_refreshes_to_the_new_today()
    {
        var habit = await AddHabitAsync("Read");
        _time.SetMiddayOn(Friday);
        await _service.ToggleAsync(habit.Id);
        _time.SetMiddayOn(Friday.AddDays(1));

        _service.DismissNotice();

        Assert.Equal(Friday.AddDays(1), _service.DisplayedDate);
        Assert.Null(_service.Notice);
    }

    [Fact]
    public async Task Regaining_focus_on_a_later_day_clears_an_out_of_date_notice()
    {
        await _service.InitializeAsync();
        var habit = await AddHabitAsync("Read");
        _time.SetMiddayOn(Friday);
        await _service.ToggleAsync(habit.Id);
        _time.SetMiddayOn(Friday.AddDays(1));

        _focusEvents.RaiseFocusRegained();

        Assert.Null(_service.Notice);
    }

    [Fact]
    public async Task Regaining_focus_on_the_same_day_keeps_the_notice()
    {
        await _service.InitializeAsync();
        var habit = await AddHabitAsync("Read");
        _time.SetMiddayOn(Friday);
        await _service.ToggleAsync(habit.Id);

        _focusEvents.RaiseFocusRegained();

        Assert.NotNull(_service.Notice);
    }

    [Fact]
    public async Task Regaining_focus_on_the_same_day_changes_nothing()
    {
        await _service.InitializeAsync();
        var changes = 0;
        _service.Changed += () => changes++;

        _focusEvents.RaiseFocusRegained();

        Assert.Equal(0, changes);
    }

    [Fact]
    public async Task When_the_clock_goes_back_before_creation_the_habit_cannot_be_toggled()
    {
        await _service.InitializeAsync();
        var habit = await AddHabitAsync("Read");
        _time.SetMiddayOn(Thursday.AddDays(-1));

        _focusEvents.RaiseFocusRegained();

        Assert.False(_service.CanToggle(habit));
        Assert.Single(_service.Log.Habits);
    }

    [Fact]
    public async Task Deleting_removes_the_habit_and_its_history_and_saves()
    {
        var read = await AddHabitAsync("Read");
        var run = await AddHabitAsync("Run");
        await _service.ToggleAsync(read.Id);
        await _service.ToggleAsync(run.Id);

        await _service.DeleteHabitAsync(read.Id);

        Assert.Equal([run], _service.Log.Habits);
        Assert.Equal(new DailyProgress(1, 1), _service.Progress);
        var saved = (await _store.LoadAsync()).Log;
        Assert.Equal([run], saved.Habits);
        Assert.DoesNotContain(saved.Completions, c => c.HabitId == read.Id);
    }

    [Fact]
    public async Task Deleting_raises_changed()
    {
        var habit = await AddHabitAsync("Read");
        var changes = 0;
        _service.Changed += () => changes++;

        await _service.DeleteHabitAsync(habit.Id);

        Assert.Equal(1, changes);
    }

    [Fact]
    public async Task Deleting_twice_in_a_row_deletes_once_without_failing()
    {
        var habit = await AddHabitAsync("Read");

        await _service.DeleteHabitAsync(habit.Id);
        await _service.DeleteHabitAsync(habit.Id);

        Assert.Empty(_service.Log.Habits);
    }

    [Fact]
    public async Task Deleting_after_midnight_clears_the_notice_and_refreshes_to_today()
    {
        var read = await AddHabitAsync("Read");
        var run = await AddHabitAsync("Run");
        _time.SetMiddayOn(Friday);
        await _service.ToggleAsync(read.Id);
        _time.SetMiddayOn(Friday.AddDays(1));

        await _service.DeleteHabitAsync(run.Id);

        Assert.Null(_service.Notice);
        Assert.Equal(Friday.AddDays(1), _service.DisplayedDate);
    }

    // ---- Pause and resume (US-11) ----

    [Fact]
    public async Task Pausing_saves_the_pause_and_stops_today_being_toggled()
    {
        var read = await AddHabitAsync("Read");

        await _service.PauseAsync(read.Id);

        Assert.True(_service.IsPaused(read));
        Assert.False(_service.CanToggle(read));
        Assert.Equal(new DailyProgress(0, 0), _service.Progress);
        Assert.True((await _store.LoadAsync()).Log.IsPaused(read.Id));
    }

    [Fact]
    public async Task Resuming_saves_and_today_can_be_toggled_again()
    {
        var read = await AddHabitAsync("Read");
        await _service.PauseAsync(read.Id);
        _time.SetMiddayOn(Friday);

        await _service.ResumeAsync(read.Id);

        Assert.False(_service.IsPaused(read));
        Assert.True(_service.CanToggle(read));
        var saved = (await _store.LoadAsync()).Log;
        Assert.Equal([new PausePeriod(read.Id, Thursday, Friday)], saved.PausesFor(read.Id));
    }

    [Fact]
    public async Task Pausing_after_midnight_is_dated_today_and_refreshes_the_screen()
    {
        var read = await AddHabitAsync("Read");
        _time.SetMiddayOn(Friday);

        await _service.PauseAsync(read.Id);

        Assert.Equal(Friday, _service.DisplayedDate);
        Assert.Equal([new PausePeriod(read.Id, Friday, null)], _service.Log.PausesFor(read.Id));
        Assert.True(_service.CanToggle(read, Thursday));
    }

    [Fact]
    public async Task Pausing_clears_the_date_change_notice()
    {
        var read = await AddHabitAsync("Read");
        _time.SetMiddayOn(Friday);
        await _service.ToggleAsync(read.Id);
        Assert.NotNull(_service.Notice);

        await _service.PauseAsync(read.Id);

        Assert.Null(_service.Notice);
    }

    [Fact]
    public async Task Pausing_and_resuming_raise_changed()
    {
        var read = await AddHabitAsync("Read");
        var changes = 0;
        _service.Changed += () => changes++;

        await _service.PauseAsync(read.Id);
        await _service.ResumeAsync(read.Id);

        Assert.Equal(2, changes);
    }

    [Fact]
    public async Task Pausing_a_paused_habit_does_not_save_again()
    {
        var store = new FakeHabitStore();
        var service = new HabitTrackerService(store, _time, _focusEvents);
        await service.AddHabitAsync("Read");
        var read = service.Log.Habits[0];
        await service.PauseAsync(read.Id);
        var saves = store.SaveAttempts;

        await service.PauseAsync(read.Id);

        Assert.Equal(saves, store.SaveAttempts);
    }
}
