using HabitTracker.Domain;
using HabitTracker.Web.Services;
using HabitTracker.Web.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;

namespace HabitTracker.Web.Tests;

public class ImportFileReaderTests
{
    private const string ReadId = "6f1c1d0e-8f43-4c43-9a43-2b0f6f1a0a01";
    private const string WalkId = "6f1c1d0e-8f43-4c43-9a43-2b0f6f1a0a02";

    private readonly ImportFileReader _reader = new(NullLogger<ImportFileReader>.Instance);

    private static string Backup(string habits, string completions = "[]", int version = HabitLogJson.CurrentVersion) =>
        $$"""{"version":{{version}},"habits":{{habits}},"completions":{{completions}}}""";

    private static readonly string TwoHabits =
        $$"""[{"id":"{{ReadId}}","name":"Read","createdOn":"2026-11-30","pauses":[]},{"id":"{{WalkId}}","name":"Walk","createdOn":"2026-12-01","pauses":[]}]""";

    private Task<ImportCheck> ReadAsync(string contents) => _reader.ReadAsync(new FakeBrowserFile("backup.json", contents));

    [Fact]
    public async Task A_valid_backup_is_ready_with_its_habits_and_completions()
    {
        var check = await ReadAsync(Backup(TwoHabits,
            $$"""[{"habitId":"{{ReadId}}","date":"2026-11-30"},{"habitId":"{{ReadId}}","date":"2026-12-01"},{"habitId":"{{WalkId}}","date":"2026-12-01"}]"""));

        Assert.Equal(ImportOutcome.Ready, check.Outcome);
        Assert.Equal(["Read", "Walk"], check.Log.Habits.Select(h => h.Name));
        Assert.Equal(3, check.Log.Completions.Count);
    }

    [Fact]
    public async Task An_empty_backup_is_ready()
    {
        var check = await ReadAsync(HabitLogJson.Write(HabitLog.Empty));

        Assert.Equal(ImportOutcome.Ready, check.Outcome);
        Assert.Empty(check.Log.Habits);
    }

    [Fact]
    public async Task Completions_after_today_are_allowed_as_when_loading()
    {
        var check = await ReadAsync(Backup(TwoHabits, $$"""[{"habitId":"{{ReadId}}","date":"2099-01-01"}]"""));

        Assert.Equal(ImportOutcome.Ready, check.Outcome);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{ this is not json")]
    [InlineData("Read,Walk\n2026-12-01,2026-12-02")]
    public async Task A_file_that_is_not_json_is_invalid(string contents)
    {
        var check = await ReadAsync(contents);

        Assert.Equal(ImportOutcome.Invalid, check.Outcome);
        Assert.Empty(check.Log.Habits);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"version":1,"habits":[]}""")]
    [InlineData("""{"version":"1","habits":[],"completions":[]}""")]
    [InlineData("""{"version":0,"habits":[],"completions":[]}""")]
    public async Task A_file_with_the_wrong_shape_is_invalid(string contents)
    {
        var check = await ReadAsync(contents);

        Assert.Equal(ImportOutcome.Invalid, check.Outcome);
    }

    [Fact]
    public async Task A_backup_that_breaks_the_data_rules_is_invalid()
    {
        var duplicateNames = $$"""[{"id":"{{ReadId}}","name":"Read","createdOn":"2026-11-30","pauses":[]},{"id":"{{WalkId}}","name":"read","createdOn":"2026-12-01","pauses":[]}]""";

        var check = await ReadAsync(Backup(duplicateNames));

        Assert.Equal(ImportOutcome.Invalid, check.Outcome);
    }

    [Fact]
    public async Task A_backup_with_pauses_that_break_the_data_rules_is_invalid()
    {
        var pauseBeforeCreation = $$"""[{"id":"{{ReadId}}","name":"Read","createdOn":"2026-11-30","pauses":[{"start":"2026-11-29","end":null}]}]""";

        var check = await ReadAsync(Backup(pauseBeforeCreation));

        Assert.Equal(ImportOutcome.Invalid, check.Outcome);
    }

    [Fact]
    public async Task A_version_1_backup_is_migrated_on_import()
    {
        var version1Habits = $$"""[{"id":"{{ReadId}}","name":"Read","createdOn":"2026-11-30"}]""";

        var check = await ReadAsync(Backup(version1Habits, $$"""[{"habitId":"{{ReadId}}","date":"2026-11-30"}]""", version: 1));

        Assert.Equal(ImportOutcome.Ready, check.Outcome);
        Assert.Equal(["Read"], check.Log.Habits.Select(h => h.Name));
        Assert.Single(check.Log.Completions);
        Assert.Empty(check.Log.Pauses);
    }

    [Fact]
    public async Task A_backup_from_a_newer_version_is_reported_as_such()
    {
        var check = await ReadAsync(Backup("[]", version: HabitLogJson.CurrentVersion + 1));

        Assert.Equal(ImportOutcome.NewerVersion, check.Outcome);
        Assert.Empty(check.Log.Habits);
    }

    [Fact]
    public async Task A_file_too_big_to_be_a_backup_is_invalid()
    {
        var tooBig = new string(' ', (int)ImportFileReader.MaxFileBytes) + HabitLogJson.Write(HabitLog.Empty);

        var check = await ReadAsync(tooBig);

        Assert.Equal(ImportOutcome.Invalid, check.Outcome);
    }

    public static TheoryData<Exception> ReadErrors() =>
    [
        new IOException("The stream was closed."),
        new JSException("NotReadableError: The requested file could not be read."),
    ];

    [Theory]
    [MemberData(nameof(ReadErrors))]
    public async Task A_file_the_browser_cannot_read_is_invalid(Exception readError)
    {
        var file = new FakeBrowserFile("backup.json", HabitLogJson.Write(HabitLog.Empty)) { ReadError = readError };

        var check = await _reader.ReadAsync(file);

        Assert.Equal(ImportOutcome.Invalid, check.Outcome);
    }
}
