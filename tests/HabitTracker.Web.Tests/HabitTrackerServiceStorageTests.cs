using HabitTracker.Domain;
using HabitTracker.Tests;
using HabitTracker.Web.Services;
using HabitTracker.Web.Storage;

namespace HabitTracker.Web.Tests;

/// <summary>How the service reports what happened to the stored data (US-04).</summary>
public class HabitTrackerServiceStorageTests
{
    private static readonly DateOnly Today = new(2026, 12, 4);
    private static readonly StoredBackup Backup = new(LocalStorageHabitStore.BackupKeyPrefix + "1", "{ not json");

    private readonly FakeHabitStore _store = new();
    private readonly HabitTrackerService _service;

    public HabitTrackerServiceStorageTests()
    {
        _service = new HabitTrackerService(_store, TestTimeProvider.AtMiddayOn(Today), new FakeAppFocusEvents());
    }

    [Fact]
    public async Task Is_not_loaded_until_the_store_has_finished_loading()
    {
        var load = _store.HoldNextLoad();

        var initializing = _service.InitializeAsync();
        var loadedWhileWaiting = _service.IsLoaded;
        load.SetResult(new LoadResult(LoadStatus.Loaded, HabitLog.Empty, []));
        await initializing;

        Assert.False(loadedWhileWaiting);
        Assert.True(_service.IsLoaded);
    }

    [Fact]
    public async Task A_normal_load_shows_no_warning_or_backups()
    {
        await _service.InitializeAsync();

        Assert.Equal(LoadStatus.Loaded, _service.LoadStatus);
        Assert.False(_service.ChangesAreNotSaved);
        Assert.Empty(_service.Backups);
    }

    [Fact]
    public async Task A_corrupt_load_starts_empty_and_offers_the_backup()
    {
        _store.LoadResult = new LoadResult(LoadStatus.Corrupt, HabitLog.Empty, [Backup]);

        await _service.InitializeAsync();

        Assert.Equal(LoadStatus.Corrupt, _service.LoadStatus);
        Assert.Empty(_service.Log.Habits);
        Assert.Equal([Backup], _service.Backups);
        Assert.False(_service.ChangesAreNotSaved);
    }

    [Fact]
    public async Task Backups_from_an_earlier_corrupt_load_are_offered_on_every_load()
    {
        var log = HabitLog.Empty.AddHabit("Read", Today).Log;
        _store.LoadResult = new LoadResult(LoadStatus.Loaded, log, [Backup]);

        await _service.InitializeAsync();

        Assert.Single(_service.Log.Habits);
        Assert.Equal([Backup], _service.Backups);
    }

    [Theory]
    [InlineData(LoadStatus.Unavailable)]
    [InlineData(LoadStatus.NewerVersion)]
    public async Task A_load_that_disables_saving_shows_the_warning_straight_away(LoadStatus status)
    {
        _store.LoadResult = new LoadResult(status, HabitLog.Empty, []);

        await _service.InitializeAsync();

        Assert.Equal(status, _service.LoadStatus);
        Assert.True(_service.ChangesAreNotSaved);
    }

    [Fact]
    public async Task The_app_still_works_for_the_session_when_storage_is_unavailable()
    {
        _store.LoadResult = new LoadResult(LoadStatus.Unavailable, HabitLog.Empty, []);
        _store.SavesSucceed = false;
        await _service.InitializeAsync();

        await _service.AddHabitAsync("Read");
        var habit = Assert.Single(_service.Log.Habits);
        await _service.ToggleAsync(habit.Id);

        Assert.True(_service.IsDone(habit));
        Assert.True(_service.ChangesAreNotSaved);
    }

    [Fact]
    public async Task A_failed_save_keeps_the_new_habit_and_shows_the_warning()
    {
        await _service.InitializeAsync();
        _store.SavesSucceed = false;

        await _service.AddHabitAsync("Read");

        Assert.Single(_service.Log.Habits);
        Assert.True(_service.ChangesAreNotSaved);
    }

    [Fact]
    public async Task A_failed_save_keeps_the_toggle_and_shows_the_warning()
    {
        await _service.InitializeAsync();
        await _service.AddHabitAsync("Read");
        var habit = _service.Log.Habits.Single();
        _store.SavesSucceed = false;

        await _service.ToggleAsync(habit.Id);

        Assert.True(_service.IsDone(habit));
        Assert.True(_service.ChangesAreNotSaved);
    }

    [Fact]
    public async Task A_failed_save_keeps_the_delete_and_shows_the_warning()
    {
        await _service.InitializeAsync();
        await _service.AddHabitAsync("Read");
        var habit = _service.Log.Habits.Single();
        _store.SavesSucceed = false;

        await _service.DeleteHabitAsync(habit.Id);

        Assert.Empty(_service.Log.Habits);
        Assert.True(_service.ChangesAreNotSaved);
    }

    [Fact]
    public async Task Deleting_a_habit_that_is_already_gone_does_not_save_again()
    {
        await _service.InitializeAsync();
        await _service.AddHabitAsync("Read");
        var habit = _service.Log.Habits.Single();
        await _service.DeleteHabitAsync(habit.Id);
        var savesBefore = _store.SaveAttempts;

        await _service.DeleteHabitAsync(habit.Id);

        Assert.Equal(savesBefore, _store.SaveAttempts);
    }

    [Fact]
    public async Task The_warning_stays_while_saves_keep_failing()
    {
        await _service.InitializeAsync();
        _store.SavesSucceed = false;
        await _service.AddHabitAsync("Read");

        await _service.AddHabitAsync("Walk");

        Assert.Equal(2, _store.SaveAttempts);
        Assert.True(_service.ChangesAreNotSaved);
    }

    [Fact]
    public async Task The_warning_clears_when_a_later_save_succeeds()
    {
        await _service.InitializeAsync();
        _store.SavesSucceed = false;
        await _service.AddHabitAsync("Read");
        _store.SavesSucceed = true;

        await _service.AddHabitAsync("Walk");

        Assert.False(_service.ChangesAreNotSaved);
    }

    [Fact]
    public async Task A_change_that_is_not_saved_raises_changed_so_the_warning_shows()
    {
        await _service.InitializeAsync();
        _store.SavesSucceed = false;
        var warningShownOnChange = false;
        _service.Changed += () => warningShownOnChange = _service.ChangesAreNotSaved;

        await _service.AddHabitAsync("Read");

        Assert.True(warningShownOnChange);
    }
}
