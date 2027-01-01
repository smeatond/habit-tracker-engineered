namespace HabitTracker.Domain.Tests;

/// <summary>US-11 (pause and resume a habit), Decision 7.</summary>
public class HabitLogPauseTests
{
    private static readonly DateOnly Monday7Dec = new(2026, 12, 7);
    private static readonly DateOnly Tuesday8Dec = new(2026, 12, 8);
    private static readonly DateOnly Wednesday9Dec = new(2026, 12, 9);
    private static readonly DateOnly Thursday10Dec = new(2026, 12, 10);
    private static readonly DateOnly Friday11Dec = new(2026, 12, 11);
    private static readonly DateOnly Sunday13Dec = new(2026, 12, 13);

    private static (HabitLog Log, Habit Habit) NewHabit(DateOnly createdOn)
    {
        var log = HabitLog.Empty.AddHabit("Read", createdOn).Log;
        return (log, log.Habits[0]);
    }

    private static HabitLog CompleteEach(HabitLog log, Habit habit, params DateOnly[] days) =>
        days.Aggregate(log, (current, day) => current.Toggle(habit.Id, day, day).Log);

    private static DateOnly[] Run(DateOnly first, int days) =>
        Enumerable.Range(0, days).Select(first.AddDays).ToArray();

    // AC1–AC3: pausing and resuming

    [Fact]
    public void A_new_habit_is_not_paused()
    {
        var (log, habit) = NewHabit(Monday7Dec);

        Assert.False(log.IsPaused(habit.Id));
        Assert.Empty(log.PausesFor(habit.Id));
    }

    [Fact]
    public void Pausing_starts_a_pause_today()
    {
        var (log, habit) = NewHabit(Monday7Dec);

        log = log.Pause(habit.Id, Wednesday9Dec);

        Assert.True(log.IsPaused(habit.Id));
        Assert.Equal([new PausePeriod(habit.Id, Wednesday9Dec, null)], log.PausesFor(habit.Id));
    }

    [Fact]
    public void Resuming_ends_the_pause_the_day_before_the_resume()
    {
        var (log, habit) = NewHabit(Monday7Dec);

        log = log.Pause(habit.Id, Monday7Dec).Resume(habit.Id, Thursday10Dec);

        Assert.False(log.IsPaused(habit.Id));
        Assert.Equal([new PausePeriod(habit.Id, Monday7Dec, Thursday10Dec)], log.PausesFor(habit.Id));
        Assert.True(log.IsPausedOn(habit.Id, Wednesday9Dec));
        Assert.False(log.IsPausedOn(habit.Id, Thursday10Dec));
    }

    [Fact]
    public void Pausing_and_resuming_on_the_same_day_leaves_no_pause()
    {
        var (log, habit) = NewHabit(Monday7Dec);

        log = log.Pause(habit.Id, Wednesday9Dec).Resume(habit.Id, Wednesday9Dec);

        Assert.False(log.IsPaused(habit.Id));
        Assert.Empty(log.PausesFor(habit.Id));
    }

    [Fact]
    public void Pausing_a_paused_habit_changes_nothing()
    {
        var (log, habit) = NewHabit(Monday7Dec);
        var paused = log.Pause(habit.Id, Tuesday8Dec);

        Assert.Same(paused, paused.Pause(habit.Id, Thursday10Dec));
    }

    [Fact]
    public void Resuming_an_active_habit_changes_nothing()
    {
        var (log, habit) = NewHabit(Monday7Dec);

        Assert.Same(log, log.Resume(habit.Id, Tuesday8Dec));
    }

    [Fact]
    public void Each_pause_is_kept_as_its_own_period()
    {
        var (log, habit) = NewHabit(Monday7Dec);

        log = log.Pause(habit.Id, Tuesday8Dec).Resume(habit.Id, Wednesday9Dec)
            .Pause(habit.Id, Friday11Dec);

        Assert.Equal(
            [new PausePeriod(habit.Id, Tuesday8Dec, Wednesday9Dec), new PausePeriod(habit.Id, Friday11Dec, null)],
            log.PausesFor(habit.Id));
    }

