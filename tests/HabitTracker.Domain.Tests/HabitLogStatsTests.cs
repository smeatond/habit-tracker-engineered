namespace HabitTracker.Domain.Tests;

/// <summary>US-09 (statistics).</summary>
public class HabitLogStatsTests
{
    private static readonly DateOnly Monday7Dec = new(2026, 12, 7);
    private static readonly DateOnly Tuesday8Dec = new(2026, 12, 8);
    private static readonly DateOnly Wednesday9Dec = new(2026, 12, 9);
    private static readonly DateOnly Thursday10Dec = new(2026, 12, 10);
    private static readonly DateOnly Friday11Dec = new(2026, 12, 11);

    private static (HabitLog Log, Habit Habit) LogWithHabitCreatedOn(DateOnly createdOn, params DateOnly[] completedDays)
    {
        var log = HabitLog.Empty.AddHabit("Read", createdOn).Log;
        var habit = log.Habits[0];
        foreach (var day in completedDays)
        {
            log = log.Toggle(habit.Id, day, day).Log;
        }
        return (log, habit);
    }

    private static DateOnly[] Run(DateOnly first, int days) =>
        Enumerable.Range(0, days).Select(first.AddDays).ToArray();

    [Fact]
    public void An_incomplete_today_does_not_break_the_current_streak()
    {
        var (log, habit) = LogWithHabitCreatedOn(Monday7Dec, Monday7Dec, Tuesday8Dec, Wednesday9Dec, Thursday10Dec);

        Assert.Equal(4, log.StatsFor(habit, Friday11Dec).CurrentStreak);
    }

    [Fact]
    public void A_completed_today_extends_the_current_streak()
    {
        var (log, habit) = LogWithHabitCreatedOn(Monday7Dec, Run(Monday7Dec, 5));

        Assert.Equal(5, log.StatsFor(habit, Friday11Dec).CurrentStreak);
    }

    [Fact]
    public void A_missed_yesterday_ends_the_current_streak()
    {
        var (log, habit) = LogWithHabitCreatedOn(Monday7Dec, Monday7Dec, Tuesday8Dec, Wednesday9Dec);

        Assert.Equal(0, log.StatsFor(habit, Friday11Dec).CurrentStreak);
    }

    [Fact]
    public void Completing_today_after_a_missed_yesterday_starts_a_streak_of_one()
    {
        var (log, habit) = LogWithHabitCreatedOn(Monday7Dec, Monday7Dec, Tuesday8Dec, Wednesday9Dec, Friday11Dec);

        Assert.Equal(1, log.StatsFor(habit, Friday11Dec).CurrentStreak);
    }

    [Theory]
    [InlineData("2026-11-29", "2026-12-02")]
    [InlineData("2026-12-30", "2027-01-02")]
    [InlineData("2028-02-27", "2028-03-01")]
    public void The_current_streak_continues_across_month_year_and_leap_day_boundaries(string first, string today)
    {
        var start = DateOnly.Parse(first);
        var (log, habit) = LogWithHabitCreatedOn(start, Run(start, 3));

        Assert.Equal(3, log.StatsFor(habit, DateOnly.Parse(today)).CurrentStreak);
    }

    [Fact]
    public void A_non_leap_february_goes_straight_from_the_28th_to_1_march()
    {
        var (log, habit) = LogWithHabitCreatedOn(new DateOnly(2027, 2, 27), new DateOnly(2027, 2, 27), new DateOnly(2027, 2, 28), new DateOnly(2027, 3, 1));

        Assert.Equal(3, log.StatsFor(habit, new DateOnly(2027, 3, 1)).CurrentStreak);
    }

    [Fact]
    public void The_longest_streak_is_the_longest_run_ever()
    {
        var runOfFive = Run(new DateOnly(2026, 11, 2), 5);
        var runOfThree = Run(Monday7Dec, 3);
        var (log, habit) = LogWithHabitCreatedOn(new DateOnly(2026, 11, 1), [.. runOfFive, .. runOfThree]);

        var stats = log.StatsFor(habit, Friday11Dec);

        Assert.Equal(5, stats.LongestStreak);
        Assert.Equal(0, stats.CurrentStreak);
    }

    [Fact]
    public void The_longest_streak_includes_a_run_that_ends_today()
    {
        var (log, habit) = LogWithHabitCreatedOn(new DateOnly(2026, 11, 1), [new DateOnly(2026, 11, 2), .. Run(Tuesday8Dec, 4)]);

        Assert.Equal(4, log.StatsFor(habit, Friday11Dec).LongestStreak);
    }

