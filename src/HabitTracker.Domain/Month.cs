namespace HabitTracker.Domain;

/// <summary>Calendar months, each identified by its first day.</summary>
public static class Month
{
    public static DateOnly FirstDayOf(DateOnly day) => new(day.Year, day.Month, 1);

    public static IReadOnlyList<DateOnly> DaysContaining(DateOnly day)
    {
        var first = FirstDayOf(day);
        return Enumerable.Range(0, DateTime.DaysInMonth(first.Year, first.Month)).Select(first.AddDays).ToList();
    }
}
