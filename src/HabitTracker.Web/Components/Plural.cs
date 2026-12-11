namespace HabitTracker.Web.Components;

public static class Plural
{
    /// <summary>A count with the word that fits it, e.g. "1 day" or "3 days".</summary>
    public static string Count(int count, string one, string many) => $"{count} {(count == 1 ? one : many)}";
}
