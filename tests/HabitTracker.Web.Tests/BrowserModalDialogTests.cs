using HabitTracker.Web.Browser;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging.Abstractions;

namespace HabitTracker.Web.Tests;

public class BrowserModalDialogTests : BunitContext
{
    private static readonly ElementReference Dialog = new("dialog-1");

    [Fact]
    public async Task Shows_the_dialog_as_a_modal()
    {
        var module = JSInterop.SetupModule(BrowserModalDialog.ModulePath);
        module.SetupVoid("showModal", _ => true).SetVoidResult();
        var dialog = new BrowserModalDialog(JSInterop.JSRuntime, NullLogger<BrowserModalDialog>.Instance);

        var shown = await dialog.ShowModalAsync(Dialog);

        Assert.True(shown);
        var invocation = module.VerifyInvoke("showModal");
        Assert.Equal(Dialog, invocation.Arguments[0]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_dialog_that_fails_to_open_in_the_browser_returns_false(bool importSucceeds)
    {
        var dialog = new BrowserModalDialog(new FailingJSRuntime(importSucceeds), NullLogger<BrowserModalDialog>.Instance);

        var shown = await dialog.ShowModalAsync(Dialog);

        Assert.False(shown);
    }
}
