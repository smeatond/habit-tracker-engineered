using Microsoft.JSInterop;

namespace HabitTracker.Web.Browser;

public sealed class BrowserAppFocusEvents(IJSRuntime jsRuntime, ILogger<BrowserAppFocusEvents> logger)
    : IAppFocusEvents, IAsyncDisposable
{
    public const string ModulePath = "./js/app-focus.js";

    private Task? _start;
    private IJSObjectReference? _module;
    private IJSObjectReference? _listener;
    private DotNetObjectReference<BrowserAppFocusEvents>? _selfReference;

    public event Action? FocusRegained;

    /// <summary>Safe to call more than once or concurrently: the listener starts only once.</summary>
    public Task StartAsync() => _start ??= StartListeningAsync();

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

    private async Task StartListeningAsync()
    {
        IJSObjectReference? module = null;
        var selfReference = DotNetObjectReference.Create(this);
        try
        {
            module = await jsRuntime.InvokeAsync<IJSObjectReference>("import", ModulePath);
            _listener = await module.InvokeAsync<IJSObjectReference>("start", selfReference);
            _module = module;
            _selfReference = selfReference;
        }
        catch (JSException exception)
        {
            // The listener is optional: "today" is still re-checked on every interaction (ADR-0001).
            logger.LogWarning(exception, "Focus listener unavailable; the date will update on the next interaction instead.");
            selfReference.Dispose();
            if (module is not null)
            {
                await module.DisposeAsync();
            }
        }
    }
}
