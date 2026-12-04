using HabitTracker.Web.Browser;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;

namespace HabitTracker.Web.Tests;

public class BrowserAppFocusEventsTests : BunitContext
{
    private BrowserAppFocusEvents CreateFocusEvents() =>
        new(JSInterop.JSRuntime, NullLogger<BrowserAppFocusEvents>.Instance);

    [Fact]
    public async Task Start_imports_the_module_and_starts_the_listener_once_even_when_called_concurrently()
    {
        var module = JSInterop.SetupModule(BrowserAppFocusEvents.ModulePath);
        module.SetupModule("start", _ => true);
        var focusEvents = CreateFocusEvents();

        await Task.WhenAll(focusEvents.StartAsync(), focusEvents.StartAsync());

        var start = module.VerifyInvoke("start");
        Assert.IsType<DotNetObjectReference<BrowserAppFocusEvents>>(start.Arguments[0]);
    }

    [Fact]
    public async Task A_module_that_fails_to_load_does_not_stop_the_app()
    {
        var focusEvents = new BrowserAppFocusEvents(new FailingJSRuntime(importSucceeds: false), NullLogger<BrowserAppFocusEvents>.Instance);

        await focusEvents.StartAsync();
        await focusEvents.DisposeAsync();
    }

    [Fact]
    public async Task A_listener_that_fails_to_start_does_not_stop_the_app_and_releases_the_module()
    {
        var jsRuntime = new FailingJSRuntime(importSucceeds: true);
        var focusEvents = new BrowserAppFocusEvents(jsRuntime, NullLogger<BrowserAppFocusEvents>.Instance);

        await focusEvents.StartAsync();

        Assert.True(jsRuntime.Module.Disposed);
        await focusEvents.DisposeAsync();
    }

    [Fact]
    public void A_callback_from_the_browser_raises_focus_regained()
    {
        var focusEvents = CreateFocusEvents();
        var raised = false;
        focusEvents.FocusRegained += () => raised = true;

        focusEvents.OnFocusRegained();

        Assert.True(raised);
    }

    [Fact]
    public async Task Disposing_stops_the_listener()
    {
        var module = JSInterop.SetupModule(BrowserAppFocusEvents.ModulePath);
        var listener = module.SetupModule("start", _ => true);
        listener.SetupVoid("stop").SetVoidResult();
        var focusEvents = CreateFocusEvents();
        await focusEvents.StartAsync();

        await focusEvents.DisposeAsync();

        listener.VerifyInvoke("stop");
    }
}
