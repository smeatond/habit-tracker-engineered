namespace HabitTracker.Domain;

/// <summary>Completed days out of a month's active days so far, today included (US-08 AC3, ADR-0010).</summary>
public sealed record MonthProgress(int Done, int ActiveDays);
