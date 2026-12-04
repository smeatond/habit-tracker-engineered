using Microsoft.JSInterop;

namespace HabitTracker.Web.Browser;

public sealed class BrowserFileDownload(IJSRuntime jsRuntime, ILogger<BrowserFileDownload> logger)
    : IFileDownload, IAsyncDisposable
{
    public const string ModulePath = "./js/file-download.js";

    private IJSObjectReference? _module;

    public async Task<bool> DownloadJsonAsync(string fileName, string contents)
    {
        try
        {
            _module ??= await jsRuntime.InvokeAsync<IJSObjectReference>("import", ModulePath);
            await _module.InvokeVoidAsync("downloadJson", fileName, contents);
            return true;
        }
        catch (JSException exception)
        {
            logger.LogWarning(exception, "Download of {FileName} failed.", fileName);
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
}
