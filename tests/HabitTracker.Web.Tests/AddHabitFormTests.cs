using AngleSharp.Dom;
using HabitTracker.Domain;
using HabitTracker.Web.Components;

namespace HabitTracker.Web.Tests;

public class AddHabitFormTests : BunitContext
{
    private readonly List<string> _submitted = [];
    private AddHabitOutcome _nextOutcome = AddHabitOutcome.Added;

    private IRenderedComponent<AddHabitForm> RenderForm() =>
        Render<AddHabitForm>(ps => ps.Add(p => p.OnAdd, name =>
        {
            _submitted.Add(name);
            return Task.FromResult(_nextOutcome);
        }));

    private static IElement AddButton(IRenderedComponent<AddHabitForm> cut) => cut.Find("button[type=submit]");

    [Fact]
    public void The_input_is_labelled_and_not_auto_focused()
    {
        var cut = RenderForm();

        var input = cut.Find("input");
        Assert.Equal("new-habit-name", cut.Find("label").GetAttribute("for"));
        Assert.False(input.HasAttribute("autofocus"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\u200B")]
    public void Add_is_disabled_when_the_name_has_no_visible_characters(string name)
    {
        var cut = RenderForm();

        cut.Find("input").Input(name);

        Assert.True(AddButton(cut).HasAttribute("disabled"));
    }

    [Fact]
    public void Submitting_adds_the_habit_and_clears_the_input()
    {
        var cut = RenderForm();

        cut.Find("input").Input("Read 10 pages");
        cut.Find("form").Submit();

        Assert.Equal(["Read 10 pages"], _submitted);
        Assert.Equal("", cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public void Submitting_an_empty_name_does_nothing()
    {
        var cut = RenderForm();

        cut.Find("form").Submit();

        Assert.Empty(_submitted);
    }

    [Fact]
    public void A_duplicate_shows_a_message_that_clears_when_the_name_is_edited()
    {
        _nextOutcome = AddHabitOutcome.Duplicate;
        var cut = RenderForm();

        cut.Find("input").Input("  read ");
        cut.Find("form").Submit();

        Assert.Equal(AddHabitForm.DuplicateMessage, cut.Find("#new-habit-error").TextContent);
        Assert.Equal("  read ", cut.Find("input").GetAttribute("value"));
        Assert.Equal("true", cut.Find("input").GetAttribute("aria-invalid"));

        cut.Find("input").Input("  read 10");

        Assert.Equal("", cut.Find("#new-habit-error").TextContent);
    }

    [Fact]
    public void The_character_count_is_always_visible()
    {
        var cut = RenderForm();
        Assert.Equal("0/50", cut.Find("#new-habit-count").TextContent);

        cut.Find("input").Input("  Read  ");
        Assert.Equal("4/50", cut.Find("#new-habit-count").TextContent);
    }

    [Fact]
    public void A_name_over_the_limit_is_not_cut_off_and_cannot_be_added()
    {
        var cut = RenderForm();
        var tooLong = new string('a', HabitName.MaxLength + 1);

        cut.Find("input").Input(tooLong);

        Assert.False(cut.Find("input").HasAttribute("maxlength"));
        Assert.Equal(tooLong, cut.Find("input").GetAttribute("value"));
        Assert.Equal("51/50", cut.Find("#new-habit-count").TextContent);
        Assert.Equal(AddHabitForm.TooLongMessage, cut.Find("#new-habit-error").TextContent);
        Assert.True(AddButton(cut).HasAttribute("disabled"));
    }

    [Fact]
    public void The_count_is_announced_only_near_the_limit()
    {
        var cut = RenderForm();
        var liveRegion = () => cut.Find(".visually-hidden[aria-live]");

        cut.Find("input").Input(new string('a', HabitName.LengthWarningThreshold - 1));
        Assert.Equal("", liveRegion().TextContent);

        cut.Find("input").Input(new string('a', HabitName.LengthWarningThreshold));
        Assert.Equal("40 of 50 characters", liveRegion().TextContent);
    }
}
