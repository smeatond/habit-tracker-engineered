using System.Globalization;
using HabitTracker.Domain;
using Microsoft.JSInterop;

namespace HabitTracker.Web.Storage;

/// <summary>Saves the habit log in the browser's localStorage (ADR-0007). The only code that touches localStorage.</summary>
public sealed class LocalStorageHabitStore : IHabitStore, IAsyncDisposable
{
    public const string ModulePath = "./js/storage.js";
    /// <summary>Namespaced by GitHub owner and repo, because every Pages site of an owner shares one origin's localStorage (ADR-0013).</summary>
    private const string KeyNamespace = "smeatond.habit-tracker-engineered.";
    public const string DataKey = KeyNamespace + "data";
    public const string BackupKeyPrefix = KeyNamespace + "backup.";

    private const string BackupTimestampFormat = "yyyyMMdd'T'HHmmssfff'Z'";

    private readonly IJSRuntime _jsRuntime;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<LocalStorageHabitStore> _logger;
    private IJSObjectReference? _module;

    /// <summary>Stays false until a load has read the stored data, so data that couldn't be read is never overwritten (US-04 AC9).</summary>
    private bool _canSave;

    public LocalStorageHabitStore(IJSRuntime jsRuntime, TimeProvider timeProvider, ILogger<LocalStorageHabitStore> logger)
    {
        _jsRuntime = jsRuntime;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<LoadResult> LoadAsync()
    {
        _canSave = false;
        LoadResult result;
        try
        {
            result = await ReadStoredDataAsync();
        }
        catch (JSException exception)
        {
            _logger.LogWarning(exception, "Storage unavailable; changes won't be saved this session.");
            result = new LoadResult(LoadStatus.Unavailable, HabitLog.Empty, []);
        }

        _canSave = result.CanSave;
        return result;
    }

    public async Task<bool> SaveAsync(HabitLog log)
    {
        if (!_canSave || _module is null)
        {
            return false;
        }

        try
        {
            await _module.InvokeVoidAsync("setItem", DataKey, HabitLogJson.Write(log));
            return true;
        }
        catch (JSException exception)
        {
            _logger.LogWarning(exception, "Saving failed; the change is kept for this session only.");
            return false;
        }
    }

    public async Task<bool> DeleteBackupsAsync(IReadOnlyList<StoredBackup> backups)
    {
        if (_module is null)
        {
            return false;
        }

        try
        {
            foreach (var backup in backups)
            {
                await _module.InvokeVoidAsync("removeItem", backup.Key);
            }
            return true;
        }
        catch (JSException exception)
        {
            _logger.LogWarning(exception, "Deleting backups failed.");
            return false;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_module is not null)
        {
            await _module.DisposeAsync();
        }
    }

    private async Task<LoadResult> ReadStoredDataAsync()
    {
        _module ??= await _jsRuntime.InvokeAsync<IJSObjectReference>("import", ModulePath);

        var stored = await _module.InvokeAsync<string?>("getItem", DataKey);
        var (status, log) = stored is null ? (LoadStatus.Loaded, HabitLog.Empty) : HabitLogJson.Read(stored);

        var backups = await ReadBackupsAsync(_module);
        if (status == LoadStatus.Corrupt && !backups.Any(b => b.Contents == stored))
        {
            _logger.LogWarning("Stored data couldn't be read; keeping it in a backup and starting empty.");
            var backup = new StoredBackup(NewBackupKey(backups), stored!);
            await _module.InvokeVoidAsync("setItem", backup.Key, backup.Contents);
            backups = [.. backups, backup];
        }

        return new LoadResult(status, log, backups);
    }

    private static async Task<IReadOnlyList<StoredBackup>> ReadBackupsAsync(IJSObjectReference module)
    {
        var keys = await module.InvokeAsync<string[]>("keysStartingWith", BackupKeyPrefix);
        var backups = new List<StoredBackup>();
        foreach (var key in keys.Order(StringComparer.Ordinal))
        {
            var contents = await module.InvokeAsync<string?>("getItem", key);
            if (contents is not null)
            {
                backups.Add(new StoredBackup(key, contents));
            }
        }
        return backups;
    }

    /// <summary>Never reuses a key, so an existing backup is never overwritten (US-04 AC7).</summary>
    private string NewBackupKey(IReadOnlyList<StoredBackup> existing)
    {
        var baseKey = BackupKeyPrefix + _timeProvider.GetUtcNow().ToString(BackupTimestampFormat, CultureInfo.InvariantCulture);
        var key = baseKey;
        for (var suffix = 2; existing.Any(b => b.Key == key); suffix++)
        {
            key = $"{baseKey}-{suffix}";
        }
        return key;
    }
}
