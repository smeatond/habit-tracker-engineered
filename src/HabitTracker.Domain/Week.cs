namespace HabitTracker.Domain;

/// <summary>Weeks run Monday to Sunday, whatever the culture says (ADR-0005).</summary>
public static class Week
{
    public const int DaysInWeek = 7;

    public static IReadOnlyList<DateOnly> DaysContaining(DateOnly day)
    {
        var daysSinceMonday = ((int)day.DayOfWeek - (int)DayOfWeek.Monday + DaysInWeek) % DaysInWeek;
        var monday = day.AddDays(-daysSinceMonday);
        return Enumerable.Range(0, DaysInWeek).Select(monday.AddDays).ToList();
    }
}
