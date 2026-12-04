using System.Globalization;
using HabitTracker.Domain;
using HabitTracker.Tests;
using HabitTracker.Web.Browser;
using HabitTracker.Web.Components;
using HabitTracker.Web.Pages;
using HabitTracker.Web.Services;
using HabitTracker.Web.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace HabitTracker.Web.Tests;

public class TodayPageTests : BunitContext
{
    private static readonly DateOnly Thursday = new(2026, 12, 3);
    private static readonly DateOnly Friday = new(2026, 12, 4);

    private readonly TestTimeProvider _time = TestTimeProvider.AtMiddayOn(Thursday);
    private readonly FakeAppFocusEvents _focusEvents = new();

    public TodayPageTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
        Services.AddSingleton<TimeProvider>(_time);
        Services.AddSingleton<IHabitStore, InMemoryHabitStore>();
        Services.AddSingleton<IAppFocusEvents>(_focusEvents);
        Services.AddSingleton<IFileDownload>(new FakeFileDownload());
        Services.AddSingleton<BackupDownloader>();
        Services.AddSingleton<HabitTrackerService>();
    }

    private FakeHabitStore UseFakeStore()
    {
        var store = new FakeHabitStore();
        Services.AddSingleton<IHabitStore>(store);
        return store;
    }

    private IRenderedComponent<Today> RenderWithHabits(params string[] names)
    {
        var cut = Render<Today>();
        foreach (var name in names)
        {
            cut.Find("input").Input(name);
            cut.Find("form").Submit();
        }
        return cut;
    }

    private static void Tap(IRenderedComponent<Today> cut, string habitName) =>
        cut.FindAll(".habit-toggle").Single(b => b.TextContent.Contains(habitName)).Click();

    [Fact]
    public void Shows_todays_date_in_the_browser_culture()
    {
        var cut = Render<Today>();

        var time = cut.Find("time");
        Assert.Equal("Thursday, December 3, 2026", time.TextContent);
        Assert.Equal("2026-12-03", time.GetAttribute("datetime"));
    }

    [Fact]
    public void With_no_habits_shows_the_empty_state_and_a_visible_unfocused_input()
    {
        var cut = Render<Today>();

        Assert.Single(cut.FindAll(".empty-state"));
        Assert.False(cut.Find("input").HasAttribute("autofocus"));
        Assert.Empty(cut.FindAll(".progress"));
    }

    [Fact]
    public void Adding_a_habit_lists_it_and_hides_the_empty_state()
    {
        var cut = RenderWithHabits("Read 10 pages");

        Assert.Empty(cut.FindAll(".empty-state"));
        Assert.Equal("Read 10 pages", cut.Find(".habit-toggle .name").TextContent);
    }

    [Fact]
    public void Habits_are_listed_in_creation_order()
    {
        var cut = RenderWithHabits("Run", "Read", "Meditate");

        Assert.Equal(["Run", "Read", "Meditate"], cut.FindAll(".habit-toggle .name").Select(e => e.TextContent));
    }

    [Fact]
    public void Shows_how_many_habits_are_done_today()
    {
        var cut = RenderWithHabits("A", "B", "C", "D", "E");

        Tap(cut, "A");
        Tap(cut, "B");
        Tap(cut, "C");

        Assert.Equal("3 of 5 done", cut.Find(".progress").TextContent);
        Assert.Equal("status", cut.Find(".progress").GetAttribute("role"));
    }

    [Fact]
    public void Tapping_a_habit_twice_completes_then_uncompletes_it()
    {
        var cut = RenderWithHabits("Read");

        Tap(cut, "Read");
        Assert.Equal("true", cut.Find(".habit-toggle").GetAttribute("aria-pressed"));

        Tap(cut, "Read");
        Assert.Equal("false", cut.Find(".habit-toggle").GetAttribute("aria-pressed"));
    }

    [Fact]
    public void Regaining_focus_after_midnight_shows_the_new_date()
    {
        var cut = Render<Today>();
        _time.SetMiddayOn(Friday);

        _focusEvents.RaiseFocusRegained();

        cut.WaitForAssertion(() => Assert.Equal("Friday, December 4, 2026", cut.Find("time").TextContent));
    }

    [Fact]
    public void A_tap_after_midnight_saves_for_the_shown_date_and_explains_what_happened()
    {
        var cut = RenderWithHabits("Read");
        _time.SetMiddayOn(Friday);

        Tap(cut, "Read");

        Assert.Equal("Saved for Thu 3 Dec. It's now Fri 4 Dec.", cut.Find(".date-change p").TextContent);
        Assert.Equal("Friday, December 4, 2026", cut.Find("time").TextContent);
        Assert.Equal("false", cut.Find(".habit-toggle").GetAttribute("aria-pressed"));
    }

    [Fact]
    public void A_tap_too_far_after_the_shown_date_explains_it_was_not_saved()
    {
        var cut = RenderWithHabits("Read");
        _time.SetMiddayOn(Thursday.AddDays(HabitLog.EditableWindowDays + 1));

        Tap(cut, "Read");

        Assert.Equal("Not saved: Thu 3 Dec can no longer be changed. It's now Fri 11 Dec.", cut.Find(".date-change p").TextContent);
    }

    [Fact]
    public void The_date_change_message_can_be_dismissed()
    {
        var cut = RenderWithHabits("Read");
        _time.SetMiddayOn(Friday);
        Tap(cut, "Read");

        cut.Find(".date-change button").Click();

        Assert.Empty(cut.FindAll(".date-change"));
        Assert.Single(cut.FindAll(".date-change-region[role=status]"));
    }

    [Fact]
    public void Dismissing_the_message_moves_focus_to_the_heading()
    {
        var cut = RenderWithHabits("Read");
        _time.SetMiddayOn(Friday);
        Tap(cut, "Read");

        cut.Find(".date-change button").Click();

        // Dismiss is the page's only focus call, and its target is the h1's @ref.
        JSInterop.VerifyFocusAsyncInvoke();
    }

    [Fact]
    public void Progress_does_not_count_a_habit_that_is_not_active_yet()
    {
        var cut = RenderWithHabits("Read");
        _time.SetMiddayOn(Thursday.AddDays(-1));

        _focusEvents.RaiseFocusRegained();

        cut.WaitForAssertion(() => Assert.Equal("0 of 0 done", cut.Find(".progress").TextContent));
    }

    [Fact]
    public void Shows_a_loading_message_and_no_form_or_empty_state_until_the_habits_are_loaded()
    {
        var load = UseFakeStore().HoldNextLoad();

        var cut = Render<Today>();
        var loadingShown = cut.FindAll(".loading").Count == 1;
        var formShownWhileLoading = cut.FindAll("form").Count > 0;
        var emptyStateShownWhileLoading = cut.FindAll(".empty-state").Count > 0;
        load.SetResult(new LoadResult(LoadStatus.Loaded, HabitLog.Empty.AddHabit("Read", Thursday).Log, []));

        Assert.True(loadingShown);
        Assert.False(formShownWhileLoading);
        Assert.False(emptyStateShownWhileLoading);
        cut.WaitForAssertion(() => Assert.Equal("Read", cut.Find(".habit-toggle .name").TextContent));
        Assert.Empty(cut.FindAll(".loading"));
        Assert.Single(cut.FindAll("form"));
    }

    [Fact]
    public void A_save_that_fails_shows_the_warning_and_keeps_the_habit()
    {
        UseFakeStore().SavesSucceed = false;

        var cut = RenderWithHabits("Read");

        Assert.Equal("Read", cut.Find(".habit-toggle .name").TextContent);
        Assert.Contains("Changes won't be saved.", cut.Find(".storage-warning").TextContent);
    }

    [Fact]
    public void A_corrupt_load_shows_the_backup_message_and_the_empty_state()
    {
        UseFakeStore().LoadResult = new LoadResult(
            LoadStatus.Corrupt, HabitLog.Empty, [new StoredBackup(LocalStorageHabitStore.BackupKeyPrefix + "1", "{")]);

        var cut = Render<Today>();

        Assert.Single(cut.FindAll(".storage-backup"));
        Assert.Single(cut.FindAll(".empty-state"));
    }

    [Fact]
    public void The_first_habit_added_keeps_the_same_form_so_keyboard_focus_is_not_lost()
    {
        var cut = Render<Today>();
        var formBefore = cut.FindComponent<AddHabitForm>().Instance;

        cut.Find("input").Input("Read");
        cut.Find("form").Submit();

        Assert.Same(formBefore, cut.FindComponent<AddHabitForm>().Instance);
    }
}
