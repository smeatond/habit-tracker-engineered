using HabitTracker.Tests;
using HabitTracker.Web.Components;
using HabitTracker.Web.Services;
using HabitTracker.Web.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace HabitTracker.Web.Tests;

public class StorageMessagesTests : BunitContext
{
    private static readonly StoredBackup FirstBackup = new(LocalStorageHabitStore.BackupKeyPrefix + "1", "{ first");
    private static readonly StoredBackup SecondBackup = new(LocalStorageHabitStore.BackupKeyPrefix + "2", "{ second");

    private readonly FakeFileDownload _fileDownload = new();

    public StorageMessagesTests()
    {
        Services.AddSingleton(new BackupDownloader(_fileDownload, TestTimeProvider.AtMiddayOn(new DateOnly(2026, 12, 4))));
    }

    private IRenderedComponent<StorageMessages> RenderMessages(
        LoadStatus status, bool changesAreNotSaved = false, params StoredBackup[] backups) =>
        Render<StorageMessages>(parameters => parameters
            .Add(p => p.LoadStatus, status)
            .Add(p => p.ChangesAreNotSaved, changesAreNotSaved)
            .Add(p => p.Backups, backups));

    [Fact]
    public void Shows_nothing_when_storage_is_working()
    {
        var cut = RenderMessages(LoadStatus.Loaded);

        Assert.Empty(cut.FindAll(".storage-message"));
    }

    [Fact]
    public void Live_regions_are_present_before_any_message_so_it_is_announced()
    {
        var cut = RenderMessages(LoadStatus.Loaded);

        Assert.Equal("alert", cut.Find(".storage-warning-region").GetAttribute("role"));
        Assert.Equal("status", cut.Find(".storage-backup-region").GetAttribute("role"));
    }

    [Fact]
    public void Warns_in_words_that_changes_will_not_be_saved()
    {
        var cut = RenderMessages(LoadStatus.Unavailable, changesAreNotSaved: true);

        var warning = cut.Find(".storage-warning-region .storage-warning").TextContent;
        Assert.Contains("Changes won't be saved.", warning);
        Assert.Contains("storage is blocked or full", warning);
    }

    [Fact]
    public void Data_from_a_newer_version_asks_for_a_reload()
    {
        var cut = RenderMessages(LoadStatus.NewerVersion, changesAreNotSaved: true);

        var warning = cut.Find(".storage-warning").TextContent;
        Assert.Contains("Changes won't be saved.", warning);
        Assert.Contains("Reload the page", warning);
    }

    [Fact]
    public void Corrupt_data_explains_what_happened_and_offers_the_download()
    {
        var cut = RenderMessages(LoadStatus.Corrupt, backups: FirstBackup);

        Assert.Contains("couldn't be read", cut.Find(".storage-backup-region .storage-backup").TextContent);
        Assert.Equal("Download backup", cut.Find(".storage-backup button").TextContent);
        Assert.Empty(cut.FindAll(".storage-warning"));
    }

    [Fact]
    public void The_backup_message_is_worded_to_stay_true_after_habits_are_added_again()
    {
        var cut = RenderMessages(LoadStatus.Loaded, backups: FirstBackup);

        Assert.Equal(
            "Some saved data couldn't be read, so it was kept as a backup and Habit Tracker started again from an empty list. Download the backup to keep a copy.",
            cut.Find(".storage-backup p").TextContent);
    }

    [Fact]
    public void Each_backup_gets_its_own_clearly_labelled_download()
    {
        var cut = RenderMessages(LoadStatus.Loaded, backups: [FirstBackup, SecondBackup]);

        Assert.Equal(
            ["Download backup 1 of 2", "Download backup 2 of 2"],
            cut.FindAll(".storage-backup button").Select(b => b.TextContent));
    }

    [Fact]
    public void Downloading_saves_that_backup_unchanged()
    {
        var cut = RenderMessages(LoadStatus.Loaded, backups: [FirstBackup, SecondBackup]);

        cut.FindAll(".storage-backup button")[1].Click();

        Assert.Equal(("habit-tracker-corrupt-backup-2026-12-04.json", "{ second"), Assert.Single(_fileDownload.Downloads));
        Assert.Empty(cut.FindAll(".download-error"));
    }

    [Fact]
    public void A_failed_download_says_so_and_a_retry_that_works_clears_it()
    {
        var cut = RenderMessages(LoadStatus.Corrupt, backups: FirstBackup);
        _fileDownload.Succeeds = false;

        cut.Find(".storage-backup button").Click();
        var errorShown = cut.FindAll(".download-error").Count == 1;
        _fileDownload.Succeeds = true;
        cut.Find(".storage-backup button").Click();

        Assert.True(errorShown);
        Assert.Empty(cut.FindAll(".download-error"));
    }

    [Fact]
    public void Both_messages_show_when_the_data_was_corrupt_and_saving_also_fails()
    {
        var cut = RenderMessages(LoadStatus.Corrupt, changesAreNotSaved: true, FirstBackup);

        Assert.Single(cut.FindAll(".storage-warning"));
        Assert.Single(cut.FindAll(".storage-backup"));
    }

    [Fact]
    public void The_backup_message_says_where_backups_can_be_deleted()
    {
        var cut = RenderMessages(LoadStatus.Corrupt, backups: FirstBackup);

        var link = cut.Find(".storage-backup a");
        Assert.Equal("settings", link.GetAttribute("href"));
        Assert.Equal("Settings", link.TextContent);
    }

    [Fact]
    public void The_settings_link_can_be_left_out_on_the_settings_page()
    {
        var cut = Render<StorageMessages>(parameters => parameters
            .Add(p => p.LoadStatus, LoadStatus.Corrupt)
            .Add(p => p.Backups, [FirstBackup])
            .Add(p => p.LinkToSettings, false));

        Assert.Empty(cut.FindAll(".storage-backup a"));
    }
}
