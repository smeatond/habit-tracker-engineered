using System.Globalization;
using HabitTracker.Domain;
using HabitTracker.Tests;
using HabitTracker.Web.Browser;
using HabitTracker.Web.Components;
using HabitTracker.Web.Pages;
using HabitTracker.Web.Services;
using HabitTracker.Web.Storage;
using Microsoft.AspNetCore.Components;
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
        Services.AddSingleton<IModalDialog>(new FakeModalDialog());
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
    public void Each_habit_links_to_its_history_with_a_name_that_says_which_habit()
    {
        var cut = RenderWithHabits("Read");

        var link = cut.Find(".history-link");
        var habit = Services.GetRequiredService<HabitTrackerService>().Log.Habits[0];
        Assert.Equal($"habit/{habit.Id.Value}", link.GetAttribute("href"));
        Assert.Equal("History for Read", link.TextContent);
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

    private static void StartEditing(IRenderedComponent<Today> cut) =>
        cut.FindAll("button").Single(b => b.TextContent == "Edit").Click();

    private static void Delete(IRenderedComponent<Today> cut, string habitName)
    {
        cut.FindAll("button.delete").Single(b => b.TextContent.Trim() == $"Delete {habitName}").Click();
        cut.FindAll("dialog button").Single(b => b.TextContent == "Delete").Click();
    }

    private ElementReference FocusedElement() => (ElementReference)JSInterop.VerifyFocusAsyncInvoke().Arguments[0]!;

    // bUnit writes a ref's id only in the markup of the render that created the element, so call this straight after.
    private static string HabitsHeadingRefId(IRenderedComponent<Today> cut)
    {
        var id = cut.Find("#habits-heading").GetAttribute("blazor:elementReference");
        Assert.False(string.IsNullOrEmpty(id));
        return id;
    }

    [Fact]
    public void Delete_buttons_are_hidden_until_edit_is_chosen()
    {
        var cut = RenderWithHabits("Read", "Run");

        Assert.Empty(cut.FindAll("button.delete"));

        StartEditing(cut);

        Assert.Equal(2, cut.FindAll("button.delete").Count);
    }

    [Fact]
    public void Done_hides_the_delete_buttons_again()
    {
        var cut = RenderWithHabits("Read");
        StartEditing(cut);

        cut.FindAll("button").Single(b => b.TextContent == "Done").Click();

        Assert.Empty(cut.FindAll("button.delete"));
    }

    [Fact]
    public void Edit_is_not_offered_when_there_are_no_habits()
    {
        var cut = Render<Today>();

        Assert.DoesNotContain(cut.FindAll("button"), b => b.TextContent == "Edit");
    }

    [Fact]
    public void Habits_can_still_be_ticked_while_editing()
    {
        var cut = RenderWithHabits("Read");
        StartEditing(cut);

        Tap(cut, "Read");

        Assert.Equal("true", cut.Find(".habit-toggle").GetAttribute("aria-pressed"));
    }

    [Fact]
    public void Confirming_a_delete_removes_the_habit_and_updates_progress()
    {
        var cut = RenderWithHabits("Read", "Run");
        Tap(cut, "Read");
        StartEditing(cut);

        Delete(cut, "Read");

        Assert.Equal(["Run"], cut.FindAll(".habit-toggle .name").Select(n => n.TextContent));
        Assert.Contains("0 of 1 done", cut.Find(".progress").TextContent);
    }

    [Fact]
    public void A_confirmed_delete_is_announced_and_focus_moves_to_the_habits_heading()
    {
        var cut = RenderWithHabits("Run");
        var habitsHeading = HabitsHeadingRefId(cut);
        cut.Find("input").Input("Read");
        cut.Find("form").Submit();
        StartEditing(cut);

        Delete(cut, "Read");

        Assert.Equal("Deleted \u201cRead\u201d.", cut.Find(".delete-announcement[role=status]").TextContent);
        Assert.Equal(habitsHeading, FocusedElement().Id);
    }

    [Fact]
    public void Deleting_a_habit_with_the_same_name_again_is_announced_again()
    {
        // The in-memory store saves without yielding, like a session where storage is unavailable.
        var cut = RenderWithHabits("Read", "Run");
        StartEditing(cut);
        Delete(cut, "Read");
        cut.Find("input").Input("Read");
        cut.Find("form").Submit();
        var announcements = new List<string>();
        cut.OnMarkupUpdated += (_, _) => announcements.Add(cut.Find(".delete-announcement").TextContent);

        Delete(cut, "Read");

        // A live region only speaks when its text changes, so it must be emptied before the same message.
        Assert.Contains("", announcements);
        Assert.Equal("Deleted “Read”.", announcements[^1]);
    }

    [Fact]
    public void Cancelling_a_delete_changes_nothing()
    {
        var cut = RenderWithHabits("Read", "Run");
        StartEditing(cut);

        cut.FindAll("button.delete").Single(b => b.TextContent.Trim() == "Delete Read").Click();
        cut.FindAll("dialog button").Single(b => b.TextContent == "Cancel").Click();

        Assert.Equal(["Read", "Run"], cut.FindAll(".habit-toggle .name").Select(n => n.TextContent));
        Assert.Equal("", cut.Find(".delete-announcement").TextContent);
    }

    [Fact]
    public void Deleting_the_last_habit_shows_the_empty_state_and_focuses_the_page_heading()
    {
        var cut = RenderWithHabits("Read");
        var habitsHeading = HabitsHeadingRefId(cut);
        StartEditing(cut);

        Delete(cut, "Read");

        Assert.Single(cut.FindAll(".empty-state"));
        // One focus call, not to the removed habits heading: the only other target is the h1's @ref.
        Assert.NotEqual(habitsHeading, FocusedElement().Id);
    }

    [Fact]
    public void Edit_mode_ends_when_the_last_habit_is_deleted()
    {
        var cut = RenderWithHabits("Read");
        StartEditing(cut);
        Delete(cut, "Read");

        cut.Find("input").Input("Run");
        cut.Find("form").Submit();

        Assert.Empty(cut.FindAll("button.delete"));
        Assert.Single(cut.FindAll("button"), b => b.TextContent == "Edit");
    }

    [Fact]
    public void Each_habit_shows_its_current_streak_and_it_updates_when_tapped()
    {
        var cut = RenderWithHabits("Read");

        Assert.Equal("0-day streak", cut.Find(".habit-toggle .streak").TextContent);

        Tap(cut, "Read");

        Assert.Equal("1-day streak", cut.Find(".habit-toggle .streak").TextContent);
    }

    [Fact]
    public void A_habit_that_is_not_active_yet_shows_no_streak()
    {
        var cut = RenderWithHabits("Read");
        _time.SetMiddayOn(Thursday.AddDays(-1));

        _focusEvents.RaiseFocusRegained();

        cut.WaitForAssertion(() => Assert.True(cut.Find(".habit-toggle").HasAttribute("disabled")));
        Assert.Empty(cut.FindAll(".habit-toggle .streak"));
    }

    // ---- Pause and resume (US-11) ----

    private static AngleSharp.Dom.IElement PauseButton(IRenderedComponent<Today> cut, string habitName) =>
        cut.FindAll("button.pause-toggle").Single(b => b.TextContent.Trim().EndsWith($" {habitName}", StringComparison.Ordinal));

    [Fact]
    public void Pause_buttons_name_their_habit_and_are_shown_only_while_editing()
    {
        var cut = RenderWithHabits("Read", "Run");

        Assert.Empty(cut.FindAll("button.pause-toggle"));

        StartEditing(cut);

        Assert.Equal(["Pause Read", "Pause Run"], cut.FindAll("button.pause-toggle").Select(b => b.TextContent.Trim()));
        Assert.Equal(" Read", cut.Find("button.pause-toggle .visually-hidden").TextContent);
    }

    [Fact]
    public void Pausing_labels_the_habit_disables_its_toggle_keeps_its_streak_and_leaves_it_out_of_progress()
    {
        var cut = RenderWithHabits("Read", "Run");
        StartEditing(cut);

        PauseButton(cut, "Read").Click();

        var read = cut.FindAll(".habit-toggle").Single(b => b.TextContent.Contains("Read"));
        Assert.Equal("Paused", read.QuerySelector(".paused-label")!.TextContent);
        Assert.True(read.HasAttribute("disabled"));
        Assert.Equal("0-day streak", read.QuerySelector(".streak")!.TextContent);
        Assert.Contains("0 of 1 done", cut.Find(".progress").TextContent);
        Assert.Equal(["Read", "Run"], cut.FindAll(".habit-toggle .name").Select(n => n.TextContent));
    }

    [Fact]
    public void A_paused_habit_keeps_showing_the_streak_it_had_when_paused()
    {
        // ADR-0011: every started habit's row shows its streak; US-11 AC9 keeps it through a pause.
        var cut = RenderWithHabits("Read");
        Tap(cut, "Read");
        StartEditing(cut);

        PauseButton(cut, "Read").Click();
        _time.SetMiddayOn(Friday);
        _focusEvents.RaiseFocusRegained();

        var read = cut.Find(".habit-toggle");
        Assert.Equal("1-day streak", read.QuerySelector(".streak")!.TextContent);
        Assert.Equal(read.QuerySelector(".streak")!.Id, read.GetAttribute("aria-describedby"));
    }

    [Fact]
    public void Pausing_is_announced_and_the_same_button_then_offers_resume()
    {
        var cut = RenderWithHabits("Read");
        StartEditing(cut);

        PauseButton(cut, "Read").Click();

        Assert.Equal("Paused \u201cRead\u201d.", cut.Find(".pause-announcement[role=status]").TextContent);
        Assert.Equal("Resume Read", Assert.Single(cut.FindAll("button.pause-toggle")).TextContent.Trim());
        // Nothing moves focus: it stays on the button, which Blazor updates in place.
        Assert.DoesNotContain(JSInterop.Invocations, i => i.Identifier.Contains("focus", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Resuming_is_announced_and_the_habit_can_be_ticked_again()
    {
        var cut = RenderWithHabits("Read");
        StartEditing(cut);
        PauseButton(cut, "Read").Click();

        PauseButton(cut, "Read").Click();

        Assert.Equal("Resumed \u201cRead\u201d.", cut.Find(".pause-announcement").TextContent);
        Assert.Empty(cut.FindAll(".paused-label"));
        Tap(cut, "Read");
        Assert.Equal("true", cut.Find(".habit-toggle").GetAttribute("aria-pressed"));
    }

    [Fact]
    public void A_paused_habit_stays_paused_after_a_reload()
    {
        var cut = RenderWithHabits("Read");
        StartEditing(cut);
        PauseButton(cut, "Read").Click();

        var reloaded = Render<Today>();

        Assert.Single(reloaded.FindAll(".habit-toggle .paused-label"));
    }
}
