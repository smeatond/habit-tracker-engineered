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

    /// <summary>Makes the next load wait until the returned source is completed.</summary>
    public TaskCompletionSource<LoadResult> HoldNextLoad() => _pendingLoad = new TaskCompletionSource<LoadResult>();

    public Task<LoadResult> LoadAsync() => _pendingLoad?.Task ?? Task.FromResult(LoadResult);

    public Task<bool> SaveAsync(HabitLog log)
    {
        SaveAttempts++;
        return Task.FromResult(SavesSucceed);
    }
}
