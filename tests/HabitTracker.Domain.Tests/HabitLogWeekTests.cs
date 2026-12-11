namespace HabitTracker.Domain.Tests;

/// <summary>US-06 (weekly progress) and US-07 (backfill).</summary>
public class HabitLogWeekTests
{
    private static readonly DateOnly Monday = new(2026, 11, 30);
    private static readonly DateOnly Wednesday = new(2026, 12, 2);
    private static readonly DateOnly Thursday = new(2026, 12, 3);
    private static readonly DateOnly Friday = new(2026, 12, 4);
    private static readonly DateOnly Sunday = new(2026, 12, 6);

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

    [Fact]
    public void A_completed_day_is_completed()
    {
        var (log, habit) = LogWithHabitCreatedOn(Monday, Wednesday);

        Assert.Equal(DayState.Completed, log.StateOn(habit, Wednesday, Friday));
    }

    [Fact]
    public void An_active_day_before_today_without_a_completion_is_missed()
    {
        var (log, habit) = LogWithHabitCreatedOn(Monday);

        Assert.Equal(DayState.Missed, log.StateOn(habit, Wednesday, Friday));
    }

    [Fact]
    public void Today_without_a_completion_is_not_yet_done_rather_than_missed()
    {
        var (log, habit) = LogWithHabitCreatedOn(Monday);

        Assert.Equal(DayState.TodayNotDone, log.StateOn(habit, Friday, Friday));
    }

    [Fact]
    public void Today_with_a_completion_is_completed()
    {
        var (log, habit) = LogWithHabitCreatedOn(Monday, Friday);

        Assert.Equal(DayState.Completed, log.StateOn(habit, Friday, Friday));
    }

    [Fact]
    public void A_day_after_today_is_future()
    {
        var (log, habit) = LogWithHabitCreatedOn(Monday);

        Assert.Equal(DayState.Future, log.StateOn(habit, Sunday, Friday));
    }

    [Fact]
    public void A_completion_stored_for_a_day_after_today_shows_as_future()
    {
        // The device clock went back after Sunday was completed (ADR-0002).
        var (log, habit) = LogWithHabitCreatedOn(Monday, Sunday);

        Assert.Equal(DayState.Future, log.StateOn(habit, Sunday, Friday));
    }

    [Fact]
    public void A_day_before_the_habit_was_created_is_before_creation()
    {
        var (log, habit) = LogWithHabitCreatedOn(Wednesday);

        Assert.Equal(DayState.BeforeCreation, log.StateOn(habit, Monday, Friday));
    }

    [Fact]
    public void The_creation_day_is_active()
    {
        var (log, habit) = LogWithHabitCreatedOn(Wednesday);

        Assert.Equal(DayState.Missed, log.StateOn(habit, Wednesday, Friday));
    }

    [Fact]
    public void Before_creation_wins_over_future_when_the_clock_went_back()
    {
        var (log, habit) = LogWithHabitCreatedOn(Sunday);

        Assert.Equal(DayState.BeforeCreation, log.StateOn(habit, Sunday.AddDays(-1), Friday));
    }

    [Theory]
    [InlineData(0, true)]   // today
    [InlineData(-4, true)]  // Monday of this week
    [InlineData(-7, true)]  // oldest day in the editable window
    [InlineData(-8, false)] // just outside it
    [InlineData(1, false)]  // future
    public void Days_can_be_toggled_only_inside_the_editable_window(int offsetFromToday, bool expected)
    {
        var (log, habit) = LogWithHabitCreatedOn(Friday.AddDays(-30));

        Assert.Equal(expected, log.CanToggle(habit, Friday.AddDays(offsetFromToday), Friday));
    }

    [Fact]
    public void Days_before_the_habit_was_created_cannot_be_toggled()
    {
        var (log, habit) = LogWithHabitCreatedOn(Wednesday);

        Assert.False(log.CanToggle(habit, Wednesday.AddDays(-1), Friday));
        Assert.True(log.CanToggle(habit, Wednesday, Friday));
    }

    [Fact]
    public void Every_day_of_the_current_week_up_to_today_is_in_the_editable_window()
    {
        var (log, habit) = LogWithHabitCreatedOn(Sunday.AddDays(-30));

        Assert.All(Week.DaysContaining(Sunday), day => Assert.True(log.CanToggle(habit, day, Sunday)));
    }

