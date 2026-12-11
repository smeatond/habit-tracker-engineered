namespace HabitTracker.Domain;

/// <summary>Weeks run Monday to Sunday, whatever the culture says (ADR-0005).</summary>
public static class Week
{
    public const int DaysInWeek = 7;

    public static IReadOnlyList<DateOnly> DaysContaining(DateOnly day)
    {
        var monday = day.AddDays(-DaysSinceMonday(day));
        return Enumerable.Range(0, DaysInWeek).Select(monday.AddDays).ToList();
    }

    /// <summary>0 for Monday up to 6 for Sunday.</summary>
    public static int DaysSinceMonday(DateOnly day) =>
        ((int)day.DayOfWeek - (int)DayOfWeek.Monday + DaysInWeek) % DaysInWeek;
}
