namespace HabitTracker.Domain.Tests;

public class HabitLogTests
{
    private static readonly DateOnly Today = new(2026, 12, 4);

    private static HabitLog LogWith(params string[] names)
    {
        var log = HabitLog.Empty;
        foreach (var name in names)
        {
            log = log.AddHabit(name, Today).Log;
        }
        return log;
    }

    [Fact]
    public void An_empty_log_has_no_habits()
    {
        Assert.Empty(HabitLog.Empty.Habits);
    }

    [Fact]
    public void Adding_a_habit_stores_it_trimmed_with_todays_creation_date()
    {
        var result = HabitLog.Empty.AddHabit("  Read 10 pages ", Today);

        Assert.Equal(AddHabitOutcome.Added, result.Outcome);
        var habit = Assert.Single(result.Log.Habits);
        Assert.Equal("Read 10 pages", habit.Name);
        Assert.Equal(Today, habit.CreatedOn);
    }

    [Fact]
    public void Adding_does_not_change_the_original_log()
    {
        var original = HabitLog.Empty;

        original.AddHabit("Read", Today);

        Assert.Empty(original.Habits);
    }

    [Fact]
    public void Each_habit_gets_a_distinct_id()
    {
        var log = LogWith("Read", "Run");

        Assert.NotEqual(log.Habits[0].Id, log.Habits[1].Id);
    }

    [Fact]
    public void Habits_keep_the_order_they_were_added_even_on_the_same_day()
    {
        var log = LogWith("Run", "Read", "Meditate");

        Assert.Equal(["Run", "Read", "Meditate"], log.Habits.Select(h => h.Name));
    }

    [Theory]
    [InlineData("", AddHabitOutcome.Empty)]
    [InlineData("   ", AddHabitOutcome.Empty)]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", AddHabitOutcome.TooLong)]
    public void Invalid_names_are_rejected_and_nothing_is_added(string name, AddHabitOutcome expected)
    {
        var result = HabitLog.Empty.AddHabit(name, Today);

        Assert.Equal(expected, result.Outcome);
        Assert.Empty(result.Log.Habits);
    }

    [Theory]
    [InlineData("read")]
    [InlineData(" Read ")]
    [InlineData("  read ")]
    public void Duplicate_names_are_rejected(string candidate)
    {
        var log = LogWith("Read");

        var result = log.AddHabit(candidate, Today);

        Assert.Equal(AddHabitOutcome.Duplicate, result.Outcome);
        Assert.Single(result.Log.Habits);
    }

    [Fact]
    public void A_name_that_only_starts_the_same_is_not_a_duplicate()
    {
        var result = LogWith("Read").AddHabit("Read 10", Today);

        Assert.Equal(AddHabitOutcome.Added, result.Outcome);
    }

    [Fact]
    public void Toggling_today_marks_it_complete_then_incomplete()
    {
        var log = LogWith("Read");
        var id = log.Habits[0].Id;

        var on = log.Toggle(id, Today, Today);
        Assert.Equal(ToggleOutcome.Toggled, on.Outcome);
        Assert.True(on.Log.IsCompleted(id, Today));

        var off = on.Log.Toggle(id, Today, Today);
        Assert.Equal(ToggleOutcome.Toggled, off.Outcome);
        Assert.False(off.Log.IsCompleted(id, Today));
    }

    [Fact]
    public void Toggling_one_habit_does_not_affect_another()
    {
        var log = LogWith("Read", "Run");

        var result = log.Toggle(log.Habits[0].Id, Today, Today);

        Assert.False(result.Log.IsCompleted(log.Habits[1].Id, Today));
    }

    [Fact]
    public void The_oldest_day_in_the_editable_window_can_be_toggled()
    {
        var created = Today.AddDays(-30);
        var log = HabitLog.Empty.AddHabit("Read", created).Log;

        var result = log.Toggle(log.Habits[0].Id, Today.AddDays(-7), Today);

        Assert.Equal(ToggleOutcome.Toggled, result.Outcome);
    }

    [Fact]
    public void A_day_before_the_editable_window_cannot_be_toggled()
    {
        var created = Today.AddDays(-30);
        var log = HabitLog.Empty.AddHabit("Read", created).Log;

        var result = log.Toggle(log.Habits[0].Id, Today.AddDays(-8), Today);

        Assert.Equal(ToggleOutcome.NotEditable, result.Outcome);
        Assert.False(result.Log.IsCompleted(log.Habits[0].Id, Today.AddDays(-8)));
    }

    [Fact]
    public void A_future_day_cannot_be_toggled()
    {
        var log = LogWith("Read");

        var result = log.Toggle(log.Habits[0].Id, Today.AddDays(1), Today);

        Assert.Equal(ToggleOutcome.NotEditable, result.Outcome);
    }

    [Fact]
    public void A_day_before_the_habit_was_created_cannot_be_toggled()
    {
        var log = LogWith("Read");

        var result = log.Toggle(log.Habits[0].Id, Today.AddDays(-1), Today);

        Assert.Equal(ToggleOutcome.NotEditable, result.Outcome);
    }

    [Fact]
    public void When_the_clock_goes_back_before_creation_today_cannot_be_toggled()
    {
        var log = LogWith("Read");
        var earlierToday = Today.AddDays(-1);

        var result = log.Toggle(log.Habits[0].Id, earlierToday, earlierToday);

        Assert.Equal(ToggleOutcome.NotEditable, result.Outcome);
    }

    [Fact]
    public void The_editable_window_spans_a_year_boundary()
    {
        var newYear = new DateOnly(2027, 1, 3);
        var log = HabitLog.Empty.AddHabit("Read", new DateOnly(2026, 12, 1)).Log;

        var result = log.Toggle(log.Habits[0].Id, new DateOnly(2026, 12, 27), newYear);

        Assert.Equal(ToggleOutcome.Toggled, result.Outcome);
    }

    [Fact]
    public void Toggling_an_unknown_habit_throws()
    {
        var unknown = HabitId.New();

        Assert.Throws<ArgumentException>(() => HabitLog.Empty.Toggle(unknown, Today, Today));
    }

    [Fact]
    public void Progress_counts_habits_completed_on_a_day()
    {
        var log = LogWith("A", "B", "C", "D", "E");
        foreach (var habit in log.Habits.Take(3))
        {
            log = log.Toggle(habit.Id, Today, Today).Log;
        }

        Assert.Equal(new DailyProgress(Done: 3, Total: 5), log.ProgressOn(Today));
    }

    [Fact]
    public void Progress_only_counts_habits_active_on_that_day()
    {
        var log = LogWith("Read");
        log = log.AddHabit("Run", Today.AddDays(1)).Log;

        Assert.Equal(new DailyProgress(Done: 0, Total: 1), log.ProgressOn(Today));
        Assert.Equal(new DailyProgress(Done: 0, Total: 0), log.ProgressOn(Today.AddDays(-1)));
    }

    [Fact]
    public void Progress_for_an_empty_log_is_zero_of_zero()
    {
        Assert.Equal(new DailyProgress(Done: 0, Total: 0), HabitLog.Empty.ProgressOn(Today));
    }

    [Fact]
    public void A_habit_is_active_from_its_creation_date()
    {
        var habit = LogWith("Read").Habits[0];

        Assert.True(habit.IsActiveOn(Today));
        Assert.False(habit.IsActiveOn(Today.AddDays(-1)));
    }
}
