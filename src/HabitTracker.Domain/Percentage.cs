namespace HabitTracker.Domain;

public static class Percentage
{
    /// <summary>A whole-number percent rounded to nearest, halves up, or null when there's nothing to divide by.</summary>
    public static int? Of(int done, int total) => total == 0
        ? null
        : (int)Math.Round(100.0 * done / total, MidpointRounding.AwayFromZero);
}
