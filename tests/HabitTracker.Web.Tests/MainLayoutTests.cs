using HabitTracker.Web.Layout;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace HabitTracker.Web.Tests;

public class MainLayoutTests : BunitContext
{
    private IRenderedComponent<MainLayout> RenderAt(string relativeUri)
    {
        var navigation = Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo(relativeUri);
        return Render<MainLayout>(p => p.Add(l => l.Body, (RenderFragment)(b => b.AddContent(0, "page"))));
    }

    [Fact]
    public void Links_to_today_and_this_week_in_a_labelled_nav()
    {
        var cut = RenderAt("");

        var nav = cut.Find("nav");
        Assert.Equal("Main", nav.GetAttribute("aria-label"));
        Assert.Equal(["Today", "Week"], nav.QuerySelectorAll("a").Select(a => a.TextContent));
        Assert.Equal(["./", "week"], nav.QuerySelectorAll("a").Select(a => a.GetAttribute("href")));
    }

    [Theory]
    [InlineData("", "Today")]
    [InlineData("week", "Week")]
    public void Marks_the_current_page_without_relying_on_colour(string relativeUri, string currentLink)
    {
        var cut = RenderAt(relativeUri);

        var current = Assert.Single(cut.FindAll("nav a[aria-current=page]"));
        Assert.Equal(currentLink, current.TextContent);
    }
}
