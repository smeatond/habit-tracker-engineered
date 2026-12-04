using HabitTracker.Domain;
using HabitTracker.Tests;

namespace HabitTracker.Domain.Tests;

public class TimeProviderExtensionsTests
{
    private static readonly TimeZoneInfo Sydney = TimeZoneInfo.FindSystemTimeZoneById("Australia/Sydney");
    private static readonly TimeZoneInfo LosAngeles = TimeZoneInfo.FindSystemTimeZoneById("America/Los_Angeles");

    [Fact]
    public void Today_is_the_local_date_not_the_utc_date()
    {
        // 20:00 UTC on 3 Dec is 07:00 on 4 Dec in Sydney (UTC+11 in summer).
        var time = new TestTimeProvider(new DateTimeOffset(2026, 12, 3, 20, 0, 0, TimeSpan.Zero), Sydney);

        Assert.Equal(new DateOnly(2026, 12, 4), time.GetLocalToday());
    }

    [Fact]
    public void Today_can_be_behind_the_utc_date()
    {
        // 03:00 UTC on 4 Dec is 19:00 on 3 Dec in Los Angeles (UTC-8).
        var time = new TestTimeProvider(new DateTimeOffset(2026, 12, 4, 3, 0, 0, TimeSpan.Zero), LosAngeles);

        Assert.Equal(new DateOnly(2026, 12, 3), time.GetLocalToday());
    }

    [Fact]
    public void Today_rolls_over_at_local_midnight_across_a_year_boundary()
    {
        var time = new TestTimeProvider(new DateTimeOffset(2026, 12, 31, 12, 59, 59, TimeSpan.Zero), Sydney);
        Assert.Equal(new DateOnly(2026, 12, 31), time.GetLocalToday());

        time.SetUtcNow(new DateTimeOffset(2026, 12, 31, 13, 0, 0, TimeSpan.Zero));
        Assert.Equal(new DateOnly(2027, 1, 1), time.GetLocalToday());
    }

    [Fact]
    public void Today_handles_a_leap_day()
    {
        var time = new TestTimeProvider(new DateTimeOffset(2028, 2, 29, 23, 30, 0, TimeSpan.Zero), TimeZoneInfo.Utc);

        Assert.Equal(new DateOnly(2028, 2, 29), time.GetLocalToday());
    }

    [Fact]
    public void Today_is_correct_on_a_daylight_saving_change_day()
    {
        // Los Angeles clocks go back at 02:00 PDT on 1 Nov 2026 (09:00 UTC). 23:30 local that day is 07:30 UTC on 2 Nov.
        var time = new TestTimeProvider(new DateTimeOffset(2026, 11, 2, 7, 30, 0, TimeSpan.Zero), LosAngeles);

        Assert.Equal(new DateOnly(2026, 11, 1), time.GetLocalToday());
    }
}
