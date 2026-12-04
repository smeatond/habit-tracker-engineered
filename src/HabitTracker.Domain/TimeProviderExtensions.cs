namespace HabitTracker.Domain;

public static class TimeProviderExtensions
{
    /// <summary>The device's local calendar date (ADR-0002).</summary>
    public static DateOnly GetLocalToday(this TimeProvider timeProvider) =>
        DateOnly.FromDateTime(timeProvider.GetLocalNow().DateTime);
}
