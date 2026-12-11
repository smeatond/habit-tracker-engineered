using HabitTracker.Domain;
using HabitTracker.Web.Storage;

namespace HabitTracker.Web.Tests;

/// <summary>Throws on the first load, then behaves like an in-memory store.</summary>
public sealed class FailingOnceHabitStore : IHabitStore
{
    private readonly InMemoryHabitStore _inner = new();
    private bool _hasFailed;

    public int LoadCount { get; private set; }

    public Task<LoadResult> LoadAsync()
    {
        LoadCount++;
        if (!_hasFailed)
        {
            _hasFailed = true;
            throw new InvalidOperationException("Storage unavailable");
        }
        return _inner.LoadAsync();
    }

    public Task<bool> SaveAsync(HabitLog log) => _inner.SaveAsync(log);

    public Task<bool> DeleteBackupsAsync(IReadOnlyList<StoredBackup> backups) => _inner.DeleteBackupsAsync(backups);
}
