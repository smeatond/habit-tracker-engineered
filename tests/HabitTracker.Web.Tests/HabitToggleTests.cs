using HabitTracker.Web.Components;

namespace HabitTracker.Web.Tests;

public class HabitToggleTests : BunitContext
{
    [Theory]
    [InlineData(false, "false")]
    [InlineData(true, "true")]
    public void It_is_a_button_that_exposes_its_state(bool isDone, string expected)
    {
        var cut = Render<HabitToggle>(ps => ps.Add(p => p.Name, "Read").Add(p => p.IsDone, isDone));

        var button = cut.Find("button");
        Assert.Equal("button", button.GetAttribute("type"));
        Assert.Equal(expected, button.GetAttribute("aria-pressed"));
        Assert.Contains("Read", button.TextContent);
    }

    [Fact]
    public void Completed_state_shows_a_tick_not_just_a_colour()
    {
        var done = Render<HabitToggle>(ps => ps.Add(p => p.Name, "Read").Add(p => p.IsDone, true));
        var notDone = Render<HabitToggle>(ps => ps.Add(p => p.Name, "Read").Add(p => p.IsDone, false));

        Assert.Single(done.FindAll(".check svg"));
        Assert.Empty(notDone.FindAll(".check svg"));
    }

    [Fact]
    public void Clicking_raises_toggle()
    {
        var toggled = false;
        var cut = Render<HabitToggle>(ps => ps.Add(p => p.Name, "Read").Add(p => p.OnToggle, () => toggled = true));

        cut.Find("button").Click();

        Assert.True(toggled);
    }

    [Fact]
    public void It_is_disabled_when_the_day_cannot_be_toggled()
    {
        var cut = Render<HabitToggle>(ps => ps.Add(p => p.Name, "Read").Add(p => p.IsEnabled, false));

        Assert.True(cut.Find("button").HasAttribute("disabled"));
    }

    [Fact]
    public void The_streak_describes_the_button_without_changing_its_name()
    {
        var cut = Render<HabitToggle>(ps => ps.Add(p => p.Name, "Read").Add(p => p.Streak, 4));

        var streak = cut.Find(".streak");
        Assert.Equal("4-day streak", streak.TextContent);
        Assert.Equal("true", streak.GetAttribute("aria-hidden"));
        Assert.Equal(streak.Id, cut.Find("button").GetAttribute("aria-describedby"));
    }

    [Fact]
    public void Without_a_streak_nothing_is_shown_or_described()
    {
        var cut = Render<HabitToggle>(ps => ps.Add(p => p.Name, "Read"));

        Assert.Empty(cut.FindAll(".streak"));
        Assert.False(cut.Find("button").HasAttribute("aria-describedby"));
    }
}
