using System.Globalization;
using HabitTracker.Domain;
using HabitTracker.Web.Browser;
using HabitTracker.Web.Components;
using HabitTracker.Web.Storage;

namespace HabitTracker.Web.Services;

/// <summary>Downloads a corrupt-data backup exactly as it was stored (US-04 AC3, AC7).</summary>
public sealed class BackupDownloader(IFileDownload fileDownload, TimeProvider timeProvider)
{
    public Task<bool> DownloadAsync(StoredBackup backup) =>
        fileDownload.DownloadJsonAsync(FileName(timeProvider.GetLocalToday()), backup.Contents);

    public static string FileName(DateOnly today) =>
        $"habit-tracker-corrupt-backup-{today.ToString(DisplayFormats.IsoDate, CultureInfo.InvariantCulture)}.json";
}
