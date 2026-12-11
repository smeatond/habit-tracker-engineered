using System.Globalization;
using HabitTracker.Domain;
using HabitTracker.Web.Browser;
using HabitTracker.Web.Storage;

namespace HabitTracker.Web.Services;

/// <summary>Downloads all habits and completions in the stored data shape, so the file can be imported again (US-10 AC1).</summary>
public sealed class DataExporter(IFileDownload fileDownload, TimeProvider timeProvider)
{
    /// <summary>Set by the spec (US-10 AC1), so kept separate from display formats, which may change.</summary>
    private const string FileNameDateFormat = "yyyy-MM-dd";

    public Task<bool> ExportAsync(HabitLog log) =>
        fileDownload.DownloadJsonAsync(FileName(timeProvider.GetLocalToday()), HabitLogJson.Write(log));

    public static string FileName(DateOnly today) =>
        $"habit-tracker-backup-{today.ToString(FileNameDateFormat, CultureInfo.InvariantCulture)}.json";
}