    [Fact]
    public void Pausing_again_on_the_day_it_was_resumed_reopens_the_earlier_pause()
    {
        var (log, habit) = NewHabit(Monday7Dec);

        log = log.Pause(habit.Id, Tuesday8Dec).Resume(habit.Id, Thursday10Dec).Pause(habit.Id, Thursday10Dec);

        Assert.Equal([new PausePeriod(habit.Id, Tuesday8Dec, null)], log.PausesFor(habit.Id));
    }

    [Fact]
    public void Pausing_and_resuming_never_change_completions()
    {
        var (log, habit) = NewHabit(Monday7Dec);
        log = CompleteEach(log, habit, Monday7Dec, Tuesday8Dec);

        var paused = log.Pause(habit.Id, Tuesday8Dec);
        var resumed = paused.Resume(habit.Id, Thursday10Dec);

        Assert.Equal(log.Completions.ToHashSet(), paused.Completions.ToHashSet());
        Assert.Equal(log.Completions.ToHashSet(), resumed.Completions.ToHashSet());
    }

    [Fact]
    public void Pausing_does_not_change_the_original_log()
    {
        var (log, habit) = NewHabit(Monday7Dec);

        _ = log.Pause(habit.Id, Tuesday8Dec);

        Assert.False(log.IsPaused(habit.Id));
    }

    [Fact]
    public void Pausing_one_habit_does_not_pause_another()
    {
        var log = HabitLog.Empty.AddHabit("Read", Monday7Dec).Log.AddHabit("Walk", Monday7Dec).Log;
        var (read, walk) = (log.Habits[0], log.Habits[1]);

        log = log.Pause(read.Id, Tuesday8Dec);

        Assert.True(log.IsPaused(read.Id));
        Assert.False(log.IsPaused(walk.Id));
        Assert.False(log.IsPausedOn(walk.Id, Tuesday8Dec));
    }

    [Fact]
    public void Pausing_or_resuming_an_unknown_habit_throws()
    {
        var unknown = HabitId.New();

        Assert.Throws<ArgumentException>(() => HabitLog.Empty.Pause(unknown, Monday7Dec));
        Assert.Throws<ArgumentException>(() => HabitLog.Empty.Resume(unknown, Monday7Dec));
    }

    // AC12: the clock went back

    [Fact]
    public void Resuming_before_the_pause_started_removes_the_pause()
    {
        var (log, habit) = NewHabit(Monday7Dec);

        log = log.Pause(habit.Id, Thursday10Dec).Resume(habit.Id, Tuesday8Dec);

        Assert.False(log.IsPaused(habit.Id));
        Assert.Empty(log.PausesFor(habit.Id));
    }

    [Fact]
    public void Pausing_before_the_last_resume_starts_on_the_resume_day_instead()
    {
        var (log, habit) = NewHabit(Monday7Dec);
        log = log.Pause(habit.Id, Tuesday8Dec).Resume(habit.Id, Wednesday9Dec)
            .Pause(habit.Id, Friday11Dec).Resume(habit.Id, Sunday13Dec);

        log = log.Pause(habit.Id, Thursday10Dec);

        Assert.Equal(
            [new PausePeriod(habit.Id, Tuesday8Dec, Wednesday9Dec), new PausePeriod(habit.Id, Friday11Dec, null)],
            log.PausesFor(habit.Id));
    }

    [Fact]
    public void Pausing_before_the_habit_was_created_starts_on_the_creation_day()
    {
        var (log, habit) = NewHabit(Thursday10Dec);

        log = log.Pause(habit.Id, Monday7Dec);

        Assert.Equal([new PausePeriod(habit.Id, Thursday10Dec, null)], log.PausesFor(habit.Id));
    }

    // AC13

    [Fact]
    public void Deleting_a_paused_habit_removes_its_pauses()
    {
        var log = HabitLog.Empty.AddHabit("Read", Monday7Dec).Log.AddHabit("Walk", Monday7Dec).Log;
        var (read, walk) = (log.Habits[0], log.Habits[1]);
        log = log.Pause(read.Id, Tuesday8Dec).Pause(walk.Id, Tuesday8Dec);

        log = log.DeleteHabit(read.Id);

        Assert.DoesNotContain(log.Pauses, p => p.HabitId == read.Id);
        Assert.True(log.IsPaused(walk.Id));
    }

