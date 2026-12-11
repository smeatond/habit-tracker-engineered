using HabitTracker.Domain;
using HabitTracker.Web.Storage;

namespace HabitTracker.Web.Tests;

/// <summary>A store whose load result and save outcome are set by the test.</summary>
public sealed class FakeHabitStore : IHabitStore
{
    private TaskCompletionSource<LoadResult>? _pendingLoad;

    public LoadResult LoadResult { get; set; } = new(LoadStatus.Loaded, HabitLog.Empty, []);

    public bool SavesSucceed { get; set; } = true;

    public int SaveAttempts { get; private set; }

    public HabitLog? LastSaved { get; private set; }

    public bool DeletesSucceed { get; set; } = true;

    public List<StoredBackup> DeletedBackups { get; } = [];

    /// <summary>Makes the next load wait until the returned source is completed.</summary>
    public TaskCompletionSource<LoadResult> HoldNextLoad() => _pendingLoad = new TaskCompletionSource<LoadResult>();

    public Task<LoadResult> LoadAsync() => _pendingLoad?.Task ?? Task.FromResult(LoadResult);

    public Task<bool> SaveAsync(HabitLog log)
    {
        SaveAttempts++;
        if (SavesSucceed)
        {
            LastSaved = log;
        }
        return Task.FromResult(SavesSucceed);
    }

    public Task<bool> DeleteBackupsAsync(IReadOnlyList<StoredBackup> backups)
    {
        if (DeletesSucceed)
        {
            DeletedBackups.AddRange(backups);
        }
        return Task.FromResult(DeletesSucceed);
    }
}
