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

/// <summary>All habits, in creation order, the days each was completed (ADR-0003) and when each was paused (ADR-0014).</summary>
public sealed record HabitLog
{
    /// <summary>Today plus this many days before it can be changed.</summary>
    public const int EditableWindowDays = 7;

    public static readonly HabitLog Empty = new([], [], []);

    private readonly ImmutableList<Habit> _habits;
    private readonly ImmutableHashSet<Completion> _completions;

    /// <summary>Each habit's pauses are in date order; only its last can still be open.</summary>
    private readonly ImmutableList<PausePeriod> _pauses;

    private HabitLog(ImmutableList<Habit> habits, ImmutableHashSet<Completion> completions, ImmutableList<PausePeriod> pauses)
    {
        _habits = habits;
        _completions = completions;
        _pauses = pauses;
    }

    public IReadOnlyList<Habit> Habits => _habits;

    public IReadOnlyCollection<Completion> Completions => _completions;

    public IReadOnlyCollection<PausePeriod> Pauses => _pauses;

    public static HabitLog? TryRestore(IEnumerable<Habit> habits, IEnumerable<Completion> completions) =>
        TryRestore(habits, completions, []);

    /// <summary>
    /// Rebuilds a log from stored data, or returns null if the data breaks the domain rules (US-04 AC6).
    /// Dates after today are allowed: the device clock may have gone back (ADR-0002).
    /// </summary>
    public static HabitLog? TryRestore(IEnumerable<Habit> habits, IEnumerable<Completion> completions, IEnumerable<PausePeriod> pauses)
    {
        var habitList = habits.ToImmutableList();
        var completionSet = completions.ToImmutableHashSet();
        var pauseList = pauses.ToImmutableList();

        if (!habitList.All(HasValidStoredName) || HasDuplicateIds(habitList) || HasDuplicateNames(habitList))
        {
            return null;
        }

        var habitsById = habitList.ToDictionary(h => h.Id);
        var completionsAreValid = completionSet.All(c =>
            habitsById.TryGetValue(c.HabitId, out var habit) && habit.IsActiveOn(c.Day));

        return completionsAreValid && ArePausesValid(pauseList, habitsById)
            ? new HabitLog(habitList, completionSet, pauseList)
            : null;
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
        return new AddHabitResult(outcome, new HabitLog(_habits.Add(habit), _completions, _pauses));
    }

    public ToggleResult Toggle(HabitId habitId, DateOnly day, DateOnly today)
    {
        var habit = GetHabit(habitId);

        if (!CanToggle(habit, day, today))
        {
            return new ToggleResult(ToggleOutcome.NotEditable, this);
        }

        var completion = new Completion(habitId, day);
        var completions = _completions.Contains(completion)
            ? _completions.Remove(completion)
            : _completions.Add(completion);

        return new ToggleResult(ToggleOutcome.Toggled, new HabitLog(_habits, completions, _pauses));
    }

    /// <summary>
    /// Starts a pause today, or no earlier than the habit's creation or last resume if the clock went back (US-11 AC2, AC12).
    /// Pausing on the day it was resumed reopens that pause. A paused habit is left as it is.
    /// </summary>
    public HabitLog Pause(HabitId habitId, DateOnly today)
    {
        var habit = GetHabit(habitId);
        if (IsPaused(habitId))
        {
            return this;
        }

        var last = PausesFor(habitId).LastOrDefault();
        var start = Later(today, last?.End ?? habit.CreatedOn);
        var pauses = last is not null && last.End == start
            ? _pauses.Replace(last, last with { End = null })
            : _pauses.Add(new PausePeriod(habitId, start, null));

        return new HabitLog(_habits, _completions, pauses);
    }

    /// <summary>
    /// Ends the pause today, or on its start day if the clock went back, which removes it (US-11 AC2, AC12).
    /// An active habit is left as it is.
    /// </summary>
    public HabitLog Resume(HabitId habitId, DateOnly today)
    {
        _ = GetHabit(habitId);
        var open = _pauses.FirstOrDefault(p => p.HabitId == habitId && p.End is null);
        if (open is null)
        {
            return this;
        }

        var end = Later(today, open.Start);
        var pauses = end == open.Start
            ? _pauses.Remove(open)
            : _pauses.Replace(open, open with { End = end });

        return new HabitLog(_habits, _completions, pauses);
    }

    public IReadOnlyList<PausePeriod> PausesFor(HabitId habitId) => [.. _pauses.Where(p => p.HabitId == habitId)];

    /// <summary>Paused now, whatever today is: its last pause hasn't been resumed.</summary>
    public bool IsPaused(HabitId habitId) => _pauses.Any(p => p.HabitId == habitId && p.End is null);

    public bool IsPausedOn(HabitId habitId, DateOnly day) => _pauses.Any(p => p.HabitId == habitId && p.Includes(day));

    /// <summary>Removes the habit and its whole history, pauses included (Decision 4). An unknown id changes nothing, so a repeated delete is harmless.</summary>
    public HabitLog DeleteHabit(HabitId habitId)
    {
        var habits = _habits.RemoveAll(h => h.Id == habitId);
        if (habits.Count == _habits.Count)
        {
            return this;
        }

        return new HabitLog(
            habits,
            _completions.Where(c => c.HabitId != habitId).ToImmutableHashSet(),
            _pauses.RemoveAll(p => p.HabitId == habitId));
    }

