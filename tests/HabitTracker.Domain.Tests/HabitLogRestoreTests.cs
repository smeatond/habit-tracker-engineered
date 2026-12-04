namespace HabitTracker.Domain.Tests;

/// <summary>US-04 AC6: stored data that breaks the domain rules is corrupt, never partly loaded.</summary>
public class HabitLogRestoreTests
{
    private static readonly DateOnly Today = new(2026, 12, 4);
    private static readonly Habit Read = new(HabitId.New(), "Read", Today.AddDays(-10));
    private static readonly Habit Walk = new(HabitId.New(), "Walk", Today.AddDays(-3));

    [Fact]
    public void Nothing_restores_to_an_empty_log()
    {
        var log = HabitLog.TryRestore([], []);

        Assert.NotNull(log);
        Assert.Empty(log.Habits);
        Assert.Empty(log.Completions);
    }

    [Fact]
    public void Valid_data_restores_with_habits_in_stored_order_and_all_completions()
    {
        var completions = new[] { new Completion(Read.Id, Today), new Completion(Walk.Id, Today.AddDays(-3)) };

        var log = HabitLog.TryRestore([Walk, Read], completions);

        Assert.NotNull(log);
        Assert.Equal([Walk, Read], log.Habits);
        Assert.Equal(completions.ToHashSet(), log.Completions.ToHashSet());
    }

    [Fact]
    public void A_completion_on_the_creation_day_is_valid()
    {
        var log = HabitLog.TryRestore([Read], [new Completion(Read.Id, Read.CreatedOn)]);

        Assert.NotNull(log);
        Assert.True(log.IsCompleted(Read.Id, Read.CreatedOn));
    }

    [Fact]
    public void Completions_across_a_leap_day_and_a_year_boundary_are_valid()
    {
        var habit = new Habit(HabitId.New(), "Read", new DateOnly(2027, 12, 31));
        var leapHabit = new Habit(HabitId.New(), "Walk", new DateOnly(2028, 2, 28));
        var completions = new[]
        {
            new Completion(habit.Id, new DateOnly(2027, 12, 31)),
            new Completion(habit.Id, new DateOnly(2028, 1, 1)),
            new Completion(leapHabit.Id, new DateOnly(2028, 2, 29)),
            new Completion(leapHabit.Id, new DateOnly(2028, 3, 1)),
        };

        var log = HabitLog.TryRestore([habit, leapHabit], completions);

        Assert.NotNull(log);
        Assert.Equal(completions.Length, log.Completions.Count);
    }

    [Fact]
    public void Future_dates_are_valid_because_the_clock_may_have_gone_back()
    {
        var habit = new Habit(HabitId.New(), "Read", Today.AddDays(2));

        var log = HabitLog.TryRestore([habit], [new Completion(habit.Id, Today.AddDays(3))]);

        Assert.NotNull(log);
        Assert.True(log.IsCompleted(habit.Id, Today.AddDays(3)));
    }

    [Fact]
    public void A_repeated_completion_is_valid_and_kept_once()
    {
        var completion = new Completion(Read.Id, Today);

        var log = HabitLog.TryRestore([Read], [completion, completion]);

        Assert.NotNull(log);
        Assert.Single(log.Completions);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("​")]
    [InlineData(" Read")]
    [InlineData("Read ")]
    [InlineData("​Read")]
    public void An_empty_or_untrimmed_name_is_corrupt(string name)
    {
        var habit = new Habit(HabitId.New(), name, Today);

        Assert.Null(HabitLog.TryRestore([habit], []));
    }

    [Fact]
    public void A_name_longer_than_the_maximum_is_corrupt()
    {
        var habit = new Habit(HabitId.New(), new string('a', HabitName.MaxLength + 1), Today);

        Assert.Null(HabitLog.TryRestore([habit], []));
    }

    [Fact]
    public void A_name_of_exactly_the_maximum_length_is_valid()
    {
        var habit = new Habit(HabitId.New(), new string('a', HabitName.MaxLength), Today);

        Assert.NotNull(HabitLog.TryRestore([habit], []));
    }

    [Fact]
    public void Duplicate_names_ignoring_case_are_corrupt()
    {
        var duplicate = new Habit(HabitId.New(), "read", Today);

        Assert.Null(HabitLog.TryRestore([Read, duplicate], []));
    }

    [Fact]
    public void Duplicate_ids_are_corrupt()
    {
        var sameId = new Habit(Read.Id, "Walk", Today);

        Assert.Null(HabitLog.TryRestore([Read, sameId], []));
    }

    [Fact]
    public void A_completion_for_a_habit_that_does_not_exist_is_corrupt()
    {
        Assert.Null(HabitLog.TryRestore([Read], [new Completion(HabitId.New(), Today)]));
    }

    [Fact]
    public void A_completion_before_the_habit_was_created_is_corrupt()
    {
        Assert.Null(HabitLog.TryRestore([Read], [new Completion(Read.Id, Read.CreatedOn.AddDays(-1))]));
    }

    [Fact]
    public void A_restored_log_still_rejects_a_duplicate_name_when_adding()
    {
        var log = HabitLog.TryRestore([Read], []);

        Assert.NotNull(log);
        Assert.Equal(AddHabitOutcome.Duplicate, log.AddHabit("READ", Today).Outcome);
    }
}
