using System.Globalization;
using HabitTracker.Tests;
using HabitTracker.Web.Services;
using HabitTracker.Web.Storage;

namespace HabitTracker.Web.Tests;

public class BackupDownloaderTests
{
    private static readonly StoredBackup Backup = new(LocalStorageHabitStore.BackupKeyPrefix + "1", "{ not json");

    private readonly FakeFileDownload _fileDownload = new();

    [Fact]
    public async Task Downloads_the_backup_unchanged_named_with_todays_local_date()
    {
        var time = new TestTimeProvider(
            new DateTimeOffset(2026, 12, 31, 23, 30, 0, TimeSpan.Zero),
            TimeZoneInfo.CreateCustomTimeZone("UTC+2", TimeSpan.FromHours(2), "UTC+2", "UTC+2"));
        var downloader = new BackupDownloader(_fileDownload, time);

        await downloader.DownloadAsync(Backup);

        Assert.Equal(("habit-tracker-corrupt-backup-2027-01-01.json", "{ not json"), Assert.Single(_fileDownload.Downloads));
    }

    [Fact]
    public void The_file_name_date_does_not_depend_on_the_culture()
    {
        var originalCulture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ar-SA");
        try
        {
            Assert.Equal("habit-tracker-corrupt-backup-2028-02-29.json", BackupDownloader.FileName(new DateOnly(2028, 2, 29)));
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    [Fact]
    public async Task Reports_a_failed_download()
    {
        _fileDownload.Succeeds = false;
        var downloader = new BackupDownloader(_fileDownload, TestTimeProvider.AtMiddayOn(new DateOnly(2026, 12, 4)));

        Assert.False(await downloader.DownloadAsync(Backup));
    }
}
