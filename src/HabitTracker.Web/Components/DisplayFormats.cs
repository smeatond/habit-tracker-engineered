namespace HabitTracker.Web.Components;

public static class DisplayFormats
{
    /// <summary>Day and month names come from the current culture, e.g. "Thu 3 Dec".</summary>
    public const string ShortDate = "ddd d MMM";

    /// <summary>Abbreviated day name from the current culture, e.g. "Thu".</summary>
    public const string DayName = "ddd";

    /// <summary>Day and month from the current culture, e.g. "3 Dec".</summary>
    public const string DayMonth = "d MMM";

    /// <summary>Month name and year from the current culture, e.g. "December 2026".</summary>
    public const string MonthYear = "MMMM yyyy";

    /// <summary>Machine-readable date for the HTML <c>datetime</c> attribute.</summary>
    public const string IsoDate = "yyyy-MM-dd";
}
