using System.Globalization;

namespace HabitTracker.Domain.Tests;

public class MonthTests
{
    [Theory]
    [InlineData("2026-12-01", "2026-12-01")]
    [InlineData("2026-12-31", "2026-12-01")]
    [InlineData("2028-02-29", "2028-02-01")]
    public void A_month_is_identified_by_its_first_day(string day, string expected)
    {
        Assert.Equal(Parse(expected), Month.FirstDayOf(Parse(day)));
    }

    [Theory]
    [InlineData("2026-12-15", 31)]
    [InlineData("2026-11-15", 30)]
    [InlineData("2027-02-15", 28)]
    [InlineData("2028-02-15", 29)] // leap year
    [InlineData("2100-02-15", 28)] // century, not a leap year
    public void A_month_has_each_of_its_days_in_order(string anyDay, int expectedDays)
    {
        var days = Month.DaysContaining(Parse(anyDay));

        Assert.Equal(expectedDays, days.Count);
        Assert.Equal(Month.FirstDayOf(Parse(anyDay)), days[0]);
        Assert.All(days.Zip(days.Skip(1)), pair => Assert.Equal(pair.First.AddDays(1), pair.Second));
        Assert.Equal(Parse(anyDay).Month, days[^1].Month);
    }

    private static DateOnly Parse(string day) => DateOnly.Parse(day, CultureInfo.InvariantCulture);
}