    // AC5, AC7: day states and toggling

    [Fact]
    public void A_paused_day_without_a_completion_is_paused()
    {
        var (log, habit) = NewHabit(Monday7Dec);
        log = log.Pause(habit.Id, Tuesday8Dec);

        Assert.Equal(DayState.Paused, log.StateOn(habit, Wednesday9Dec, Thursday10Dec));
    }

    [Fact]
    public void A_paused_today_without_a_completion_is_paused_rather_than_not_yet_done()
    {
        var (log, habit) = NewHabit(Monday7Dec);
        log = log.Pause(habit.Id, Tuesday8Dec);

        Assert.Equal(DayState.Paused, log.StateOn(habit, Thursday10Dec, Thursday10Dec));
    }

    [Fact]
    public void A_paused_day_with_a_completion_is_completed()
    {
        var (log, habit) = NewHabit(Monday7Dec);
        log = CompleteEach(log, habit, Tuesday8Dec).Pause(habit.Id, Tuesday8Dec);

        Assert.Equal(DayState.Completed, log.StateOn(habit, Tuesday8Dec, Thursday10Dec));
    }

    [Fact]
    public void A_day_after_today_in_a_pause_is_future()
    {
        var (log, habit) = NewHabit(Monday7Dec);
        log = log.Pause(habit.Id, Tuesday8Dec);

        Assert.Equal(DayState.Future, log.StateOn(habit, Friday11Dec, Thursday10Dec));
    }

    [Fact]
    public void Days_before_a_pause_and_from_the_resume_day_keep_their_usual_states()
    {
        var (log, habit) = NewHabit(Monday7Dec);
        log = log.Pause(habit.Id, Tuesday8Dec).Resume(habit.Id, Thursday10Dec);

        Assert.Equal(DayState.Missed, log.StateOn(habit, Monday7Dec, Thursday10Dec));
        Assert.Equal(DayState.TodayNotDone, log.StateOn(habit, Thursday10Dec, Thursday10Dec));
    }

    [Fact]
    public void A_paused_day_inside_the_editable_window_cannot_be_toggled()
    {
        var (log, habit) = NewHabit(Monday7Dec);
        log = log.Pause(habit.Id, Tuesday8Dec);

        var result = log.Toggle(habit.Id, Wednesday9Dec, Thursday10Dec);

        Assert.False(log.CanToggle(habit, Wednesday9Dec, Thursday10Dec));
        Assert.Equal(ToggleOutcome.NotEditable, result.Outcome);
        Assert.False(result.Log.IsCompleted(habit.Id, Wednesday9Dec));
    }

    [Fact]
    public void A_completion_made_before_the_pause_cannot_be_unticked_while_paused()
    {
        var (log, habit) = NewHabit(Monday7Dec);
        log = CompleteEach(log, habit, Tuesday8Dec).Pause(habit.Id, Tuesday8Dec);

        var result = log.Toggle(habit.Id, Tuesday8Dec, Tuesday8Dec);

        Assert.Equal(ToggleOutcome.NotEditable, result.Outcome);
        Assert.True(result.Log.IsCompleted(habit.Id, Tuesday8Dec));
    }

    [Fact]
    public void Days_before_the_pause_in_the_editable_window_can_still_be_backfilled()
    {
        var (log, habit) = NewHabit(Monday7Dec);
        log = log.Pause(habit.Id, Wednesday9Dec);

        var result = log.Toggle(habit.Id, Tuesday8Dec, Thursday10Dec);

        Assert.Equal(ToggleOutcome.Toggled, result.Outcome);
        Assert.True(result.Log.IsCompleted(habit.Id, Tuesday8Dec));
    }

    [Fact]
    public void The_resume_day_can_be_toggled()
    {
        var (log, habit) = NewHabit(Monday7Dec);
        log = log.Pause(habit.Id, Tuesday8Dec).Resume(habit.Id, Thursday10Dec);

        Assert.True(log.CanToggle(habit, Thursday10Dec, Thursday10Dec));
    }

    // AC8: counts and completion rate

