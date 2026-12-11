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

    public IReadOnlyCollection<Completion> Completions => _completions;

    /// <summary>
    /// Rebuilds a log from stored data, or returns null if the data breaks the domain rules (US-04 AC6).
    /// Dates after today are allowed: the device clock may have gone back (ADR-0002).
    /// </summary>
    public static HabitLog? TryRestore(IEnumerable<Habit> habits, IEnumerable<Completion> completions)
    {
        var habitList = habits.ToImmutableList();
        var completionSet = completions.ToImmutableHashSet();

        if (!habitList.All(HasValidStoredName) || HasDuplicateIds(habitList) || HasDuplicateNames(habitList))
        {
            return null;
        }

        var habitsById = habitList.ToDictionary(h => h.Id);
        var completionsAreValid = completionSet.All(c =>
            habitsById.TryGetValue(c.HabitId, out var habit) && habit.IsActiveOn(c.Day));

        return completionsAreValid ? new HabitLog(habitList, completionSet) : null;
    }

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
        var habit = FindHabit(habitId)
            ?? throw new ArgumentException($"No habit with id {habitId.Value}.", nameof(habitId));

        if (!CanToggle(habit, day, today))
        {
            return new ToggleResult(ToggleOutcome.NotEditable, this);
        }

        var completion = new Completion(habitId, day);
        var completions = _completions.Contains(completion)
            ? _completions.Remove(completion)
            : _completions.Add(completion);

        return new ToggleResult(ToggleOutcome.Toggled, new HabitLog(_habits, completions));
    }

    /// <summary>Removes the habit and its whole history (Decision 4). An unknown id changes nothing, so a repeated delete is harmless.</summary>
    public HabitLog DeleteHabit(HabitId habitId)
    {
        var habits = _habits.RemoveAll(h => h.Id == habitId);
        if (habits.Count == _habits.Count)
        {
            return this;
        }

        return new HabitLog(habits, _completions.Where(c => c.HabitId != habitId).ToImmutableHashSet());
    }

    public Habit? FindHabit(HabitId habitId) => _habits.FirstOrDefault(h => h.Id == habitId);

    public bool IsCompleted(HabitId habitId, DateOnly day) => _completions.Contains(new Completion(habitId, day));

    /// <summary>A day can be changed if the habit existed then and it's in the editable window (US-07).</summary>
    public bool CanToggle(Habit habit, DateOnly day, DateOnly today) =>
        habit.IsActiveOn(day) && IsInEditableWindow(day, today);

    /// <summary>A completion stored for a day after today (the clock went back) shows as future, not completed.</summary>
    public DayState StateOn(Habit habit, DateOnly day, DateOnly today) =>
        !habit.IsActiveOn(day) ? DayState.BeforeCreation
        : day > today ? DayState.Future
        : IsCompleted(habit.Id, day) ? DayState.Completed
        : day == today ? DayState.TodayNotDone
        : DayState.Missed;

    public WeekProgress WeekProgressFor(Habit habit, DateOnly today)
    {
        var (done, activeDays) = CountSoFar(habit, Week.DaysContaining(today), today);
        return new WeekProgress(done, activeDays);
    }

    public MonthProgress MonthProgressFor(Habit habit, DateOnly month, DateOnly today)
    {
        var (done, activeDays) = CountSoFar(habit, Month.DaysContaining(month), today);
        return new MonthProgress(done, activeDays);
    }

    public HabitStats StatsFor(Habit habit, DateOnly today)
    {
        var completedDays = _completions
            .Where(c => c.HabitId == habit.Id && c.Day <= today)
            .Select(c => c.Day)
            .Order()
            .ToList();

        var isTodayDone = IsCompleted(habit.Id, today);
        var activeDaysBeforeToday = Math.Max(0, today.DayNumber - habit.CreatedOn.DayNumber);

        return new HabitStats(
            CurrentStreak(habit, today, isTodayDone),
            LongestStreak(completedDays),
            completedDays.Count,
            activeDaysBeforeToday + (isTodayDone ? 1 : 0));
    }

    /// <summary>All habits' active days added together, so a habit created mid-week weighs less.</summary>
    public WeekProgress WeekProgress(DateOnly today)
    {
        var perHabit = _habits.Select(h => WeekProgressFor(h, today)).ToList();
        return new WeekProgress(perHabit.Sum(p => p.Done), perHabit.Sum(p => p.ActiveDays));
    }

    /// <summary>Only habits active on <paramref name="day"/> count, so the total is always achievable.</summary>
    public DailyProgress ProgressOn(DateOnly day)
    {
        var active = _habits.Where(h => h.IsActiveOn(day)).ToList();
        return new DailyProgress(active.Count(h => IsCompleted(h.Id, day)), active.Count);
    }

    /// <summary>Names are stored already trimmed, so a name that trimming would change wasn't saved by this app.</summary>
    private static bool HasValidStoredName(Habit habit)
    {
        var validation = HabitName.Validate(habit.Name);
        return validation.Status == HabitNameStatus.Valid && validation.TrimmedName == habit.Name;
    }

    /// <summary>Active days up to and including today, whether or not today is done yet (US-06 AC3, ADR-0010).</summary>
    private (int Done, int ActiveDays) CountSoFar(Habit habit, IEnumerable<DateOnly> days, DateOnly today)
    {
        var activeDays = days.Where(day => day <= today && habit.IsActiveOn(day)).ToList();
        return (activeDays.Count(day => IsCompleted(habit.Id, day)), activeDays.Count);
    }

    /// <summary>Counts back from today, or from yesterday while today isn't done yet (US-09 AC1).</summary>
    private int CurrentStreak(Habit habit, DateOnly today, bool isTodayDone)
    {
        var streak = 0;
        for (var day = isTodayDone ? today : today.AddDays(-1); IsCompleted(habit.Id, day); day = day.AddDays(-1))
        {
            streak++;
        }
        return streak;
    }

    private static int LongestStreak(IReadOnlyList<DateOnly> sortedDays)
    {
        var longest = 0;
        var run = 0;
        for (var i = 0; i < sortedDays.Count; i++)
        {
            run = i > 0 && sortedDays[i - 1].AddDays(1) == sortedDays[i] ? run + 1 : 1;
            longest = Math.Max(longest, run);
        }
        return longest;
    }

    private static bool HasDuplicateIds(IReadOnlyList<Habit> habits) =>
        habits.Select(h => h.Id).Distinct().Count() != habits.Count;

    private static bool HasDuplicateNames(IReadOnlyList<Habit> habits) =>
        habits.Where((habit, index) => habits.Take(index).Any(earlier => HabitName.IsSameName(earlier.Name, habit.Name))).Any();

    private static bool IsInEditableWindow(DateOnly day, DateOnly today) =>
        day <= today && day >= today.AddDays(-EditableWindowDays);
}