    [Theory]
    [InlineData("2026-12-30", 4)]
    [InlineData("2028-02-27", 4)]
    [InlineData("2027-02-27", 4)]
    public void The_longest_streak_continues_across_year_and_leap_day_boundaries(string first, int days)
    {
        var start = DateOnly.Parse(first);
        var (log, habit) = LogWithHabitCreatedOn(start, Run(start, days));

        Assert.Equal(days, log.StatsFor(habit, start.AddDays(30)).LongestStreak);
    }

    [Fact]
    public void A_habit_with_no_completions_has_no_streaks_or_completions()
    {
        var (log, habit) = LogWithHabitCreatedOn(Monday7Dec);

        Assert.Equal(new HabitStats(0, 0, 0, 4), log.StatsFor(habit, Friday11Dec));
    }

    [Fact]
    public void The_rate_counts_active_days_before_today_when_today_is_not_done()
    {
        // Created 9 days ago, so today is day 10; 6 of the previous 9 days were done (US-09 AC3).
        var createdOn = Friday11Dec.AddDays(-9);
        var (log, habit) = LogWithHabitCreatedOn(createdOn, Run(createdOn, 6));

        var stats = log.StatsFor(habit, Friday11Dec);

        Assert.Equal(6, stats.TotalCompletions);
        Assert.Equal(9, stats.DaysCounted);
        Assert.Equal(67, stats.CompletionRatePercent);
    }

    [Fact]
    public void The_rate_counts_today_once_it_is_done()
    {
        var createdOn = Friday11Dec.AddDays(-9);
        var (log, habit) = LogWithHabitCreatedOn(createdOn, [.. Run(createdOn, 6), Friday11Dec]);

        var stats = log.StatsFor(habit, Friday11Dec);

        Assert.Equal(10, stats.DaysCounted);
        Assert.Equal(70, stats.CompletionRatePercent);
    }

    [Fact]
    public void A_habit_created_today_and_not_done_has_no_rate()
    {
        var (log, habit) = LogWithHabitCreatedOn(Friday11Dec);

        Assert.Null(log.StatsFor(habit, Friday11Dec).CompletionRatePercent);
    }

    [Fact]
    public void A_habit_created_today_and_done_has_a_full_rate_and_a_streak_of_one()
    {
        var (log, habit) = LogWithHabitCreatedOn(Friday11Dec, Friday11Dec);

        var stats = log.StatsFor(habit, Friday11Dec);

        Assert.Equal(new HabitStats(1, 1, 1, 1), stats);
        Assert.Equal(100, stats.CompletionRatePercent);
    }

    [Fact]
    public void The_rate_rounds_halves_up()
    {
        // 1 of 8 days is 12.5%.
        var createdOn = Friday11Dec.AddDays(-8);
        var (log, habit) = LogWithHabitCreatedOn(createdOn, createdOn);

        Assert.Equal(13, log.StatsFor(habit, Friday11Dec).CompletionRatePercent);
    }

    [Fact]
    public void Completions_after_today_are_ignored()
    {
        // The device clock went back after Thursday and Friday were completed (ADR-0002).
        var (log, habit) = LogWithHabitCreatedOn(Monday7Dec, Monday7Dec, Tuesday8Dec, Thursday10Dec, Friday11Dec);

        Assert.Equal(new HabitStats(2, 2, 2, 2), log.StatsFor(habit, Wednesday9Dec));
    }

    [Fact]
    public void A_habit_created_after_today_has_no_stats()
    {
        // The device clock went back to before the habit was created.
        var (log, habit) = LogWithHabitCreatedOn(Friday11Dec, Friday11Dec);

        var stats = log.StatsFor(habit, Wednesday9Dec);

        Assert.Equal(new HabitStats(0, 0, 0, 0), stats);
        Assert.Null(stats.CompletionRatePercent);
    }

    [Fact]
    public void Other_habits_completions_are_not_counted()
    {
        var (log, read) = LogWithHabitCreatedOn(Monday7Dec, Thursday10Dec);
        log = log.AddHabit("Walk", Monday7Dec).Log;
        var walk = log.Habits[1];
        log = log.Toggle(walk.Id, Wednesday9Dec, Friday11Dec).Log.Toggle(walk.Id, Friday11Dec, Friday11Dec).Log;

        Assert.Equal(new HabitStats(1, 1, 1, 4), log.StatsFor(read, Friday11Dec));
    }
}
