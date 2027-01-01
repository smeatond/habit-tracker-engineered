namespace HabitTracker.Domain;

/// <summary>A stretch of days a habit was paused (US-11, ADR-0014). <paramref name="End"/> is the resume day, which isn't paused; null while still paused.</summary>
public sealed record PausePeriod(HabitId HabitId, DateOnly Start, DateOnly? End)
{
    public bool Includes(DateOnly day) => day >= Start && (End is null || day < End);
}
