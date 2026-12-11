using System.Globalization;

namespace HabitTracker.Domain.Tests;

public class WeekTests
{
    [Theory]
    [InlineData("2026-11-30", "2026-11-30")] // Monday is its own week start
    [InlineData("2026-12-04", "2026-11-30")] // Friday
    [InlineData("2026-12-06", "2026-11-30")] // Sunday ends the week, it doesn't start one
    [InlineData("2026-12-07", "2026-12-07")]
    [InlineData("2027-01-01", "2026-12-28")] // across a year boundary
    [InlineData("2028-03-01", "2028-02-28")] // across a leap day
    public void A_week_starts_on_the_monday_on_or_before_the_day(string day, string expectedMonday)
    {
        var days = Week.DaysContaining(DateOnly.Parse(day, CultureInfo.InvariantCulture));

        Assert.Equal(DateOnly.Parse(expectedMonday, CultureInfo.InvariantCulture), days[0]);
    }

    [Theory]
    [InlineData("2026-11-30", 0)] // Monday
    [InlineData("2026-12-01", 1)] // Tuesday
    [InlineData("2026-12-06", 6)] // Sunday
    public void Days_since_monday_counts_from_the_start_of_the_week(string day, int expected)
    {
        Assert.Equal(expected, Week.DaysSinceMonday(DateOnly.Parse(day, CultureInfo.InvariantCulture)));
    }

    [Fact]
    public void A_week_is_seven_consecutive_days_from_monday_to_sunday()
    {
        var days = Week.DaysContaining(new DateOnly(2028, 2, 29));

        Assert.Equal(7, days.Count);
        Assert.Equal(
            [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday,
             DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday],
            days.Select(d => d.DayOfWeek));
        Assert.Equal(new DateOnly(2028, 2, 28), days[0]);
        Assert.Equal(new DateOnly(2028, 3, 5), days[6]);
    }

    [Fact]
    public void The_week_starts_on_monday_even_when_the_culture_starts_on_sunday()
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");

            var days = Week.DaysContaining(new DateOnly(2026, 12, 6));

            Assert.Equal(DayOfWeek.Monday, days[0].DayOfWeek);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }
}
