using HabitTracker.Domain;

namespace HabitTracker.Web.Storage;

public interface IHabitStore
{
    Task<LoadResult> LoadAsync();

    /// <returns>False if the data wasn't saved (ADR-0007).</returns>
    Task<bool> SaveAsync(HabitLog log);
}
