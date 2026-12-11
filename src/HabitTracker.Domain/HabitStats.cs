namespace HabitTracker.Domain;

/// <summary>
/// A habit's statistics up to today (US-09). Completions after today, left by a clock that went back, are ignored.
/// </summary>
/// <param name="DaysCounted">Active days before today, plus today once it's done (Decision 5).</param>
public sealed record HabitStats(int CurrentStreak, int LongestStreak, int TotalCompletions, int DaysCounted)
{
    public int? CompletionRatePercent => Percentage.Of(TotalCompletions, DaysCounted);
}
