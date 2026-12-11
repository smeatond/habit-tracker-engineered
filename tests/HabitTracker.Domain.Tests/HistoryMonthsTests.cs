using System.Globalization;

namespace HabitTracker.Domain.Tests;

/// <summary>US-08 AC2: from the habit's creation month up to the current month.</summary>
public class HistoryMonthsTests
{
    private static readonly DateOnly Today = new(2026, 12, 3);

    private static Habit HabitCreatedOn(DateOnly day) => new(HabitId.New(), "Read", day);

    [Fact]
    public void Runs_from_the_creation_month_to_the_current_month()
    {
        var months = HistoryMonths.For(HabitCreatedOn(new DateOnly(2026, 9, 17)), Today);

        Assert.Equal(new DateOnly(2026, 9, 1), months.Earliest);
        Assert.Equal(new DateOnly(2026, 12, 1), months.Latest);
    }

    [Fact]
    public void A_habit_created_this_month_has_only_the_current_month()
    {
        var months = HistoryMonths.For(HabitCreatedOn(Today), Today);

        Assert.Equal(months.Earliest, months.Latest);
        Assert.False(months.HasBefore(Today));
        Assert.False(months.HasAfter(Today));
    }

    [Fact]
    public void A_habit_created_after_today_has_only_the_current_month()
    {
        // The device clock went back to before the habit was created (US-03 AC7).
        var months = HistoryMonths.For(HabitCreatedOn(new DateOnly(2027, 2, 1)), Today);

        Assert.Equal(new DateOnly(2026, 12, 1), months.Earliest);
        Assert.Equal(new DateOnly(2026, 12, 1), months.Latest);
    }

    [Fact]
    public void Can_step_back_until_the_creation_month_and_forward_until_the_current_month()
    {
        var months = HistoryMonths.For(HabitCreatedOn(new DateOnly(2026, 11, 20)), Today);

        Assert.True(months.HasBefore(new DateOnly(2026, 12, 3)));
        Assert.False(months.HasAfter(new DateOnly(2026, 12, 3)));
        Assert.False(months.HasBefore(new DateOnly(2026, 11, 25)));
        Assert.True(months.HasAfter(new DateOnly(2026, 11, 25)));
    }

    [Fact]
    public void Works_across_a_year_boundary()
    {
        var months = HistoryMonths.For(HabitCreatedOn(new DateOnly(2026, 12, 31)), new DateOnly(2027, 1, 1));

        Assert.Equal(new DateOnly(2026, 12, 1), months.Earliest);
        Assert.True(months.HasBefore(new DateOnly(2027, 1, 1)));
    }

    [Theory]
    [InlineData("2026-08-15", "2026-09-01")] // before the creation month
    [InlineData("2026-10-15", "2026-10-01")] // inside the range
    [InlineData("2027-01-15", "2026-12-01")] // after the current month, e.g. the clock went back
    public void Clamp_keeps_a_month_inside_the_range(string month, string expected)
    {
        var months = HistoryMonths.For(HabitCreatedOn(new DateOnly(2026, 9, 17)), Today);

        Assert.Equal(DateOnly.Parse(expected, CultureInfo.InvariantCulture), months.Clamp(DateOnly.Parse(month, CultureInfo.InvariantCulture)));
    }
}
