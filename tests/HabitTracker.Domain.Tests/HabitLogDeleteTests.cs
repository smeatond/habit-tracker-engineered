namespace HabitTracker.Domain.Tests;

public class HabitLogDeleteTests
{
    private static readonly DateOnly Today = new(2026, 12, 4);
    private static readonly DateOnly Yesterday = Today.AddDays(-1);

    private static HabitLog LogWith(params string[] names)
    {
        var log = HabitLog.Empty;
        foreach (var name in names)
        {
            log = log.AddHabit(name, Yesterday).Log;
        }
        return log;
    }

    private static HabitLog Complete(HabitLog log, Habit habit, params DateOnly[] days) =>
        days.Aggregate(log, (current, day) => current.Toggle(habit.Id, day, Today).Log);

    private static Habit Named(HabitLog log, string name) => log.Habits.Single(h => h.Name == name);

    [Fact]
    public void Deleting_removes_the_habit_and_keeps_the_others_in_order()
    {
        var log = LogWith("Run", "Read", "Meditate");

        var after = log.DeleteHabit(Named(log, "Read").Id);

        Assert.Equal(["Run", "Meditate"], after.Habits.Select(h => h.Name));
    }

    [Fact]
    public void Deleting_removes_all_of_the_habits_completions_and_only_those()
    {
        var log = LogWith("Run", "Read");
        var run = Named(log, "Run");
        var read = Named(log, "Read");
        log = Complete(log, read, Yesterday, Today);
        log = Complete(log, run, Yesterday);

        var after = log.DeleteHabit(read.Id);

        Assert.DoesNotContain(after.Completions, c => c.HabitId == read.Id);
        Assert.Equal([new Completion(run.Id, Yesterday)], after.Completions);
    }

    [Fact]
    public void Deleting_the_only_habit_leaves_an_empty_log()
    {
        var log = LogWith("Read");
        log = Complete(log, Named(log, "Read"), Today);

        var after = log.DeleteHabit(Named(log, "Read").Id);

        Assert.Empty(after.Habits);
        Assert.Empty(after.Completions);
    }

    [Fact]
    public void Deleting_does_not_change_the_original_log()
    {
        var log = LogWith("Read");

        log.DeleteHabit(Named(log, "Read").Id);

        Assert.Single(log.Habits);
    }

    [Fact]
    public void Deleting_a_habit_that_is_not_in_the_log_changes_nothing()
    {
        var log = LogWith("Read");
        var alreadyDeleted = Named(log, "Read").Id;
        log = log.DeleteHabit(alreadyDeleted);

        var after = log.DeleteHabit(alreadyDeleted);

        Assert.Same(log, after);
    }

    [Fact]
    public void A_deleted_habits_name_can_be_used_again_and_starts_with_no_history()
    {
        var log = LogWith("Read");
        log = Complete(log, Named(log, "Read"), Yesterday);
        log = log.DeleteHabit(Named(log, "Read").Id);

        var result = log.AddHabit("read", Today);

        Assert.Equal(AddHabitOutcome.Added, result.Outcome);
        var habit = Assert.Single(result.Log.Habits);
        Assert.Equal(Today, habit.CreatedOn);
        Assert.Empty(result.Log.Completions);
    }
}
