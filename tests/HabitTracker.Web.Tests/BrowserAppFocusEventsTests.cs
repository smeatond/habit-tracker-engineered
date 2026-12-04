using HabitTracker.Web.Browser;
using Microsoft.JSInterop;

namespace HabitTracker.Web.Tests;

public class BrowserAppFocusEventsTests : BunitContext
{
    [Fact]
    public async Task Start_imports_the_module_and_starts_the_listener_once()
    {
        var module = JSInterop.SetupModule(BrowserAppFocusEvents.ModulePath);
        module.SetupModule("start", _ => true);
        var focusEvents = new BrowserAppFocusEvents(JSInterop.JSRuntime);

        await focusEvents.StartAsync();
        await focusEvents.StartAsync();

        var start = module.VerifyInvoke("start");
        Assert.IsType<DotNetObjectReference<BrowserAppFocusEvents>>(start.Arguments[0]);
    }

    [Fact]
    public void A_callback_from_the_browser_raises_focus_regained()
    {
        var focusEvents = new BrowserAppFocusEvents(JSInterop.JSRuntime);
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
        var focusEvents = new BrowserAppFocusEvents(JSInterop.JSRuntime);
        await focusEvents.StartAsync();

        await focusEvents.DisposeAsync();

        listener.VerifyInvoke("stop");
    }
}
