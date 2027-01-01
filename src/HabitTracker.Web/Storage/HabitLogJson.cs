using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using HabitTracker.Domain;

namespace HabitTracker.Web.Storage;

/// <summary>Converts the habit log to and from the stored JSON shape (ADR-0007, ADR-0014, US-04 AC5, AC6).</summary>
public static class HabitLogJson
{
    public const int CurrentVersion = 2;

    /// <summary>Before pauses (US-11). Migrated on read, for loading and import alike (ADR-0012).</summary>
    private const int VersionWithoutPauses = 1;

    /// <summary>Part of the stored data shape, so kept separate from display formats, which may change.</summary>
    private const string DateFormat = "yyyy-MM-dd";

    public static string Write(HabitLog log)
    {
        var data = new StoredData(
            CurrentVersion,
            [.. log.Habits.Select(h => new StoredHabit(
                h.Id.Value.ToString(),
                h.Name,
                FormatDate(h.CreatedOn),
                [.. log.PausesFor(h.Id).Select(p => new StoredPause(FormatDate(p.Start), p.End is { } end ? FormatDate(end) : null))]))],
            [.. log.Completions
                .OrderBy(c => c.Day)
                .ThenBy(c => c.HabitId.Value)
                .Select(c => new StoredCompletion(c.HabitId.Value.ToString(), FormatDate(c.Day)))]);

        return JsonSerializer.Serialize(data, HabitLogJsonContext.Default.StoredData);
    }

    /// <returns><see cref="LoadStatus.Loaded"/> with the log, or another status with an empty log.</returns>
    public static (LoadStatus Status, HabitLog Log) Read(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var version = ReadVersion(document.RootElement);
            if (version > CurrentVersion)
            {
                return (LoadStatus.NewerVersion, HabitLog.Empty);
            }

            var data = version switch
            {
                CurrentVersion => document.RootElement.Deserialize(HabitLogJsonContext.Default.StoredData),
                VersionWithoutPauses => MigrateFromVersion1(document.RootElement.Deserialize(HabitLogJsonContext.Default.StoredData)),
                _ => null,
            };
            var log = data is null ? null : ToLog(data);

            return log is null ? (LoadStatus.Corrupt, HabitLog.Empty) : (LoadStatus.Loaded, log);
        }
        catch (JsonException)
        {
            return (LoadStatus.Corrupt, HabitLog.Empty);
        }
    }

    /// <summary>Version 1 habits had no pauses; any <c>pauses</c> field in them is ignored.</summary>
    private static StoredData? MigrateFromVersion1(StoredData? data) =>
        data is null ? null : data with { Habits = data.Habits?.Select(h => h is null ? null : h with { Pauses = [] }).ToList() };

    private static int? ReadVersion(JsonElement root) =>
        root.ValueKind == JsonValueKind.Object
        && root.TryGetProperty("version", out var version)
        && version.ValueKind == JsonValueKind.Number
        && version.TryGetInt32(out var number)
            ? number
            : null;

    private static HabitLog? ToLog(StoredData data)
    {
        if (data.Habits is null || data.Completions is null)
        {
            return null;
        }

        var habits = data.Habits.Select(ToHabit).ToList();
        var completions = data.Completions.Select(ToCompletion).ToList();
        if (habits.Contains(null) || completions.Contains(null))
        {
            return null;
        }

        var pauses = data.Habits.Zip(habits, (stored, habit) => ToPauses(stored!.Pauses, habit!.Id)).ToList();
        if (pauses.Contains(null))
        {
            return null;
        }

        return HabitLog.TryRestore(habits.OfType<Habit>(), completions.OfType<Completion>(), pauses.SelectMany(p => p!));
    }

    private static Habit? ToHabit(StoredHabit? stored) =>
        stored is { Name: not null }
        && TryParseId(stored.Id, out var id)
        && TryParseDate(stored.CreatedOn, out var createdOn)
            ? new Habit(id, stored.Name, createdOn)
            : null;

    private static Completion? ToCompletion(StoredCompletion? stored) =>
        stored is not null
        && TryParseId(stored.HabitId, out var habitId)
        && TryParseDate(stored.Date, out var day)
            ? new Completion(habitId, day)
            : null;

    /// <summary>The list is required; null if it's missing or any pause in it is malformed.</summary>
    private static List<PausePeriod>? ToPauses(List<StoredPause?>? stored, HabitId habitId)
    {
        var pauses = stored?.Select(p => ToPause(p, habitId)).ToList();
        return pauses is null || pauses.Contains(null) ? null : [.. pauses.OfType<PausePeriod>()];
    }

    private static PausePeriod? ToPause(StoredPause? stored, HabitId habitId) =>
        stored is not null
        && TryParseDate(stored.Start, out var start)
        && TryParseOptionalDate(stored.End, out var end)
            ? new PausePeriod(habitId, start, end)
            : null;

    private static bool TryParseId(string? text, out HabitId id)
    {
        var parsed = Guid.TryParseExact(text, "D", out var guid);
        id = new HabitId(guid);
        return parsed;
    }

    private static bool TryParseDate(string? text, out DateOnly day) =>
        DateOnly.TryParseExact(text, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out day);

    /// <summary>No date (null) is valid: the habit is still paused.</summary>
    private static bool TryParseOptionalDate(string? text, out DateOnly? day)
    {
        day = null;
        if (text is null)
        {
            return true;
        }

        var parsed = TryParseDate(text, out var date);
        day = date;
        return parsed;
    }

    private static string FormatDate(DateOnly day) => day.ToString(DateFormat, CultureInfo.InvariantCulture);

    internal sealed record StoredData(int? Version, List<StoredHabit?>? Habits, List<StoredCompletion?>? Completions);

    internal sealed record StoredHabit(string? Id, string? Name, string? CreatedOn, List<StoredPause?>? Pauses);

    /// <summary><c>End</c> is the resume day; null while still paused (ADR-0014).</summary>
    internal sealed record StoredPause(string? Start, string? End);

    internal sealed record StoredCompletion(string? HabitId, string? Date);
}

/// <summary>Source-generated so serialisation survives IL trimming in Release builds.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(HabitLogJson.StoredData))]
internal sealed partial class HabitLogJsonContext : JsonSerializerContext;
