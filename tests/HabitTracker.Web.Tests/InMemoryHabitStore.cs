using HabitTracker.Domain;
using HabitTracker.Web.Storage;

namespace HabitTracker.Web.Tests;

/// <summary>Keeps data in memory, for tests that don't care how it's stored (ADR-0006).</summary>
public sealed class InMemoryHabitStore : IHabitStore
{
    private HabitLog _log = HabitLog.Empty;

    public Task<LoadResult> LoadAsync() => Task.FromResult(new LoadResult(LoadStatus.Loaded, _log, []));

    public Task<bool> SaveAsync(HabitLog log)
    {
        _log = log;
        return Task.FromResult(true);
    }

    public Task<bool> DeleteBackupsAsync(IReadOnlyList<StoredBackup> backups) => Task.FromResult(true);
}
