using HabitTracker.Domain;

namespace HabitTracker.Web.Storage;

public interface IHabitStore
{
    Task<HabitLog> LoadAsync();

    Task SaveAsync(HabitLog log);
}