    [Fact]
    public void Todays_progress_leaves_out_a_habit_paused_today()
    {
        var log = HabitLog.Empty.AddHabit("Read", Monday7Dec).Log.AddHabit("Walk", Monday7Dec).Log;
        var (read, walk) = (log.Habits[0], log.Habits[1]);
        log = CompleteEach(log, walk, Tuesday8Dec).Pause(read.Id, Tuesday8Dec);

        Assert.Equal(new DailyProgress(1, 1), log.ProgressOn(Tuesday8Dec));
    }

    [Fact]
    public void Todays_progress_counts_a_habit_paused_today_once_today_is_completed()
    {
        var (log, habit) = NewHabit(Monday7Dec);
        log = CompleteEach(log, habit, Tuesday8Dec).Pause(habit.Id, Tuesday8Dec);

        Assert.Equal(new DailyProgress(1, 1), log.ProgressOn(Tuesday8Dec));
    }

    [Fact]
    public void Week_progress_leaves_out_paused_days_without_a_completion()
    {
        var (log, habit) = NewHabit(Monday7Dec);
        log = CompleteEach(log, habit, Monday7Dec, Tuesday8Dec)
            .Pause(habit.Id, Tuesday8Dec)
            .Resume(habit.Id, Thursday10Dec);

        // Mon done, Tue paused but done, Wed paused, Thu today not done.
        Assert.Equal(new WeekProgress(2, 3), log.WeekProgressFor(habit, Thursday10Dec));
    }

    [Fact]
    public void A_habit_paused_all_week_shows_zero_of_zero_and_adds_nothing_to_the_overall_percentage()
    {
        var log = HabitLog.Empty.AddHabit("Read", Monday7Dec.AddDays(-14)).Log
            .AddHabit("Walk", Monday7Dec.AddDays(-14)).Log;
        var (read, walk) = (log.Habits[0], log.Habits[1]);
        log = CompleteEach(log, walk, Monday7Dec, Tuesday8Dec).Pause(read.Id, Monday7Dec.AddDays(-3));

        Assert.Equal(new WeekProgress(0, 0), log.WeekProgressFor(read, Wednesday9Dec));
        Assert.Equal(new WeekProgress(2, 3), log.WeekProgress(Wednesday9Dec));
    }

    [Fact]
    public void Month_progress_leaves_out_paused_days_without_a_completion()
    {
        var firstOfMonth = new DateOnly(2026, 12, 1);
        var (log, habit) = NewHabit(firstOfMonth);
        log = CompleteEach(log, habit, firstOfMonth).Pause(habit.Id, new DateOnly(2026, 12, 3));

        // 1–2 Dec active (one done), 3–10 Dec paused.
        Assert.Equal(new MonthProgress(1, 2), log.MonthProgressFor(habit, firstOfMonth, Thursday10Dec));
    }

    [Fact]
    public void The_completion_rate_leaves_out_paused_days_as_in_the_spec_example()
    {
        // Created 14 days ago, paused for 5 of the previous 14 days, 6 of the other 9 completed, today not done.
        var today = Monday7Dec.AddDays(14);
        var (log, habit) = NewHabit(Monday7Dec);
        log = CompleteEach(log, habit, Run(Monday7Dec, 4))
            .Pause(habit.Id, Monday7Dec.AddDays(4))
            .Resume(habit.Id, Monday7Dec.AddDays(9));
        log = CompleteEach(log, habit, Monday7Dec.AddDays(9), Monday7Dec.AddDays(11));

        var stats = log.StatsFor(habit, today);

        Assert.Equal(9, stats.DaysCounted);
        Assert.Equal(6, stats.TotalCompletions);
        Assert.Equal(67, stats.CompletionRatePercent);
    }

    [Fact]
    public void A_completion_on_a_paused_day_counts_toward_the_completion_rate()
    {
        var (log, habit) = NewHabit(Monday7Dec);
        log = CompleteEach(log, habit, Tuesday8Dec).Pause(habit.Id, Tuesday8Dec);

        var stats = log.StatsFor(habit, Thursday10Dec);

        // Mon missed, Tue paused but done, Wed paused, today paused.
        Assert.Equal(2, stats.DaysCounted);
        Assert.Equal(1, stats.TotalCompletions);
        Assert.Equal(50, stats.CompletionRatePercent);
    }

