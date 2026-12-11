using HabitTracker.Domain;

namespace HabitTracker.Web.Storage;

public interface IHabitStore
{
    Task<LoadResult> LoadAsync();

    /// <returns>False if the data wasn't saved (ADR-0007).</returns>
    Task<bool> SaveAsync(HabitLog log);

    /// <summary>Deletes these corrupt-data backups (US-10 AC6). Backups made since they were loaded are kept.</summary>
    /// <returns>False if any of them couldn't be deleted.</returns>
    Task<bool> DeleteBackupsAsync(IReadOnlyList<StoredBackup> backups);
}
