using System.Globalization;
using System.Text.Json;
using HabitTracker.Domain;
using HabitTracker.Tests;
using HabitTracker.Web.Storage;
using Microsoft.Extensions.Logging.Abstractions;

namespace HabitTracker.Web.Tests;

public class LocalStorageHabitStoreTests
{
    private const string DataKey = LocalStorageHabitStore.DataKey;
    private const string BackupKeyPrefix = LocalStorageHabitStore.BackupKeyPrefix;
    private const string ReadId = "6f1c1d0e-8f43-4c43-9a43-2b0f6f1a0a01";
    private const string WalkId = "6f1c1d0e-8f43-4c43-9a43-2b0f6f1a0a02";
    private const string NotJson = "{ this is not json";

    private static readonly DateOnly Today = new(2026, 12, 4);

    private readonly FakeBrowserStorage _storage = new();
    private readonly TestTimeProvider _time = TestTimeProvider.AtMiddayOn(Today);

    private LocalStorageHabitStore CreateStore() =>
        new(_storage, _time, NullLogger<LocalStorageHabitStore>.Instance);

    /// <summary>Two habits with completions on different days, built through the domain as the app would.</summary>
    private static HabitLog SampleLog()
    {
        var log = HabitLog.Empty.AddHabit("Read", new DateOnly(2026, 11, 30)).Log;
        log = log.AddHabit("Walk", new DateOnly(2026, 12, 1)).Log;
        var read = log.Habits[0];
        var walk = log.Habits[1];
        log = log.Toggle(read.Id, new DateOnly(2026, 11, 30), Today).Log;
        log = log.Toggle(read.Id, Today, Today).Log;
        return log.Toggle(walk.Id, new DateOnly(2026, 12, 2), Today).Log;
    }

    private static void AssertSameLog(HabitLog expected, HabitLog actual)
    {
        Assert.Equal(expected.Habits, actual.Habits);
        Assert.Equal(expected.Completions.ToHashSet(), actual.Completions.ToHashSet());
    }

    private static string ValidJson(string habits, string completions = "[]") =>
        $$"""{"version":1,"habits":{{habits}},"completions":{{completions}}}""";

    private async Task<LoadResult> LoadStoredAsync(string storedText)
    {
        _storage.Items[DataKey] = storedText;
        return await CreateStore().LoadAsync();
    }

    private Dictionary<string, string> StoredBackups() =>
        _storage.Items.Where(item => item.Key.StartsWith(BackupKeyPrefix, StringComparison.Ordinal))
            .ToDictionary();

    // ---- Keys (ADR-0013) ----

    [Fact]
    public void Keys_are_unique_to_this_app_on_a_shared_origin()
    {
        // Literal on purpose: changing a key would leave existing users' data behind under the old one.
        Assert.Equal("smeatond.habit-tracker-engineered.data", LocalStorageHabitStore.DataKey);
        Assert.Equal("smeatond.habit-tracker-engineered.backup.", LocalStorageHabitStore.BackupKeyPrefix);
    }

    // ---- Normal use (AC1, AC2, AC5) ----

    [Fact]
    public async Task Nothing_stored_loads_an_empty_log_that_can_be_saved()
    {
        var result = await CreateStore().LoadAsync();

        Assert.Equal(LoadStatus.Loaded, result.Status);
        Assert.Empty(result.Log.Habits);
        Assert.Empty(result.Backups);
        Assert.True(result.CanSave);
    }

    [Fact]
    public async Task A_saved_log_loads_back_unchanged_after_a_reload()
    {
        var store = CreateStore();
        await store.LoadAsync();
        var log = SampleLog();

        var saved = await store.SaveAsync(log);
        var reloaded = await CreateStore().LoadAsync();

        Assert.True(saved);
        Assert.Equal(LoadStatus.Loaded, reloaded.Status);
        AssertSameLog(log, reloaded.Log);
    }

    [Fact]
    public async Task Saved_data_has_the_version_and_iso_dates()
    {
        var store = CreateStore();
        await store.LoadAsync();

        await store.SaveAsync(SampleLog());

        using var json = JsonDocument.Parse(_storage.Items[DataKey]);
        var root = json.RootElement;
        Assert.Equal(HabitLogJson.CurrentVersion, root.GetProperty("version").GetInt32());
        Assert.Equal("2026-11-30", root.GetProperty("habits")[0].GetProperty("createdOn").GetString());
        Assert.Contains(root.GetProperty("completions").EnumerateArray(), c => c.GetProperty("date").GetString() == "2026-12-02");
    }

