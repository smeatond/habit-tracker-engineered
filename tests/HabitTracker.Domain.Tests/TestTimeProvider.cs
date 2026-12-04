namespace HabitTracker.Tests;

/// <summary>A <see cref="TimeProvider"/> whose clock and time zone are set by the test.</summary>
public sealed class TestTimeProvider(DateTimeOffset utcNow, TimeZoneInfo localTimeZone) : TimeProvider
{
    private static readonly TimeOnly Midday = new(12, 0);

    private DateTimeOffset _utcNow = utcNow;

    public override TimeZoneInfo LocalTimeZone { get; } = localTimeZone;

    public override DateTimeOffset GetUtcNow() => _utcNow;

    public void SetUtcNow(DateTimeOffset utcNow) => _utcNow = utcNow;

    /// <summary>Midday on <paramref name="localDay"/>, far from midnight so the local date is unambiguous.</summary>
    public static TestTimeProvider AtMiddayOn(DateOnly localDay) =>
        new(MiddayUtc(localDay), TimeZoneInfo.Utc);

    public void SetMiddayOn(DateOnly localDay) => _utcNow = MiddayUtc(localDay);

    private static DateTimeOffset MiddayUtc(DateOnly day) =>
        new(day.ToDateTime(Midday), TimeSpan.Zero);
}