    public Habit? FindHabit(HabitId habitId) => _habits.FirstOrDefault(h => h.Id == habitId);

    public bool IsCompleted(HabitId habitId, DateOnly day) => _completions.Contains(new Completion(habitId, day));

    /// <summary>A day can be changed if the habit existed then, wasn't paused, and it's in the editable window (US-07, US-11 AC5).</summary>
    public bool CanToggle(Habit habit, DateOnly day, DateOnly today) =>
        habit.IsActiveOn(day) && !IsPausedOn(habit.Id, day) && IsInEditableWindow(day, today);

    /// <summary>A completion stored for a day after today (the clock went back) shows as future, not completed.</summary>
    public DayState StateOn(Habit habit, DateOnly day, DateOnly today) =>
        !habit.IsActiveOn(day) ? DayState.BeforeCreation
        : day > today ? DayState.Future
        : IsCompleted(habit.Id, day) ? DayState.Completed
        : IsPausedOn(habit.Id, day) ? DayState.Paused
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
        var isTodayDone = IsCompleted(habit.Id, today);
        var activeDaysBeforeToday = DaysFrom(habit.CreatedOn, today.AddDays(-1)).Count(day => IsActiveDay(habit, day));

        return new HabitStats(
            CurrentStreak(habit, today, isTodayDone),
            LongestStreak(habit, today),
            _completions.Count(c => c.HabitId == habit.Id && c.Day <= today),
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
        var active = _habits.Where(h => IsActiveDay(h, day)).ToList();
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
        var activeDays = days.Where(day => day <= today && IsActiveDay(habit, day)).ToList();
        return (activeDays.Count(day => IsCompleted(habit.Id, day)), activeDays.Count);
    }

    /// <summary>Decision 7: a paused day counts only once it's completed. Future days are left to the caller.</summary>
    private bool IsActiveDay(Habit habit, DateOnly day) =>
        habit.IsActiveOn(day) && (IsCompleted(habit.Id, day) || !IsPausedOn(habit.Id, day));

    /// <summary>
    /// Counts back from today, or from yesterday while today isn't done yet (US-09 AC1), stepping over paused days (US-11 AC9).
    /// Pauses never start before creation, so the walk always stops.
    /// </summary>
    private int CurrentStreak(Habit habit, DateOnly today, bool isTodayDone)
    {
        var streak = 0;
        for (var day = isTodayDone ? today : today.AddDays(-1);
             IsCompleted(habit.Id, day) || IsPausedOn(habit.Id, day);
             day = day.AddDays(-1))
        {
            if (IsCompleted(habit.Id, day))
            {
                streak++;
            }
        }
        return streak;
    }

    /// <summary>A paused day without a completion neither ends nor extends a run (US-11 AC9).</summary>
    private int LongestStreak(Habit habit, DateOnly today)
    {
        var longest = 0;
        var run = 0;
        foreach (var day in DaysFrom(habit.CreatedOn, today))
        {
            if (IsCompleted(habit.Id, day))
            {
                run++;
                longest = Math.Max(longest, run);
            }
            else if (!IsPausedOn(habit.Id, day))
            {
                run = 0;
            }
        }
        return longest;
    }

    /// <summary>Every day from <paramref name="first"/> to <paramref name="last"/> inclusive; none if last is earlier.</summary>
    private static IEnumerable<DateOnly> DaysFrom(DateOnly first, DateOnly last) =>
        Enumerable.Range(0, Math.Max(0, last.DayNumber - first.DayNumber + 1)).Select(first.AddDays);

    private static DateOnly Later(DateOnly a, DateOnly b) => a > b ? a : b;

    private Habit GetHabit(HabitId habitId) =>
        FindHabit(habitId) ?? throw new ArgumentException($"No habit with id {habitId.Value}.", nameof(habitId));

    /// <summary>US-11 AC11: each pause belongs to a habit, starts on or after its creation and ends after it starts; a habit's pauses follow one another.</summary>
    private static bool ArePausesValid(IReadOnlyList<PausePeriod> pauses, IReadOnlyDictionary<HabitId, Habit> habitsById) =>
        pauses.All(p => habitsById.TryGetValue(p.HabitId, out var habit) && p.Start >= habit.CreatedOn && (p.End is null || p.End > p.Start))
        && pauses.GroupBy(p => p.HabitId).All(FollowOneAnother);

    /// <summary>Each pause starts on or after the one before ended, so they're in order, don't overlap, and only the last is open.</summary>
    private static bool FollowOneAnother(IEnumerable<PausePeriod> habitPauses) =>
        habitPauses.Zip(habitPauses.Skip(1)).All(pair => pair.First.End is { } end && pair.Second.Start >= end);

    private static bool HasDuplicateIds(IReadOnlyList<Habit> habits) =>
        habits.Select(h => h.Id).Distinct().Count() != habits.Count;

    private static bool HasDuplicateNames(IReadOnlyList<Habit> habits) =>
        habits.Where((habit, index) => habits.Take(index).Any(earlier => HabitName.IsSameName(earlier.Name, habit.Name))).Any();

    private static bool IsInEditableWindow(DateOnly day, DateOnly today) =>
        day <= today && day >= today.AddDays(-EditableWindowDays);
}
