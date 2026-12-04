using HabitTracker.Web.Browser;

namespace HabitTracker.Web.Tests;

public sealed class FakeFileDownload : IFileDownload
{
    public List<(string FileName, string Contents)> Downloads { get; } = [];

    public bool Succeeds { get; set; } = true;

    public Task<bool> DownloadJsonAsync(string fileName, string contents)
    {
        Downloads.Add((fileName, contents));
        return Task.FromResult(Succeeds);
    }
}