    [Fact]
    public void A_habit_paused_since_its_creation_has_no_completion_rate_and_no_streak()
    {
        var (log, habit) = NewHabit(Monday7Dec);
        log = log.Pause(habit.Id, Monday7Dec);

        var stats = log.StatsFor(habit, Thursday10Dec);

        Assert.Null(stats.CompletionRatePercent);
        Assert.Equal(0, stats.CurrentStreak);
        Assert.Equal(0, stats.LongestStreak);
    }

    // AC9: streaks

    [Fact]
    public void A_pause_neither_breaks_nor_extends_the_current_streak()
    {
        // Completed Mon–Fri, paused Sat–Tue, resumed Wed, completed Wed and Thu, today Fri (not done).
        var (log, habit) = NewHabit(Monday7Dec);
        log = CompleteEach(log, habit, Run(Monday7Dec, 5))
            .Pause(habit.Id, new DateOnly(2026, 12, 12))
            .Resume(habit.Id, new DateOnly(2026, 12, 16));
        log = CompleteEach(log, habit, new DateOnly(2026, 12, 16), new DateOnly(2026, 12, 17));

        var stats = log.StatsFor(habit, new DateOnly(2026, 12, 18));

        Assert.Equal(7, stats.CurrentStreak);
        Assert.Equal(7, stats.LongestStreak);
    }

    [Fact]
    public void A_habit_still_paused_keeps_the_streak_it_had_when_paused()
    {
        // Completed Mon–Thu, paused since Fri, today Sun.
        var (log, habit) = NewHabit(Monday7Dec);
        log = CompleteEach(log, habit, Run(Monday7Dec, 4)).Pause(habit.Id, Friday11Dec);

        Assert.Equal(4, log.StatsFor(habit, Sunday13Dec).CurrentStreak);
    }

    [Fact]
    public void A_missed_day_before_a_pause_still_ends_the_streak()
    {
        // Completed Mon–Wed, missed Thu, paused Fri–Sun, resumed Mon, completed Mon, today Tue (not done).
        var (log, habit) = NewHabit(Monday7Dec);
        log = CompleteEach(log, habit, Monday7Dec, Tuesday8Dec, Wednesday9Dec)
            .Pause(habit.Id, Friday11Dec)
            .Resume(habit.Id, new DateOnly(2026, 12, 14));
        log = CompleteEach(log, habit, new DateOnly(2026, 12, 14));

        var stats = log.StatsFor(habit, new DateOnly(2026, 12, 15));

        Assert.Equal(1, stats.CurrentStreak);
        Assert.Equal(3, stats.LongestStreak);
    }

    [Fact]
    public void A_completion_on_a_paused_day_extends_the_streak()
    {
        var (log, habit) = NewHabit(Monday7Dec);
        log = CompleteEach(log, habit, Monday7Dec, Tuesday8Dec).Pause(habit.Id, Tuesday8Dec);

        Assert.Equal(2, log.StatsFor(habit, Thursday10Dec).CurrentStreak);
    }

    [Theory]
    [InlineData("2026-11-28", "2026-11-30", "2026-12-02", "2026-12-03")]
    [InlineData("2026-12-29", "2026-12-31", "2027-01-02", "2027-01-03")]
    [InlineData("2028-02-26", "2028-02-28", "2028-03-01", "2028-03-02")]
    public void A_streak_continues_across_a_pause_over_month_year_and_leap_day_boundaries(
        string created, string pausedOn, string resumedOn, string today)
    {
        var (log, habit) = NewHabit(DateOnly.Parse(created));
        log = CompleteEach(log, habit, DateOnly.Parse(created), DateOnly.Parse(created).AddDays(1))
            .Pause(habit.Id, DateOnly.Parse(pausedOn))
            .Resume(habit.Id, DateOnly.Parse(resumedOn));
        log = CompleteEach(log, habit, DateOnly.Parse(resumedOn));

        Assert.Equal(3, log.StatsFor(habit, DateOnly.Parse(today)).CurrentStreak);
    }
}
