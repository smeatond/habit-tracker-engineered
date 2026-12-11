namespace HabitTracker.Domain;

/// <summary>Completed days out of active days so far this week, today included (US-06 AC3, AC4).</summary>
public sealed record WeekProgress(int Done, int ActiveDays)
{
    /// <summary>A whole-number percent, or null when there are no active days to divide by.</summary>
    public int? Percent => ActiveDays == 0
        ? null
        : (int)Math.Round(100.0 * Done / ActiveDays, MidpointRounding.AwayFromZero);
}
