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
        var trimmed = name.Trim();

        var status = !HasVisibleCharacter(trimmed) ? HabitNameStatus.Empty
            : trimmed.Length > MaxLength ? HabitNameStatus.TooLong
            : HabitNameStatus.Valid;

        return new HabitNameValidation(status, trimmed);
    }

    /// <summary>Ordinal so the result never depends on the device's language (ADR-0004).</summary>
    public static bool IsSameName(string first, string second) =>
        string.Equals(first.Trim(), second.Trim(), StringComparison.OrdinalIgnoreCase);

    // Trim() leaves zero-width characters (Unicode category Cf) in place, so a name
    // made only of those would look blank.
    private static bool HasVisibleCharacter(string name) =>
        name.Any(c => !char.IsWhiteSpace(c) && char.GetUnicodeCategory(c) != UnicodeCategory.Format);
}