    [Fact]
    public void Backfilling_a_missed_day_makes_it_completed()
    {
        var (log, habit) = LogWithHabitCreatedOn(Monday);

        var result = log.Toggle(habit.Id, Wednesday, Friday);

        Assert.Equal(ToggleOutcome.Toggled, result.Outcome);
        Assert.Equal(DayState.Completed, result.Log.StateOn(habit, Wednesday, Friday));
    }

    [Fact]
    public void Week_progress_counts_active_days_up_to_and_including_today()
    {
        var (log, habit) = LogWithHabitCreatedOn(Monday.AddDays(-10), Monday, Wednesday);

        // Monday to Friday are active so far; Friday (today) counts even though it isn't done.
        Assert.Equal(new WeekProgress(2, 5), log.WeekProgressFor(habit, Friday));
    }

    [Fact]
    public void Week_progress_on_monday_morning_includes_today()
    {
        var (log, habit) = LogWithHabitCreatedOn(Monday.AddDays(-10));

        Assert.Equal(new WeekProgress(0, 1), log.WeekProgressFor(habit, Monday));
    }

    [Fact]
    public void Week_progress_only_counts_days_since_the_habit_was_created()
    {
        var (log, habit) = LogWithHabitCreatedOn(Wednesday, Wednesday, Thursday);

        Assert.Equal(new WeekProgress(2, 3), log.WeekProgressFor(habit, Friday));
    }

    [Fact]
    public void Week_progress_ignores_completions_from_last_week()
    {
        var (log, habit) = LogWithHabitCreatedOn(Monday.AddDays(-10), Monday.AddDays(-1), Monday);

        Assert.Equal(new WeekProgress(1, 3), log.WeekProgressFor(habit, Wednesday));
    }

    [Fact]
    public void Week_progress_ignores_completions_after_today()
    {
        var (log, habit) = LogWithHabitCreatedOn(Monday, Monday, Sunday);

        Assert.Equal(new WeekProgress(1, 5), log.WeekProgressFor(habit, Friday));
    }

    [Fact]
    public void Week_progress_on_sunday_covers_the_whole_week()
    {
        var (log, habit) = LogWithHabitCreatedOn(Monday.AddDays(-10), Monday, Friday, Sunday);

        Assert.Equal(new WeekProgress(3, 7), log.WeekProgressFor(habit, Sunday));
    }

    [Fact]
    public void Week_progress_works_across_a_year_boundary()
    {
        var newYearsDay = new DateOnly(2027, 1, 1);
        var (log, habit) = LogWithHabitCreatedOn(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 28), new DateOnly(2026, 12, 31));

        Assert.Equal(new WeekProgress(2, 5), log.WeekProgressFor(habit, newYearsDay));
    }

    [Fact]
    public void Week_progress_for_a_habit_created_after_today_has_no_active_days()
    {
        var (log, habit) = LogWithHabitCreatedOn(Sunday);

        Assert.Equal(new WeekProgress(0, 0), log.WeekProgressFor(habit, Friday));
    }

    [Fact]
    public void Overall_week_progress_adds_up_every_habit()
    {
        var log = HabitLog.Empty.AddHabit("Read", Monday).Log.AddHabit("Run", Wednesday).Log;
        var read = log.Habits[0];
        var run = log.Habits[1];
        log = log.Toggle(read.Id, Monday, Friday).Log
            .Toggle(read.Id, Friday, Friday).Log
            .Toggle(run.Id, Wednesday, Friday).Log;

        // Read: 2 of 5 (Mon–Fri). Run: 1 of 3 (Wed–Fri).
        Assert.Equal(new WeekProgress(3, 8), log.WeekProgress(Friday));
    }

    [Fact]
    public void Overall_week_progress_with_no_habits_has_no_active_days()
    {
        Assert.Equal(new WeekProgress(0, 0), HabitLog.Empty.WeekProgress(Friday));
    }

    [Theory]
    [InlineData(3, 8, 38)]  // 37.5 rounds away from zero
    [InlineData(2, 3, 67)]
    [InlineData(1, 3, 33)]
    [InlineData(0, 1, 0)]
    [InlineData(7, 7, 100)]
    public void The_percent_is_rounded_to_the_nearest_whole_number(int done, int activeDays, int expected)
    {
        Assert.Equal(expected, new WeekProgress(done, activeDays).Percent);
    }

    [Fact]
    public void The_percent_is_null_when_there_are_no_active_days()
    {
        Assert.Null(new WeekProgress(0, 0).Percent);
    }
}
