using Microsoft.JSInterop;

namespace HabitTracker.Web.Browser;

public sealed class BrowserAppFocusEvents(IJSRuntime jsRuntime) : IAppFocusEvents, IAsyncDisposable
{
    public const string ModulePath = "./js/app-focus.js";

    private IJSObjectReference? _module;
    private IJSObjectReference? _listener;
    private DotNetObjectReference<BrowserAppFocusEvents>? _selfReference;

    public event Action? FocusRegained;

    public async Task StartAsync()
    {
        if (_listener is not null)
        {
            return;
        }

        _module = await jsRuntime.InvokeAsync<IJSObjectReference>("import", ModulePath);
        _selfReference = DotNetObjectReference.Create(this);
        _listener = await _module.InvokeAsync<IJSObjectReference>("start", _selfReference);
    }

    [JSInvokable]
    public void OnFocusRegained() => FocusRegained?.Invoke();

    public async ValueTask DisposeAsync()
    {
        if (_listener is not null)
        {
            await _listener.InvokeVoidAsync("stop");
            await _listener.DisposeAsync();
        }

        if (_module is not null)
        {
            await _module.DisposeAsync();
        }

        _selfReference?.Dispose();
    }
}
