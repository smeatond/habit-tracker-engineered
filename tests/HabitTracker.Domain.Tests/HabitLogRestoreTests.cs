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

    // US-11 AC11: pause periods

    [Fact]
    public void Valid_pauses_restore_in_order()
    {
        var pauses = new[]
        {
            new PausePeriod(Read.Id, Read.CreatedOn, Read.CreatedOn.AddDays(2)),
            new PausePeriod(Read.Id, Today.AddDays(-3), null),
        };

        var log = HabitLog.TryRestore([Read], [], pauses);

        Assert.NotNull(log);
        Assert.Equal(pauses, log.PausesFor(Read.Id));
        Assert.True(log.IsPaused(Read.Id));
    }

    [Fact]
    public void Back_to_back_pauses_are_valid()
    {
        var pauses = new[]
        {
            new PausePeriod(Read.Id, Today.AddDays(-6), Today.AddDays(-4)),
            new PausePeriod(Read.Id, Today.AddDays(-4), Today.AddDays(-2)),
        };

        Assert.NotNull(HabitLog.TryRestore([Read], [], pauses));
    }

    [Fact]
    public void Pauses_of_different_habits_are_checked_separately()
    {
        var pauses = new[]
        {
            new PausePeriod(Read.Id, Today.AddDays(-6), Today.AddDays(-4)),
            new PausePeriod(Walk.Id, Today.AddDays(-3), null),
            new PausePeriod(Read.Id, Today.AddDays(-2), null),
        };

        Assert.NotNull(HabitLog.TryRestore([Read, Walk], [], pauses));
    }

    [Fact]
    public void A_completion_on_a_paused_day_is_valid()
    {
        var log = HabitLog.TryRestore(
            [Read], [new Completion(Read.Id, Today.AddDays(-1))], [new PausePeriod(Read.Id, Today.AddDays(-2), null)]);

        Assert.NotNull(log);
        Assert.True(log.IsCompleted(Read.Id, Today.AddDays(-1)));
    }

    [Fact]
    public void Pause_dates_after_today_are_valid_because_the_clock_may_have_gone_back()
    {
        Assert.NotNull(HabitLog.TryRestore([Read], [], [new PausePeriod(Read.Id, Today.AddDays(2), Today.AddDays(5))]));
    }

    public static TheoryData<string, PausePeriod[]> InvalidPauses => new()
    {
        { "unknown habit", [new PausePeriod(HabitId.New(), Today, null)] },
        { "starts before creation", [new PausePeriod(Read.Id, Read.CreatedOn.AddDays(-1), null)] },
        { "ends on its start", [new PausePeriod(Read.Id, Today.AddDays(-2), Today.AddDays(-2))] },
        { "ends before its start", [new PausePeriod(Read.Id, Today.AddDays(-2), Today.AddDays(-3))] },
        {
            "overlapping",
            [new PausePeriod(Read.Id, Today.AddDays(-6), Today.AddDays(-3)), new PausePeriod(Read.Id, Today.AddDays(-4), null)]
        },
        {
            "repeated",
            [new PausePeriod(Read.Id, Today.AddDays(-6), Today.AddDays(-3)), new PausePeriod(Read.Id, Today.AddDays(-6), Today.AddDays(-3))]
        },
        {
            "out of date order",
            [new PausePeriod(Read.Id, Today.AddDays(-2), null), new PausePeriod(Read.Id, Today.AddDays(-6), Today.AddDays(-4))]
        },
        {
            "open pause not last",
            [new PausePeriod(Read.Id, Today.AddDays(-6), null), new PausePeriod(Read.Id, Today.AddDays(-2), Today.AddDays(-1))]
        },
    };

    [Theory]
    [MemberData(nameof(InvalidPauses))]
    public void Pauses_that_break_the_rules_make_the_data_corrupt(string reason, PausePeriod[] pauses)
    {
        Assert.True(HabitLog.TryRestore([Read], [], pauses) is null, reason);
    }
}
