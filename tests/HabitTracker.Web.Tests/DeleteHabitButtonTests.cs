using AngleSharp.Dom;
using HabitTracker.Web.Browser;
using HabitTracker.Web.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace HabitTracker.Web.Tests;

public class DeleteHabitButtonTests : BunitContext
{
    private readonly FakeModalDialog _dialog = new();
    private int _confirmations;

    public DeleteHabitButtonTests()
    {
        Services.AddSingleton<IModalDialog>(_dialog);
    }

    private IRenderedComponent<DeleteHabitButton> RenderFor(string name) =>
        Render<DeleteHabitButton>(ps => ps
            .Add(p => p.Name, name)
            .Add(p => p.OnConfirm, () => _confirmations++));

    private static void ClickDialogButton(IRenderedComponent<DeleteHabitButton> cut, string text) =>
        cut.FindAll("dialog button").Single(b => b.TextContent == text).Click();

    private ElementReference FocusedElement() => (ElementReference)JSInterop.VerifyFocusAsyncInvoke().Arguments[0]!;

    // bUnit writes a ref's id only in the markup of the render that created the element, so read it straight after.
    private static string RefId(IElement element)
    {
        var id = element.GetAttribute("blazor:elementReference");
        Assert.False(string.IsNullOrEmpty(id));
        return id;
    }

    [Fact]
    public void The_button_names_the_habit_it_deletes()
    {
        var cut = RenderFor("Read");

        var button = cut.Find("button.delete");
        Assert.Equal("button", button.GetAttribute("type"));
        Assert.Equal("Delete Read", button.TextContent.Trim());
    }

    [Fact]
    public void A_single_tap_asks_for_confirmation_without_deleting()
    {
        var cut = RenderFor("Read");

        cut.Find("button.delete").Click();

        Assert.Equal(0, _confirmations);
        Assert.Single(cut.FindAll("dialog"));
        Assert.Equal(1, _dialog.ShowCount);
    }

    [Fact]
    public void The_confirmation_names_the_habit_and_says_its_history_will_be_deleted()
    {
        var cut = RenderFor("Read");

        cut.Find("button.delete").Click();

        var dialog = cut.Find("dialog");
        var title = cut.Find($"#{dialog.GetAttribute("aria-labelledby")}");
        var description = cut.Find($"#{dialog.GetAttribute("aria-describedby")}");
        Assert.Equal("Delete “Read”?", title.TextContent);
        Assert.Equal("Its history will be deleted too. This can't be undone.", description.TextContent);
    }

    [Fact]
    public void Each_button_gets_its_own_dialog_ids()
    {
        var first = RenderFor("Read");
        var second = RenderFor("Run");

        first.Find("button.delete").Click();
        second.Find("button.delete").Click();

        Assert.NotEqual(
            first.Find("dialog").GetAttribute("aria-labelledby"),
            second.Find("dialog").GetAttribute("aria-labelledby"));
    }

    [Fact]
    public void Cancel_closes_without_deleting_and_returns_focus_to_the_delete_button()
    {
        var cut = RenderFor("Read");
        var deleteButton = RefId(cut.Find("button.delete"));
        cut.Find("button.delete").Click();

        ClickDialogButton(cut, "Cancel");

        Assert.Equal(0, _confirmations);
        Assert.Empty(cut.FindAll("dialog"));
        Assert.Equal(deleteButton, FocusedElement().Id);
    }

    [Fact]
    public void Escape_closes_without_deleting_and_returns_focus_to_the_delete_button()
    {
        var cut = RenderFor("Read");
        var deleteButton = RefId(cut.Find("button.delete"));
        cut.Find("button.delete").Click();

        cut.Find("dialog").TriggerEvent("oncancel", EventArgs.Empty);

        Assert.Equal(0, _confirmations);
        Assert.Empty(cut.FindAll("dialog"));
        Assert.Equal(deleteButton, FocusedElement().Id);
    }

    [Fact]
    public void Confirming_deletes_once_and_closes()
    {
        var cut = RenderFor("Read");
        cut.Find("button.delete").Click();

        ClickDialogButton(cut, "Delete");

        Assert.Equal(1, _confirmations);
        Assert.Empty(cut.FindAll("dialog"));
    }

    [Fact]
    public void Cancel_is_the_first_button_so_the_browser_focuses_it_rather_than_delete()
    {
        var cut = RenderFor("Read");

        cut.Find("button.delete").Click();

        Assert.Equal("Cancel", cut.Find("dialog button").TextContent);
    }

    [Fact]
    public void If_the_modal_cannot_open_the_dialog_is_shown_in_place_with_focus_on_cancel()
    {
        _dialog.Succeeds = false;
        var cut = RenderFor("Read");
        var deleteButton = RefId(cut.Find("button.delete"));

        cut.Find("button.delete").Click();

        var dialog = cut.Find("dialog");
        Assert.True(dialog.HasAttribute("open"));
        // The Cancel button's id isn't in the markup by now, but the only other focus target is the Delete button.
        Assert.NotEqual(deleteButton, FocusedElement().Id);
    }
}
