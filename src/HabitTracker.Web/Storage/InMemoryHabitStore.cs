using HabitTracker.Domain;

namespace HabitTracker.Web.Storage;

/// <summary>Keeps data for the current session only. Used in tests (ADR-0006).</summary>
public sealed class InMemoryHabitStore : IHabitStore
{
    private HabitLog _log = HabitLog.Empty;

    public Task<LoadResult> LoadAsync() => Task.FromResult(new LoadResult(LoadStatus.Loaded, _log, []));

    public Task<bool> SaveAsync(HabitLog log)
    {
        _log = log;
        return Task.FromResult(true);
    }
}
