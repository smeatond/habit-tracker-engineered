namespace HabitTracker.Domain;

public readonly record struct HabitId(Guid Value)
{
    public static HabitId New() => new(Guid.NewGuid());
}
