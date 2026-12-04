using HabitTracker.Domain;

namespace HabitTracker.Web.Storage;

public enum LoadStatus
{
    /// <summary>Stored data was read, or nothing was stored yet.</summary>
    Loaded,

    /// <summary>Stored data couldn't be read; it was kept in a backup and the app starts empty (US-04 AC3).</summary>
    Corrupt,

    /// <summary>Stored data was written by a newer version of the app and is left untouched (US-04 AC8).</summary>
    NewerVersion,

    /// <summary>Storage can't be used this session (US-04 AC4).</summary>
    Unavailable,
}

/// <param name="Backups">Every corrupt-data backup in storage, not just one made by this load (US-04 AC7).</param>
public sealed record LoadResult(LoadStatus Status, HabitLog Log, IReadOnlyList<StoredBackup> Backups)
{
    public bool CanSave => Status is LoadStatus.Loaded or LoadStatus.Corrupt;
}

/// <param name="Contents">The stored text exactly as it was found.</param>
public sealed record StoredBackup(string Key, string Contents);
