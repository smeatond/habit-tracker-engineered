using System.Text.Json;
using HabitTracker.Domain;
using HabitTracker.Web.Storage;

namespace HabitTracker.Web.Tests;

/// <summary>US-11 AC10, AC11 and ADR-0014: pauses in the stored shape, and migrating version 1 data.</summary>
public class HabitLogJsonPauseTests
{
    private const string ReadId = "6f1c1d0e-8f43-4c43-9a43-2b0f6f1a0a01";
    private const string WalkId = "6f1c1d0e-8f43-4c43-9a43-2b0f6f1a0a02";

    private static readonly DateOnly Today = new(2026, 12, 10);

    /// <summary>"Read" paused 2–4 Dec and again since 8 Dec; "Walk" never paused.</summary>
    private static HabitLog LogWithPauses()
    {
        var log = HabitLog.Empty.AddHabit("Read", new DateOnly(2026, 12, 1)).Log
            .AddHabit("Walk", new DateOnly(2026, 12, 1)).Log;
        var read = log.Habits[0];
        log = log.Toggle(read.Id, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 1)).Log;
        return log.Pause(read.Id, new DateOnly(2026, 12, 2))
            .Resume(read.Id, new DateOnly(2026, 12, 5))
            .Pause(read.Id, new DateOnly(2026, 12, 8));
    }

    private static string CurrentJson(string pauses) =>
        $$"""{"version":{{HabitLogJson.CurrentVersion}},"habits":[{"id":"{{ReadId}}","name":"Read","createdOn":"2026-12-01","pauses":{{pauses}}}],"completions":[]}""";

    [Fact]
    public void Pauses_are_saved_under_their_habit_with_iso_dates_and_no_end_while_paused()
    {
        using var json = JsonDocument.Parse(HabitLogJson.Write(LogWithPauses()));
        var habits = json.RootElement.GetProperty("habits");

        Assert.Equal(2, json.RootElement.GetProperty("version").GetInt32());
        var readPauses = habits[0].GetProperty("pauses");
        Assert.Equal("2026-12-02", readPauses[0].GetProperty("start").GetString());
        Assert.Equal("2026-12-05", readPauses[0].GetProperty("end").GetString());
        Assert.Equal("2026-12-08", readPauses[1].GetProperty("start").GetString());
        Assert.Equal(JsonValueKind.Null, readPauses[1].GetProperty("end").ValueKind);
        Assert.Equal(0, habits[1].GetProperty("pauses").GetArrayLength());
    }

    [Fact]
    public void Pauses_load_back_unchanged()
    {
        var log = LogWithPauses();

        var (status, loaded) = HabitLogJson.Read(HabitLogJson.Write(log));

        Assert.Equal(LoadStatus.Loaded, status);
        Assert.Equal(log.Habits, loaded.Habits);
        Assert.Equal(log.Completions.ToHashSet(), loaded.Completions.ToHashSet());
        Assert.Equal(log.PausesFor(log.Habits[0].Id), loaded.PausesFor(loaded.Habits[0].Id));
        Assert.True(loaded.IsPaused(loaded.Habits[0].Id));
        Assert.False(loaded.IsPaused(loaded.Habits[1].Id));
    }

    [Fact]
    public void Version_1_data_is_migrated_with_no_pauses()
    {
        // A sample of what version 1 of the app saved.
        const string version1 = $$"""
            {"version":1,
             "habits":[{"id":"{{ReadId}}","name":"Read","createdOn":"2026-11-30"},
                       {"id":"{{WalkId}}","name":"Walk","createdOn":"2026-12-01"}],
             "completions":[{"habitId":"{{ReadId}}","date":"2026-11-30"},
                            {"habitId":"{{WalkId}}","date":"2026-12-02"},
                            {"habitId":"{{ReadId}}","date":"2026-12-04"}]}
            """;

        var (status, log) = HabitLogJson.Read(version1);

        Assert.Equal(LoadStatus.Loaded, status);
        Assert.Equal(["Read", "Walk"], log.Habits.Select(h => h.Name));
        Assert.Equal(new DateOnly(2026, 11, 30), log.Habits[0].CreatedOn);
        Assert.Equal(3, log.Completions.Count);
        Assert.True(log.IsCompleted(log.Habits[1].Id, new DateOnly(2026, 12, 2)));
        Assert.Empty(log.Pauses);
    }

    [Fact]
    public void Migrated_data_is_saved_as_the_current_version()
    {
        var (_, log) = HabitLogJson.Read($$"""{"version":1,"habits":[{"id":"{{ReadId}}","name":"Read","createdOn":"2026-11-30"}],"completions":[]}""");

        using var json = JsonDocument.Parse(HabitLogJson.Write(log));

        Assert.Equal(HabitLogJson.CurrentVersion, json.RootElement.GetProperty("version").GetInt32());
        Assert.Equal(0, json.RootElement.GetProperty("habits")[0].GetProperty("pauses").GetArrayLength());
    }

    [Fact]
    public void Pause_dates_after_today_are_not_corrupt()
    {
        var (status, _) = HabitLogJson.Read(CurrentJson($$"""[{"start":"{{Today.AddDays(3):yyyy-MM-dd}}","end":null}]"""));

        Assert.Equal(LoadStatus.Loaded, status);
    }

    public static TheoryData<string> CorruptPauses => new()
    {
        $$"""{"version":{{HabitLogJson.CurrentVersion}},"habits":[{"id":"{{ReadId}}","name":"Read","createdOn":"2026-12-01"}],"completions":[]}""",
        CurrentJson("null"),
        CurrentJson("[null]"),
        CurrentJson("""[{"end":"2026-12-05"}]"""),
        CurrentJson("""[{"start":"2026-12-2","end":null}]"""),
        CurrentJson("""[{"start":"02/12/2026","end":null}]"""),
        CurrentJson("""[{"start":"2026-12-02","end":"5 Dec 2026"}]"""),
        // Breaks the domain rules (checked in detail by HabitLogRestoreTests).
        CurrentJson("""[{"start":"2026-11-30","end":null}]"""),
        CurrentJson("""[{"start":"2026-12-04","end":"2026-12-02"}]"""),
        CurrentJson("""[{"start":"2026-12-02","end":null},{"start":"2026-12-06","end":"2026-12-07"}]"""),
    };

    [Theory]
    [MemberData(nameof(CorruptPauses))]
    public void Pauses_that_are_missing_malformed_or_break_the_rules_are_corrupt(string json)
    {
        var (status, log) = HabitLogJson.Read(json);

        Assert.Equal(LoadStatus.Corrupt, status);
        Assert.Empty(log.Habits);
    }
}
