using HabitTracker.Domain;

namespace HabitTracker.Web.Components;

public static class HistoryLink
{
    /// <summary>Relative, so it works under the GitHub Pages base path.</summary>
    public static string For(Habit habit) => $"habit/{habit.Id.Value}";
}
