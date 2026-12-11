using HabitTracker.Domain;
using HabitTracker.Web.Storage;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;

namespace HabitTracker.Web.Services;

public enum ImportOutcome
{
    Ready,
    Invalid,
    NewerVersion,
}

/// <param name="Log">The backup's data when <see cref="ImportOutcome.Ready"/>, otherwise empty.</param>
public sealed record ImportCheck(ImportOutcome Outcome, HabitLog Log);

/// <summary>
/// Reads a backup file the user picked and checks it with the same rules as stored data, so an import can never
/// save data the app would later treat as corrupt (US-10 AC3, AC4; US-04 AC6).
/// </summary>
public sealed class ImportFileReader(ILogger<ImportFileReader> logger)
{
    /// <summary>Browsers give localStorage about 5 MB, so a bigger file couldn't be saved anyway.</summary>
    public const long MaxFileBytes = 5 * 1024 * 1024;

    public async Task<ImportCheck> ReadAsync(IBrowserFile file)
    {
        string contents;
        try
        {
            await using var stream = file.OpenReadStream(MaxFileBytes);
            using var reader = new StreamReader(stream);
            contents = await reader.ReadToEndAsync();
        }
        // The browser reports a file it can't read, e.g. one moved since it was picked, as a JSException.
        catch (Exception exception) when (exception is IOException or JSException)
        {
            logger.LogWarning(exception, "Import file {FileName} couldn't be read.", file.Name);
            return new ImportCheck(ImportOutcome.Invalid, HabitLog.Empty);
        }

        var (status, log) = HabitLogJson.Read(contents);
        var outcome = status switch
        {
            LoadStatus.Loaded => ImportOutcome.Ready,
            LoadStatus.NewerVersion => ImportOutcome.NewerVersion,
            _ => ImportOutcome.Invalid,
        };
        return new ImportCheck(outcome, log);
    }
}
