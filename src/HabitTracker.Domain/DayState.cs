namespace HabitTracker.Domain;

/// <summary>How one habit stands on one day (US-06 AC2).</summary>
public enum DayState
{
    Completed,
    Missed,
    TodayNotDone,
    Future,
    BeforeCreation,
    Paused,
}
