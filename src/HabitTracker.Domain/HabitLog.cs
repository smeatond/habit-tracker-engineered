using System.Collections.Immutable;

namespace HabitTracker.Domain;

public enum AddHabitOutcome
{
    Added,
    Empty,
    TooLong,
    Duplicate,
}

public enum ToggleOutcome
{
    Toggled,
    NotEditable,
}

public sealed record AddHabitResult(AddHabitOutcome Outcome, HabitLog Log);

public sealed record ToggleResult(ToggleOutcome Outcome, HabitLog Log);

public sealed record DailyProgress(int Done, int Total);

/// <summary>All habits, in creation order, and the days each was completed (ADR-0003).</summary>
public sealed record HabitLog
{
    /// <summary>Today plus this many days before it can be changed.</summary>
    public const int EditableWindowDays = 7;

    public static readonly HabitLog Empty = new([], []);

    private readonly ImmutableList<Habit> _habits;
    private readonly ImmutableHashSet<Completion> _completions;

    private HabitLog(ImmutableList<Habit> habits, ImmutableHashSet<Completion> completions)
    {
        _habits = habits;
        _completions = completions;
    }

    public IReadOnlyList<Habit> Habits => _habits;

    public AddHabitResult AddHabit(string name, DateOnly today)
    {
        var validation = HabitName.Validate(name);

        var outcome = validation.Status switch
        {
            HabitNameStatus.Empty => AddHabitOutcome.Empty,
            HabitNameStatus.TooLong => AddHabitOutcome.TooLong,
            _ when Habits.Any(h => HabitName.IsSameName(h.Name, validation.TrimmedName)) => AddHabitOutcome.Duplicate,
            _ => AddHabitOutcome.Added,
        };

        if (outcome != AddHabitOutcome.Added)
        {
            return new AddHabitResult(outcome, this);
        }

        var habit = new Habit(HabitId.New(), validation.TrimmedName, today);
        return new AddHabitResult(outcome, new HabitLog(_habits.Add(habit), _completions));
    }

    public ToggleResult Toggle(HabitId habitId, DateOnly day, DateOnly today)
    {
        var habit = _habits.FirstOrDefault(h => h.Id == habitId)
            ?? throw new ArgumentException($"No habit with id {habitId.Value}.", nameof(habitId));

        if (!IsInEditableWindow(day, today) || !habit.IsActiveOn(day))
        {
            return new ToggleResult(ToggleOutcome.NotEditable, this);
        }

        var completion = new Completion(habitId, day);
        var completions = _completions.Contains(completion)
            ? _completions.Remove(completion)
            : _completions.Add(completion);

        return new ToggleResult(ToggleOutcome.Toggled, new HabitLog(_habits, completions));
    }

    public bool IsCompleted(HabitId habitId, DateOnly day) => _completions.Contains(new Completion(habitId, day));

    /// <summary>Only habits active on <paramref name="day"/> count, so the total is always achievable.</summary>
    public DailyProgress ProgressOn(DateOnly day)
    {
        var active = _habits.Where(h => h.IsActiveOn(day)).ToList();
        return new DailyProgress(active.Count(h => IsCompleted(h.Id, day)), active.Count);
    }

    private static bool IsInEditableWindow(DateOnly day, DateOnly today) =>
        day <= today && day >= today.AddDays(-EditableWindowDays);

    private sealed record Completion(HabitId HabitId, DateOnly Day);
}
