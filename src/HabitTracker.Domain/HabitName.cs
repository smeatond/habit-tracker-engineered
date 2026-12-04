using System.Globalization;

namespace HabitTracker.Domain;

public enum HabitNameStatus
{
    Valid,
    Empty,
    TooLong,
}

public sealed record HabitNameValidation(HabitNameStatus Status, string TrimmedName);

public static class HabitName
{
    /// <summary>Measured in UTF-16 code units, the same way browsers count characters.</summary>
    public const int MaxLength = 50;

    /// <summary>From this length, the character count is announced to screen readers.</summary>
    public const int LengthWarningThreshold = 40;

    public static HabitNameValidation Validate(string name)
    {
        var trimmed = Trim(name);

        var status = trimmed.Length == 0 ? HabitNameStatus.Empty
            : trimmed.Length > MaxLength ? HabitNameStatus.TooLong
            : HabitNameStatus.Valid;

        return new HabitNameValidation(status, trimmed);
    }

    /// <summary>Ordinal so the result never depends on the device's language (ADR-0004).</summary>
    public static bool IsSameName(string first, string second) =>
        string.Equals(Trim(first), Trim(second), StringComparison.OrdinalIgnoreCase);

    // string.Trim() keeps zero-width characters (Unicode category Cf), which are invisible
    // and often pasted from web pages, so "\u200BRead" would otherwise look like "Read" but not match it.
    private static string Trim(string name)
    {
        var start = 0;
        var end = name.Length;
        while (start < end && IsInvisibleEdge(name[start]))
        {
            start++;
        }
        while (end > start && IsInvisibleEdge(name[end - 1]))
        {
            end--;
        }
        return name[start..end];
    }

    private static bool IsInvisibleEdge(char c) =>
        char.IsWhiteSpace(c) || char.GetUnicodeCategory(c) == UnicodeCategory.Format;
}
