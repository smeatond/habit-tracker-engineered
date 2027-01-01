using System.Globalization;
using HabitTracker.Domain;
using HabitTracker.Web.Components;

namespace HabitTracker.Web.Tests;

public class DayCellTests : BunitContext
{
    private static readonly DateOnly Wednesday = new(2026, 12, 2);

    public DayCellTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-GB");
    }

    private IRenderedComponent<DayCell> RenderCell(DayState state, bool canToggle, bool isToday = false, Action? onToggle = null, bool showDayNumber = false) =>
        Render<DayCell>(p => p
            .Add(c => c.Day, Wednesday)
            .Add(c => c.State, state)
            .Add(c => c.CanToggle, canToggle)
            .Add(c => c.IsToday, isToday)
            .Add(c => c.ShowDayNumber, showDayNumber)
            .Add(c => c.OnToggle, onToggle ?? (() => { })));

    [Theory]
    [InlineData(DayState.Completed, "true")]
    [InlineData(DayState.Missed, "false")]
    [InlineData(DayState.TodayNotDone, "false")]
    public void An_editable_day_is_a_toggle_button_with_its_state(DayState state, string pressed)
    {
        var cut = RenderCell(state, canToggle: true);

        var button = cut.Find("button");
        Assert.Equal(pressed, button.GetAttribute("aria-pressed"));
    }

    [Fact]
    public void The_button_label_names_the_date_and_stays_the_same_when_toggled()
    {
        var missed = RenderCell(DayState.Missed, canToggle: true);
        var completed = RenderCell(DayState.Completed, canToggle: true);

        Assert.Equal("Wed 2 Dec", missed.Find("button").GetAttribute("aria-label"));
        Assert.Equal("Wed 2 Dec", completed.Find("button").GetAttribute("aria-label"));
    }

    [Fact]
    public void Today_is_named_in_the_label()
    {
        var cut = RenderCell(DayState.TodayNotDone, canToggle: true, isToday: true);

        Assert.Equal("Wed 2 Dec, today", cut.Find("button").GetAttribute("aria-label"));
        Assert.Contains("today", cut.Find("button").ClassList);
    }

    [Fact]
    public void Tapping_an_editable_day_toggles_it()
    {
        var toggled = false;
        var cut = RenderCell(DayState.Missed, canToggle: true, onToggle: () => toggled = true);

        cut.Find("button").Click();

        Assert.True(toggled);
    }

    [Theory]
    [InlineData(DayState.Future, "Wed 2 Dec, upcoming")]
    [InlineData(DayState.BeforeCreation, "Wed 2 Dec, before this habit was created")]
    [InlineData(DayState.Completed, "Wed 2 Dec, done")]
    [InlineData(DayState.Missed, "Wed 2 Dec, missed")]
    [InlineData(DayState.Paused, "Wed 2 Dec, paused")]
    public void A_day_that_cannot_be_toggled_is_not_interactive_but_is_described(DayState state, string expectedText)
    {
        var cut = RenderCell(state, canToggle: false);

        Assert.Empty(cut.FindAll("button"));
        Assert.Equal(expectedText, cut.Find(".visually-hidden").TextContent);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Can_show_the_day_of_the_month_without_repeating_it_to_screen_readers(bool canToggle)
    {
        var cut = RenderCell(DayState.Missed, canToggle, showDayNumber: true);

        var number = cut.Find(".day-number");
        Assert.Equal("2", number.TextContent);
        Assert.Equal("true", number.GetAttribute("aria-hidden"));
    }

    [Fact]
    public void Hides_the_day_of_the_month_by_default()
    {
        var cut = RenderCell(DayState.Missed, canToggle: true);

        Assert.Empty(cut.FindAll(".day-number"));
    }

    [Fact]
    public void Each_state_has_its_own_visual_marker_not_just_a_colour()
    {
        var markers = Enum.GetValues<DayState>()
            .Select(state => RenderCell(state, canToggle: state is not (DayState.Future or DayState.BeforeCreation or DayState.Paused)))
            .Select(cut => cut.Find("[aria-hidden=true]").OuterHtml)
            .ToList();

        Assert.Equal(markers.Count, markers.Distinct().Count());
    }
}
