using HabitTracker.Domain;
using HabitTracker.Tests;
using HabitTracker.Web.Services;
using HabitTracker.Web.Storage;
using Microsoft.Extensions.Logging.Abstractions;

namespace HabitTracker.Web.Tests;

/// <summary>Replacing all data with an import, and deleting corrupt-data backups (US-10).</summary>
public class HabitTrackerServiceDataTests
{
    private static readonly DateOnly Today = new(2026, 12, 4);
    private static readonly StoredBackup FirstBackup = new(LocalStorageHabitStore.BackupKeyPrefix + "1", "{ not json");
    private static readonly StoredBackup SecondBackup = new(LocalStorageHabitStore.BackupKeyPrefix + "2", "[]");

    private readonly FakeHabitStore _store = new();
    private readonly TestTimeProvider _time = TestTimeProvider.AtMiddayOn(Today);
    private readonly HabitTrackerService _service;

    public HabitTrackerServiceDataTests()
    {
        _service = new HabitTrackerService(_store, _time, new FakeAppFocusEvents());
    }

    private static HabitLog ImportedLog()
    {
        var log = HabitLog.Empty.AddHabit("Walk", new DateOnly(2026, 11, 1)).Log;
        return log.Toggle(log.Habits[0].Id, Today, Today).Log;
    }

    [Fact]
    public async Task Importing_replaces_all_habits_and_completions_and_saves_them()
    {
        await _service.InitializeAsync();
        await _service.AddHabitAsync("Read");
        var imported = ImportedLog();

        await _service.ImportAsync(imported);

        Assert.Same(imported, _service.Log);
        Assert.Same(imported, _store.LastSaved);
        Assert.False(_service.ChangesAreNotSaved);
    }

    [Fact]
    public async Task Importing_raises_changed()
    {
        await _service.InitializeAsync();
        var changes = 0;
        _service.Changed += () => changes++;

        await _service.ImportAsync(ImportedLog());

        Assert.Equal(1, changes);
    }

    [Fact]
    public async Task Importing_after_midnight_shows_the_new_today()
    {
        await _service.InitializeAsync();
        var tomorrow = Today.AddDays(1);
        _time.SetUtcNow(_time.GetUtcNow().AddDays(1));

        await _service.ImportAsync(ImportedLog());

        Assert.Equal(tomorrow, _service.DisplayedDate);
        Assert.Null(_service.Notice);
    }

    [Fact]
    public async Task A_failed_save_keeps_the_import_and_shows_the_warning()
    {
        await _service.InitializeAsync();
        _store.SavesSucceed = false;
        var imported = ImportedLog();

        await _service.ImportAsync(imported);

        Assert.Same(imported, _service.Log);
        Assert.True(_service.ChangesAreNotSaved);
    }

    [Fact]
    public async Task Deleting_backups_deletes_the_ones_shown_and_stops_offering_them()
    {
        _store.LoadResult = new LoadResult(LoadStatus.Loaded, HabitLog.Empty, [FirstBackup, SecondBackup]);
        await _service.InitializeAsync();
        var changes = 0;
        _service.Changed += () => changes++;

        var deleted = await _service.DeleteBackupsAsync();

        Assert.True(deleted);
        Assert.Equal([FirstBackup, SecondBackup], _store.DeletedBackups);
        Assert.Empty(_service.Backups);
        Assert.Equal(1, changes);
    }

    [Fact]
    public async Task A_failed_delete_keeps_offering_the_backups()
    {
        _store.LoadResult = new LoadResult(LoadStatus.Loaded, HabitLog.Empty, [FirstBackup]);
        await _service.InitializeAsync();
        _store.DeletesSucceed = false;

        var deleted = await _service.DeleteBackupsAsync();

        Assert.False(deleted);
        Assert.Equal([FirstBackup], _service.Backups);
    }

    [Fact]
    public async Task Deleted_backups_of_data_loaded_as_corrupt_stay_gone_after_a_reload()
    {
        var storage = new FakeBrowserStorage();
        storage.Items[LocalStorageHabitStore.DataKey] = "{ not json";
        LocalStorageHabitStore CreateStore() => new(storage, _time, NullLogger<LocalStorageHabitStore>.Instance);
        var service = new HabitTrackerService(CreateStore(), _time, new FakeAppFocusEvents());
        await service.InitializeAsync();

        await service.DeleteBackupsAsync();
        var reloaded = await CreateStore().LoadAsync();

        Assert.Equal(LoadStatus.Loaded, reloaded.Status);
        Assert.Empty(reloaded.Backups);
    }

    [Fact]
    public async Task Backups_of_data_loaded_as_corrupt_are_kept_if_it_cannot_be_replaced()
    {
        _store.LoadResult = new LoadResult(LoadStatus.Corrupt, HabitLog.Empty, [FirstBackup]);
        await _service.InitializeAsync();
        _store.SavesSucceed = false;

        var deleted = await _service.DeleteBackupsAsync();

        Assert.False(deleted);
        Assert.Empty(_store.DeletedBackups);
        Assert.Equal([FirstBackup], _service.Backups);
    }
}
