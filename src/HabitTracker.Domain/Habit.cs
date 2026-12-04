namespace HabitTracker.Domain;

public sealed record Habit(HabitId Id, string Name, DateOnly CreatedOn)
{
    public bool IsActiveOn(DateOnly day) => day >= CreatedOn;
}
