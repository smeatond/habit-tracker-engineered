using System.Globalization;
using HabitTracker.Domain;
using HabitTracker.Tests;
using HabitTracker.Web.Services;
using HabitTracker.Web.Storage;

namespace HabitTracker.Web.Tests;

public class DataExporterTests
{
    private static readonly DateOnly Today = new(2026, 12, 4);

    private readonly FakeFileDownload _fileDownload = new();

    private static HabitLog SampleLog()
    {
        var log = HabitLog.Empty.AddHabit("Read", new DateOnly(2026, 11, 30)).Log;
        log = log.AddHabit("Walk", Today).Log;
        log = log.Toggle(log.Habits[0].Id, new DateOnly(2026, 11, 30), Today).Log;
        return log.Toggle(log.Habits[1].Id, Today, Today).Log;
    }

    [Fact]
    public async Task Downloads_every_habit_and_completion_named_with_todays_local_date()
    {
        var time = new TestTimeProvider(
            new DateTimeOffset(2026, 12, 31, 23, 30, 0, TimeSpan.Zero),
            TimeZoneInfo.CreateCustomTimeZone("UTC+2", TimeSpan.FromHours(2), "UTC+2", "UTC+2"));
        var exporter = new DataExporter(_fileDownload, time);
        var log = SampleLog();

        await exporter.ExportAsync(log);

        var (fileName, contents) = Assert.Single(_fileDownload.Downloads);
        Assert.Equal("habit-tracker-backup-2027-01-01.json", fileName);
        var (status, exported) = HabitLogJson.Read(contents);
        Assert.Equal(LoadStatus.Loaded, status);
        Assert.Equal(log.Habits, exported.Habits);
        Assert.Equal(log.Completions.ToHashSet(), exported.Completions.ToHashSet());
    }

    [Fact]
    public async Task An_empty_log_exports_as_a_valid_backup()
    {
        var exporter = new DataExporter(_fileDownload, TestTimeProvider.AtMiddayOn(Today));

        await exporter.ExportAsync(HabitLog.Empty);

        Assert.Equal(HabitLogJson.Write(HabitLog.Empty), Assert.Single(_fileDownload.Downloads).Contents);
    }

    [Fact]
    public void The_file_name_date_does_not_depend_on_the_culture()
    {
        var originalCulture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ar-SA");
        try
        {
            Assert.Equal("habit-tracker-backup-2028-02-29.json", DataExporter.FileName(new DateOnly(2028, 2, 29)));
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
        var exporter = new DataExporter(_fileDownload, TestTimeProvider.AtMiddayOn(Today));

        Assert.False(await exporter.ExportAsync(SampleLog()));
    }
}
