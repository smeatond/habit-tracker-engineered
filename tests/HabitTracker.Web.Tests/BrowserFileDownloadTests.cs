using HabitTracker.Web.Browser;
using Microsoft.Extensions.Logging.Abstractions;

namespace HabitTracker.Web.Tests;

public class BrowserFileDownloadTests : BunitContext
{
    [Fact]
    public async Task Downloads_the_contents_under_the_file_name()
    {
        var module = JSInterop.SetupModule(BrowserFileDownload.ModulePath);
        module.SetupVoid("downloadJson", "backup.json", "{ not json").SetVoidResult();
        var download = new BrowserFileDownload(JSInterop.JSRuntime, NullLogger<BrowserFileDownload>.Instance);

        var started = await download.DownloadJsonAsync("backup.json", "{ not json");

        Assert.True(started);
        module.VerifyInvoke("downloadJson");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_download_that_fails_in_the_browser_returns_false(bool importSucceeds)
    {
        var download = new BrowserFileDownload(new FailingJSRuntime(importSucceeds), NullLogger<BrowserFileDownload>.Instance);

        var started = await download.DownloadJsonAsync("backup.json", "{}");

        Assert.False(started);
    }
}