    [Theory]
    [InlineData("ar-SA")] // Um Al-Qura calendar: a culture-sensitive format would write a different year.
    [InlineData("de-DE")]
    [InlineData("en-US")]
    public async Task Dates_are_saved_and_loaded_the_same_under_any_culture(string cultureName)
    {
        var originalCulture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(cultureName);
        try
        {
            var store = CreateStore();
            await store.LoadAsync();
            var log = SampleLog();

            await store.SaveAsync(log);
            var reloaded = await CreateStore().LoadAsync();

            Assert.Contains("\"2026-11-30\"", _storage.Items[DataKey], StringComparison.Ordinal);
            AssertSameLog(log, reloaded.Log);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    // ---- Corrupt data (AC3, AC6, AC7) ----

    public static TheoryData<string> CorruptData => new()
    {
        NotJson,
        "",
        "null",
        "[]",
        "{}",
        """{"version":"1","habits":[],"completions":[]}""",
        """{"version":0,"habits":[],"completions":[]}""",
        """{"version":1,"completions":[]}""",
        """{"version":1,"habits":[]}""",
        """{"version":1,"habits":null,"completions":[]}""",
        ValidJson("[null]"),
        ValidJson("""[{"id":"not-a-guid","name":"Read","createdOn":"2026-12-01"}]"""),
        ValidJson($$"""[{"id":"{{ReadId}}","createdOn":"2026-12-01"}]"""),
        ValidJson($$"""[{"id":"{{ReadId}}","name":null,"createdOn":"2026-12-01"}]"""),
        ValidJson($$"""[{"id":"{{ReadId}}","name":"Read","createdOn":"01/12/2026"}]"""),
        ValidJson($$"""[{"id":"{{ReadId}}","name":"Read","createdOn":"2026-12-1"}]"""),
        ValidJson($$"""[{"id":"{{ReadId}}","name":"Read","createdOn":"2026-02-30"}]"""),
        ValidJson($$"""[{"id":"{{ReadId}}","name":"Read","createdOn":"2026-12-01T00:00:00"}]"""),
        ValidJson(
            $$"""[{"id":"{{ReadId}}","name":"Read","createdOn":"2026-12-01"}]""",
            $$"""[{"habitId":"{{ReadId}}","date":"4 Dec 2026"}]"""),
        // Breaks the domain rules (checked in detail by HabitLogRestoreTests).
        ValidJson($$"""[{"id":"{{ReadId}}","name":"Read","createdOn":"2026-12-01"},{"id":"{{WalkId}}","name":"read","createdOn":"2026-12-01"}]"""),
        ValidJson(
            $$"""[{"id":"{{ReadId}}","name":"Read","createdOn":"2026-12-01"}]""",
            $$"""[{"habitId":"{{WalkId}}","date":"2026-12-02"}]"""),
    };

    [Theory]
    [MemberData(nameof(CorruptData))]
    public async Task Corrupt_data_is_backed_up_untouched_and_the_app_starts_empty(string storedText)
    {
        var result = await LoadStoredAsync(storedText);

        Assert.Equal(LoadStatus.Corrupt, result.Status);
        Assert.Empty(result.Log.Habits);
        Assert.True(result.CanSave);
        var backup = Assert.Single(StoredBackups());
        Assert.Equal(storedText, backup.Value);
        Assert.Equal(new StoredBackup(backup.Key, storedText), Assert.Single(result.Backups));
        Assert.Equal(storedText, _storage.Items[DataKey]);
    }

    [Fact]
    public async Task Dates_after_today_are_not_corrupt_because_the_clock_may_have_gone_back()
    {
        var result = await LoadStoredAsync(ValidJson(
            $$"""[{"id":"{{ReadId}}","name":"Read","createdOn":"2026-12-06"}]""",
            $$"""[{"habitId":"{{ReadId}}","date":"2026-12-07"}]"""));

        Assert.Equal(LoadStatus.Loaded, result.Status);
        Assert.True(result.Log.IsCompleted(new HabitId(Guid.Parse(ReadId)), new DateOnly(2026, 12, 7)));
        Assert.Empty(StoredBackups());
    }

    [Fact]
    public async Task Loading_the_same_corrupt_data_again_does_not_make_a_second_backup()
    {
        await LoadStoredAsync(NotJson);
        _time.SetUtcNow(_time.GetUtcNow().AddMinutes(5));

        var result = await CreateStore().LoadAsync();

        Assert.Equal(LoadStatus.Corrupt, result.Status);
        Assert.Single(StoredBackups());
        Assert.Single(result.Backups);
    }

    [Fact]
    public async Task An_existing_backup_is_never_overwritten()
    {
        const string earlierBackupKey = BackupKeyPrefix + "earlier";
        _storage.Items[earlierBackupKey] = "earlier corrupt data";

        var result = await LoadStoredAsync(NotJson);

        Assert.Equal("earlier corrupt data", _storage.Items[earlierBackupKey]);
        Assert.Equal(2, StoredBackups().Count);
        Assert.Equal(2, result.Backups.Count);
    }

    [Fact]
    public async Task Different_corrupt_data_found_at_the_same_moment_gets_its_own_backup()
    {
        await LoadStoredAsync(NotJson);

        await LoadStoredAsync("[]");

        Assert.Equal(["[]", NotJson], StoredBackups().Values.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Backups_are_still_offered_after_new_data_is_saved()
    {
        var store = CreateStore();
        _storage.Items[DataKey] = NotJson;
        await store.LoadAsync();
        var log = SampleLog();

        var saved = await store.SaveAsync(log);
        var reloaded = await CreateStore().LoadAsync();

        Assert.True(saved);
        Assert.Equal(LoadStatus.Loaded, reloaded.Status);
        AssertSameLog(log, reloaded.Log);
        Assert.Equal(NotJson, Assert.Single(reloaded.Backups).Contents);
    }

    [Fact]
    public async Task Corrupt_data_that_cannot_be_backed_up_is_left_untouched_and_nothing_is_saved()
    {
        _storage.WritesFailFor = key => key.StartsWith(BackupKeyPrefix, StringComparison.Ordinal);
        var store = CreateStore();
        _storage.Items[DataKey] = NotJson;

        var result = await store.LoadAsync();
        _storage.WritesFailFor = _ => false;
        var saved = await store.SaveAsync(SampleLog());

        Assert.Equal(LoadStatus.Unavailable, result.Status);
        Assert.False(result.CanSave);
        Assert.False(saved);
        Assert.Equal(NotJson, _storage.Items[DataKey]);
        Assert.DoesNotContain(DataKey, _storage.WriteAttempts);
    }

    // ---- Newer version (AC8) ----

    [Fact]
    public async Task Data_from_a_newer_version_is_left_untouched_and_not_backed_up()
    {
        var newerData = $$"""{"version":{{HabitLogJson.CurrentVersion + 1}},"somethingNew":true}""";

        var result = await LoadStoredAsync(newerData);

        Assert.Equal(LoadStatus.NewerVersion, result.Status);
        Assert.False(result.CanSave);
        Assert.Empty(result.Log.Habits);
        Assert.Empty(StoredBackups());
        Assert.Equal(newerData, _storage.Items[DataKey]);
    }

    [Fact]
    public async Task Nothing_is_saved_after_loading_data_from_a_newer_version()
    {
        var newerData = $$"""{"version":{{HabitLogJson.CurrentVersion + 1}},"somethingNew":true}""";
        _storage.Items[DataKey] = newerData;
        var store = CreateStore();
        await store.LoadAsync();

        var saved = await store.SaveAsync(SampleLog());

        Assert.False(saved);
        Assert.Equal(newerData, _storage.Items[DataKey]);
        Assert.Empty(_storage.WriteAttempts);
    }

    // ---- Storage unavailable (AC4, AC9) ----

    [Fact]
    public async Task Storage_that_cannot_be_read_is_unavailable()
    {
        _storage.ReadsFail = true;

        var result = await CreateStore().LoadAsync();

        Assert.Equal(LoadStatus.Unavailable, result.Status);
        Assert.False(result.CanSave);
        Assert.Empty(result.Log.Habits);
    }

    [Fact]
    public async Task A_storage_module_that_fails_to_load_is_unavailable()
    {
        _storage.ImportFails = true;

        var result = await CreateStore().LoadAsync();

        Assert.Equal(LoadStatus.Unavailable, result.Status);
        Assert.False(result.CanSave);
    }

    [Fact]
    public async Task Nothing_is_saved_after_a_failed_load_even_if_storage_starts_working()
    {
        var existing = ValidJson($$"""[{"id":"{{ReadId}}","name":"Read","createdOn":"2026-12-01"}]""");
        _storage.Items[DataKey] = existing;
        _storage.ReadsFail = true;
        var store = CreateStore();
        await store.LoadAsync();
        _storage.ReadsFail = false;

        var saved = await store.SaveAsync(HabitLog.Empty);

        Assert.False(saved);
        Assert.Equal(existing, _storage.Items[DataKey]);
        Assert.Empty(_storage.WriteAttempts);
    }

    [Fact]
    public async Task Nothing_is_saved_before_the_stored_data_has_been_loaded()
    {
        var existing = ValidJson($$"""[{"id":"{{ReadId}}","name":"Read","createdOn":"2026-12-01"}]""");
        _storage.Items[DataKey] = existing;

        var saved = await CreateStore().SaveAsync(HabitLog.Empty);

        Assert.False(saved);
        Assert.Equal(existing, _storage.Items[DataKey]);
    }

    // ---- Deleting backups (US-10 AC6) ----

    [Fact]
    public async Task Deleting_backups_removes_them_and_keeps_the_data()
    {
        var log = SampleLog();
        _storage.Items[DataKey] = HabitLogJson.Write(log);
        _storage.Items[BackupKeyPrefix + "first"] = NotJson;
        _storage.Items[BackupKeyPrefix + "second"] = "[]";
        var store = CreateStore();
        var loaded = await store.LoadAsync();

        var deleted = await store.DeleteBackupsAsync(loaded.Backups);
        var reloaded = await CreateStore().LoadAsync();

        Assert.True(deleted);
        Assert.Empty(StoredBackups());
        Assert.Empty(reloaded.Backups);
        AssertSameLog(log, reloaded.Log);
    }

    [Fact]
    public async Task Deleting_backups_keeps_one_made_since_they_were_loaded()
    {
        _storage.Items[BackupKeyPrefix + "shown"] = NotJson;
        var store = CreateStore();
        var loaded = await store.LoadAsync();
        _storage.Items[BackupKeyPrefix + "newer"] = "[]";

        await store.DeleteBackupsAsync(loaded.Backups);

        Assert.Equal([BackupKeyPrefix + "newer"], StoredBackups().Keys);
    }

    [Fact]
    public async Task Deleting_backups_that_fails_returns_false_and_keeps_them()
    {
        _storage.Items[BackupKeyPrefix + "first"] = NotJson;
        var store = CreateStore();
        var loaded = await store.LoadAsync();
        _storage.WritesFailFor = _ => true;

        var deleted = await store.DeleteBackupsAsync(loaded.Backups);

        Assert.False(deleted);
        Assert.Single(StoredBackups());
    }

    [Fact]
    public async Task Deleting_backups_when_storage_could_not_be_opened_returns_false()
    {
        _storage.Items[BackupKeyPrefix + "first"] = NotJson;
        _storage.ImportFails = true;
        var store = CreateStore();
        await store.LoadAsync();

        var deleted = await store.DeleteBackupsAsync([new StoredBackup(BackupKeyPrefix + "first", NotJson)]);

        Assert.False(deleted);
        Assert.Single(StoredBackups());
    }

    // ---- Save fails during the session (AC10) ----

    [Fact]
    public async Task A_save_that_fails_returns_false_and_keeps_the_previous_data()
    {
        var store = CreateStore();
        await store.LoadAsync();
        var first = SampleLog();
        await store.SaveAsync(first);
        _storage.WritesFailFor = _ => true;

        var saved = await store.SaveAsync(HabitLog.Empty);

        Assert.False(saved);
        AssertSameLog(first, (await CreateStore().LoadAsync()).Log);
    }

    [Fact]
    public async Task A_save_after_a_failed_save_is_tried_again()
    {
        var store = CreateStore();
        await store.LoadAsync();
        _storage.WritesFailFor = _ => true;
        await store.SaveAsync(HabitLog.Empty);
        _storage.WritesFailFor = _ => false;
        var log = SampleLog();

        var saved = await store.SaveAsync(log);

        Assert.True(saved);
        AssertSameLog(log, (await CreateStore().LoadAsync()).Log);
    }
}
