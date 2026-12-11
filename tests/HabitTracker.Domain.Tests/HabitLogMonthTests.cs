namespace HabitTracker.Domain.Tests;

/// <summary>US-08 (history).</summary>
public class HabitLogMonthTests
{
    private static readonly DateOnly Thursday3Dec = new(2026, 12, 3);
    private static readonly DateOnly December = new(2026, 12, 1);
    private static readonly DateOnly November = new(2026, 11, 1);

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
    public void A_past_month_counts_every_active_day()
    {
        var (log, habit) = LogWithHabitCreatedOn(new DateOnly(2026, 10, 1), new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30));

        Assert.Equal(new MonthProgress(2, 30), log.MonthProgressFor(habit, November, Thursday3Dec));
    }

    [Fact]
    public void The_current_month_counts_days_up_to_and_including_today()
    {
        var (log, habit) = LogWithHabitCreatedOn(November, new DateOnly(2026, 12, 2));

        // 1–3 Dec are active so far; today counts even though it isn't done (ADR-0010).
        Assert.Equal(new MonthProgress(1, 3), log.MonthProgressFor(habit, December, Thursday3Dec));
    }

    [Fact]
    public void The_creation_month_counts_only_days_from_creation()
    {
        var (log, habit) = LogWithHabitCreatedOn(new DateOnly(2026, 11, 20), new DateOnly(2026, 11, 20));

        Assert.Equal(new MonthProgress(1, 11), log.MonthProgressFor(habit, November, Thursday3Dec));
    }

    [Fact]
    public void Completions_from_other_months_are_not_counted()
    {
        var (log, habit) = LogWithHabitCreatedOn(new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31), new DateOnly(2026, 12, 1));

        Assert.Equal(0, log.MonthProgressFor(habit, November, Thursday3Dec).Done);
    }

    [Fact]
    public void Completions_after_today_are_not_counted()
    {
        // The device clock went back after 10 Dec was completed (ADR-0002).
        var (log, habit) = LogWithHabitCreatedOn(November, new DateOnly(2026, 12, 10));

        Assert.Equal(new MonthProgress(0, 3), log.MonthProgressFor(habit, December, Thursday3Dec));
    }

    [Fact]
    public void Any_day_of_the_month_identifies_it()
    {
        var (log, habit) = LogWithHabitCreatedOn(November, new DateOnly(2026, 11, 5));

        Assert.Equal(log.MonthProgressFor(habit, November, Thursday3Dec), log.MonthProgressFor(habit, new DateOnly(2026, 11, 17), Thursday3Dec));
    }

    [Fact]
    public void A_leap_february_has_29_active_days()
    {
        var (log, habit) = LogWithHabitCreatedOn(new DateOnly(2028, 1, 1), new DateOnly(2028, 2, 29));

        Assert.Equal(new MonthProgress(1, 29), log.MonthProgressFor(habit, new DateOnly(2028, 2, 1), new DateOnly(2028, 3, 1)));
    }

    [Fact]
    public void A_habit_created_today_has_one_active_day_this_month()
    {
        var (log, habit) = LogWithHabitCreatedOn(Thursday3Dec);

        Assert.Equal(new MonthProgress(0, 1), log.MonthProgressFor(habit, December, Thursday3Dec));
    }

    [Fact]
    public void A_habit_created_after_today_has_no_active_days()
    {
        var (log, habit) = LogWithHabitCreatedOn(new DateOnly(2026, 12, 10));

        Assert.Equal(new MonthProgress(0, 0), log.MonthProgressFor(habit, December, Thursday3Dec));
    }

    [Fact]
    public void Missed_and_completed_days_outside_the_editable_window_cannot_be_toggled()
    {
        var (log, habit) = LogWithHabitCreatedOn(November, new DateOnly(2026, 11, 2));

        Assert.False(log.CanToggle(habit, new DateOnly(2026, 11, 2), Thursday3Dec));
        Assert.False(log.CanToggle(habit, new DateOnly(2026, 11, 3), Thursday3Dec));
        Assert.True(log.CanToggle(habit, new DateOnly(2026, 11, 26), Thursday3Dec));
    }

    [Fact]
    public void Finds_a_habit_by_id()
    {
        var (log, habit) = LogWithHabitCreatedOn(November);

        Assert.Equal(habit, log.FindHabit(habit.Id));
        Assert.Null(log.FindHabit(HabitId.New()));
    }
}
