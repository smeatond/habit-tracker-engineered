using HabitTracker.Domain;

namespace HabitTracker.Web.Storage;

/// <summary>Keeps data for the current session only (ADR-0006). Replaced by localStorage in slice 2; kept for tests.</summary>
public sealed class InMemoryHabitStore : IHabitStore
{
    private HabitLog _log = HabitLog.Empty;

    public Task<HabitLog> LoadAsync() => Task.FromResult(_log);

    public Task SaveAsync(HabitLog log)
    {
        _log = log;
        return Task.CompletedTask;
    }
}
