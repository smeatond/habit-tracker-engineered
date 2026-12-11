using System.Globalization;
using HabitTracker.Domain;
using HabitTracker.Tests;
using HabitTracker.Web.Browser;
using HabitTracker.Web.Pages;
using HabitTracker.Web.Services;
using HabitTracker.Web.Storage;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace HabitTracker.Web.Tests;

public class SettingsPageTests : BunitContext
{
    private static readonly DateOnly Today = new(2026, 12, 4);
    private static readonly StoredBackup FirstBackup = new(LocalStorageHabitStore.BackupKeyPrefix + "1", "{ first");
    private static readonly StoredBackup SecondBackup = new(LocalStorageHabitStore.BackupKeyPrefix + "2", "{ second");

    private readonly FakeHabitStore _store = new();
    private readonly FakeFileDownload _fileDownload = new();
    private readonly FakeModalDialog _dialog = new();

    public SettingsPageTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
        var time = TestTimeProvider.AtMiddayOn(Today);
        Services.AddSingleton<TimeProvider>(time);
        Services.AddSingleton<IHabitStore>(_store);
        Services.AddSingleton<IAppFocusEvents>(new FakeAppFocusEvents());
        Services.AddSingleton<IFileDownload>(_fileDownload);
        Services.AddSingleton<IModalDialog>(_dialog);
        Services.AddSingleton<BackupDownloader>();
        Services.AddSingleton<DataExporter>();
        Services.AddSingleton(new ImportFileReader(NullLogger<ImportFileReader>.Instance));
        Services.AddSingleton<HabitTrackerService>();
    }

    private HabitTrackerService Tracker => Services.GetRequiredService<HabitTrackerService>();

    /// <summary>Habits named <paramref name="names"/>, each completed on <paramref name="completionsEach"/> days up to today.</summary>
    private static HabitLog LogWith(int completionsEach, params string[] names)
    {
        var log = HabitLog.Empty;
        foreach (var name in names)
        {
            log = log.AddHabit(name, Today.AddDays(-HabitLog.EditableWindowDays)).Log;
            var habit = log.Habits[^1];
            for (var day = 0; day < completionsEach; day++)
            {
                log = log.Toggle(habit.Id, Today.AddDays(-day), Today).Log;
            }
        }
        return log;
    }

    private IRenderedComponent<Settings> RenderWith(HabitLog log, params StoredBackup[] backups)
    {
        _store.LoadResult = new LoadResult(LoadStatus.Loaded, log, backups);
        return Render<Settings>();
    }

    private static void Upload(IRenderedComponent<Settings> cut, string contents, string fileName = "backup.json") =>
        cut.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromText(contents, fileName));

    private static void Click(IRenderedComponent<Settings> cut, string text) =>
        cut.FindAll("button").Single(b => b.TextContent.Trim() == text).Click();

    // ---- AC5: where the data lives ----

    [Fact]
    public void Says_plainly_that_data_is_only_in_this_browser_and_recommends_exporting()
    {
        var cut = RenderWith(HabitLog.Empty);

        var notice = cut.Find(".storage-notice").TextContent;
        Assert.Contains("stored only in this browser on this device", notice);
        Assert.Contains("Export your data regularly", notice);
    }

    [Fact]
    public void Offers_export_and_import_only_once_the_stored_data_has_loaded()
    {
        var load = _store.HoldNextLoad();

        var cut = Render<Settings>();
        var buttonsWhileLoading = cut.FindAll("button").Count;
        var filePickersWhileLoading = cut.FindComponents<InputFile>().Count;
        load.SetResult(new LoadResult(LoadStatus.Loaded, HabitLog.Empty, []));

        Assert.Equal(0, buttonsWhileLoading);
        Assert.Equal(0, filePickersWhileLoading);
        cut.WaitForAssertion(() => Assert.Single(cut.FindComponents<InputFile>()));
    }

    // ---- AC1: export ----

    [Fact]
    public void Export_downloads_every_habit_and_completion()
    {
        var log = LogWith(2, "Read", "Walk");
        var cut = RenderWith(log);

        Click(cut, "Export data");

        Assert.Equal(("habit-tracker-backup-2026-12-04.json", HabitLogJson.Write(log)), Assert.Single(_fileDownload.Downloads));
        Assert.Empty(cut.FindAll(".export-error"));
    }

    [Fact]
    public void A_failed_export_says_so()
    {
        _fileDownload.Succeeds = false;
        var cut = RenderWith(LogWith(1, "Read"));

        Click(cut, "Export data");

        Assert.Equal("The export couldn't be downloaded. Please try again.", cut.Find(".export-error").TextContent);
    }

    // ---- AC2: import a valid backup ----

    [Fact]
    public void A_valid_backup_shows_a_summary_and_a_warning_and_changes_nothing_yet()
    {
        var current = LogWith(1, "Read");
        var cut = RenderWith(current);

        Upload(cut, HabitLogJson.Write(LogWith(3, "Swim", "Stretch", "Cook", "Walk")));

        var confirm = cut.Find(".import-confirm");
        Assert.Equal("Import “backup.json”?", confirm.QuerySelector("h3")!.TextContent);
        Assert.Contains("4 habits, 12 completions", confirm.TextContent);
        Assert.Contains("replaces all your current habits and history", confirm.TextContent);
        Assert.Same(current, Tracker.Log);
        Assert.Equal(0, _store.SaveAttempts);
    }

    [Fact]
    public void The_summary_says_habit_and_completion_for_one_of_each()
    {
        var cut = RenderWith(HabitLog.Empty);

        Upload(cut, HabitLogJson.Write(LogWith(1, "Swim")));

        Assert.Contains("1 habit, 1 completion.", cut.Find(".import-confirm").TextContent);
    }

    [Fact]
    public void Focus_moves_to_the_summary_so_it_is_read_out()
    {
        var cut = RenderWith(HabitLog.Empty);

        Upload(cut, HabitLogJson.Write(LogWith(1, "Swim")));

        JSInterop.VerifyFocusAsyncInvoke();
    }

    [Fact]
    public void Confirming_replaces_the_data_and_says_what_was_imported()
    {
        var cut = RenderWith(LogWith(1, "Read"));
        var imported = LogWith(2, "Swim");

        Upload(cut, HabitLogJson.Write(imported));
        Click(cut, "Replace my data");

        Assert.Equal(["Swim"], Tracker.Log.Habits.Select(h => h.Name));
        Assert.Equal(imported.Completions.ToHashSet(), Tracker.Log.Completions.ToHashSet());
        Assert.Same(Tracker.Log, _store.LastSaved);
        Assert.Empty(cut.FindAll(".import-confirm"));
        Assert.Equal("Imported 1 habit, 2 completions.", cut.Find(".import-status").TextContent);
    }

    [Fact]
    public void Cancelling_keeps_the_current_data()
    {
        var current = LogWith(1, "Read");
        var cut = RenderWith(current);

        Upload(cut, HabitLogJson.Write(LogWith(1, "Swim")));
        Click(cut, "Cancel");

        Assert.Empty(cut.FindAll(".import-confirm"));
        Assert.Same(current, Tracker.Log);
        Assert.Equal(0, _store.SaveAttempts);
    }

    [Fact]
    public void The_same_file_can_be_chosen_again_after_cancelling()
    {
        var cut = RenderWith(HabitLog.Empty);
        var picker = cut.FindComponent<InputFile>().Instance;

        Upload(cut, HabitLogJson.Write(LogWith(1, "Swim")));
        Click(cut, "Cancel");

        Assert.NotSame(picker, cut.FindComponent<InputFile>().Instance);
    }

    // ---- AC3: invalid files ----

    [Theory]
    [InlineData("{ this is not json")]
    [InlineData("""{"habits":[],"completions":[]}""")]
    public void An_invalid_file_shows_an_error_and_changes_nothing(string contents)
    {
        var current = LogWith(1, "Read");
        var cut = RenderWith(current);

        Upload(cut, contents, "notes.json");

        Assert.Equal("“notes.json” isn't a Habit Tracker backup, or it's damaged. Your data hasn't changed.",
            cut.Find(".import-error").TextContent);
        Assert.Empty(cut.FindAll(".import-confirm"));
        Assert.Same(current, Tracker.Log);
        Assert.Equal(0, _store.SaveAttempts);
    }

    [Fact]
    public void A_backup_from_a_newer_version_says_to_reload()
    {
        var cut = RenderWith(HabitLog.Empty);

        Upload(cut, $$"""{"version":{{HabitLogJson.CurrentVersion + 1}},"habits":[],"completions":[]}""");

        Assert.Equal(
            "“backup.json” was exported by a newer version of Habit Tracker. Reload the page to get the latest version, then try again. Your data hasn't changed.",
            cut.Find(".import-error").TextContent);
    }

    [Fact]
    public void Choosing_an_invalid_file_drops_an_import_waiting_for_confirmation()
    {
        var cut = RenderWith(HabitLog.Empty);
        Upload(cut, HabitLogJson.Write(LogWith(1, "Swim")));

        Upload(cut, "not json");

        Assert.Empty(cut.FindAll(".import-confirm"));
        Assert.Single(cut.FindAll(".import-error"));
    }

    [Fact]
    public async Task A_change_with_no_file_leaves_the_last_result_alone()
    {
        var cut = RenderWith(HabitLog.Empty);
        Upload(cut, "not json");

        // bUnit can't upload zero files, so raise the change event the browser sends after a cancelled picker.
        var picker = cut.FindComponent<InputFile>().Instance;
        await cut.InvokeAsync(() => picker.OnChange.InvokeAsync(new InputFileChangeEventArgs([])));

        Assert.Single(cut.FindAll(".import-error"));
        Assert.Empty(cut.FindAll(".import-confirm"));
    }

    [Fact]
    public void Import_errors_are_in_a_live_region_that_is_there_from_the_start()
    {
        var cut = RenderWith(HabitLog.Empty);

        Assert.Equal("alert", cut.Find(".import-error-region").GetAttribute("role"));
        Assert.Equal("status", cut.Find(".import-status").GetAttribute("role"));
    }

    // ---- AC6: delete corrupt-data backups ----

    [Fact]
    public void There_is_nothing_to_delete_without_backups()
    {
        var cut = RenderWith(HabitLog.Empty);

        Assert.Empty(cut.FindAll(".backups"));
    }

    [Fact]
    public void Deleting_backups_asks_first()
    {
        var cut = RenderWith(HabitLog.Empty, FirstBackup, SecondBackup);

        Click(cut, "Delete backups");

        Assert.Empty(_store.DeletedBackups);
        Assert.Equal("Delete 2 backups?", cut.Find("dialog h2").TextContent);
    }

    [Fact]
    public void Confirming_deletes_every_backup_and_the_message_goes_away()
    {
        var cut = RenderWith(HabitLog.Empty, FirstBackup, SecondBackup);

        Click(cut, "Delete backups");
        cut.Find("dialog button.confirm").Click();

        Assert.Equal([FirstBackup, SecondBackup], _store.DeletedBackups);
        Assert.Empty(cut.FindAll(".backups"));
        Assert.Empty(cut.FindAll(".storage-backup"));
        Assert.Equal("Backups deleted.", cut.Find(".backups-status").TextContent);
    }

    [Fact]
    public void A_failed_delete_says_so_and_keeps_the_backups()
    {
        _store.DeletesSucceed = false;
        var cut = RenderWith(HabitLog.Empty, FirstBackup);

        Click(cut, "Delete backup");
        cut.Find("dialog button.confirm").Click();

        Assert.Equal("The backup couldn't be deleted. Please try again.", cut.Find(".backups-error").TextContent);
        Assert.Single(cut.FindAll(".storage-backup"));
    }

    [Fact]
    public void The_message_about_backups_does_not_link_to_the_page_it_is_on()
    {
        var cut = RenderWith(HabitLog.Empty, FirstBackup);

        Assert.Empty(cut.FindAll(".storage-backup a"));
    }
}
