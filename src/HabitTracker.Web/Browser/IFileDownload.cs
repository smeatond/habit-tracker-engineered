namespace HabitTracker.Web.Browser;

/// <summary>Saves text as a file on the user's device (ADR-0001).</summary>
public interface IFileDownload
{
    /// <returns>False if the browser couldn't start the download.</returns>
    Task<bool> DownloadJsonAsync(string fileName, string contents);
}
