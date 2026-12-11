namespace HabitTracker.Domain;

/// <summary>The months a habit's history can show, from its creation month to the current month (US-08 AC2).</summary>
public sealed record HistoryMonths(DateOnly Earliest, DateOnly Latest)
{
    public static HistoryMonths For(Habit habit, DateOnly today)
    {
        var latest = Month.FirstDayOf(today);
        // If the clock has gone back to before the habit was created, only the current month can be shown.
        var creationMonth = Month.FirstDayOf(habit.CreatedOn);
        return new HistoryMonths(creationMonth < latest ? creationMonth : latest, latest);
    }

    public bool HasBefore(DateOnly month) => Month.FirstDayOf(month) > Earliest;

    public bool HasAfter(DateOnly month) => Month.FirstDayOf(month) < Latest;

    public DateOnly Clamp(DateOnly month)
    {
        var first = Month.FirstDayOf(month);
        return first < Earliest ? Earliest : first > Latest ? Latest : first;
    }
}
