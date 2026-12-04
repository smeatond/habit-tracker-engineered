using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace HabitTracker.Web.Browser;

public sealed class BrowserModalDialog(IJSRuntime jsRuntime, ILogger<BrowserModalDialog> logger)
    : IModalDialog, IAsyncDisposable
{
    public const string ModulePath = "./js/modal-dialog.js";

    private IJSObjectReference? _module;

    public async Task<bool> ShowModalAsync(ElementReference dialog)
    {
        try
        {
            _module ??= await jsRuntime.InvokeAsync<IJSObjectReference>("import", ModulePath);
            await _module.InvokeVoidAsync("showModal", dialog);
            return true;
        }
        catch (JSException exception)
        {
            logger.LogWarning(exception, "Dialog couldn't open as a modal; showing it in place instead.");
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
