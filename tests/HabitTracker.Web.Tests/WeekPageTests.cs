using System.Globalization;
using HabitTracker.Domain;
using HabitTracker.Tests;
using HabitTracker.Web.Browser;
using HabitTracker.Web.Pages;
using HabitTracker.Web.Services;
using HabitTracker.Web.Storage;
using HabitTracker.Web.Components;
using Microsoft.Extensions.DependencyInjection;

namespace HabitTracker.Web.Tests;

/// <summary>US-06 (weekly progress) and US-07 (backfill).</summary>
public class WeekPageTests : BunitContext
{
    private static readonly DateOnly Monday = new(2026, 11, 30);
    private static readonly DateOnly Wednesday = new(2026, 12, 2);
    private static readonly DateOnly Thursday = new(2026, 12, 3);
    private static readonly DateOnly NextMonday = new(2026, 12, 7);

    private readonly TestTimeProvider _time = TestTimeProvider.AtMiddayOn(Thursday);
    private readonly InMemoryHabitStore _store = new();

    public WeekPageTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-GB");
        Services.AddSingleton<TimeProvider>(_time);
        Services.AddSingleton<IHabitStore>(_store);
        Services.AddSingleton<IAppFocusEvents>(new FakeAppFocusEvents());
        Services.AddSingleton<IFileDownload>(new FakeFileDownload());
        Services.AddSingleton<BackupDownloader>();
        Services.AddSingleton<HabitTrackerService>();
    }

    /// <summary>Stores habits as if added on <paramref name="createdOn"/>, then renders the page on Thursday.</summary>
    private async Task<IRenderedComponent<ThisWeek>> RenderWithHabitsCreatedOnAsync(DateOnly createdOn, params string[] names)
    {
        var log = HabitLog.Empty;
        foreach (var name in names)
        {
            log = log.AddHabit(name, createdOn).Log;
        }
        await _store.SaveAsync(log);
        return Render<ThisWeek>();
    }

    private static AngleSharp.Dom.IElement Row(IRenderedComponent<ThisWeek> cut, string habitName) =>
        cut.FindAll(".week-row").Single(r => r.QuerySelector(".habit-name")!.TextContent == habitName);

    private static AngleSharp.Dom.IElement Cell(IRenderedComponent<ThisWeek> cut, string habitName, string label) =>
        Row(cut, habitName).QuerySelectorAll("button").Single(b => b.GetAttribute("aria-label") == label);

    [Fact]
    public async Task Shows_seven_day_columns_from_monday_even_when_the_culture_starts_on_sunday()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
        var cut = await RenderWithHabitsCreatedOnAsync(Monday.AddDays(-10), "Read");

        var headers = cut.FindAll(".day-header");
        Assert.Equal(7, headers.Count);
        Assert.StartsWith("Mon", headers[0].TextContent.Trim());
        Assert.StartsWith("Sun", headers[6].TextContent.Trim());
    }

    [Fact]
    public async Task Highlights_today_in_the_column_headers()
    {
        var cut = await RenderWithHabitsCreatedOnAsync(Monday, "Read");

        var today = cut.Find(".day-header.today");
        Assert.Contains("Thu", today.TextContent);
        Assert.Contains("Today", today.TextContent);
    }

    [Fact]
    public async Task Shows_each_habit_as_a_row_of_seven_days_in_creation_order()
    {
        var cut = await RenderWithHabitsCreatedOnAsync(Monday, "Run", "Read");

        var rows = cut.FindAll(".week-row");
        Assert.Equal(["Run", "Read"], rows.Select(r => r.QuerySelector(".habit-name")!.TextContent));
        Assert.All(rows, r => Assert.Equal(7, r.QuerySelectorAll(".day-cell").Length));
    }

    [Fact]
    public async Task Each_row_names_the_habit_for_its_group_of_days()
    {
        var cut = await RenderWithHabitsCreatedOnAsync(Monday, "Read");

        var row = Row(cut, "Read");
        var nameId = row.QuerySelector(".habit-name")!.Id;
        Assert.Equal(nameId, row.QuerySelector("[role=group]")!.GetAttribute("aria-labelledby"));
    }

    [Fact]
    public async Task Each_habit_name_links_to_its_history()
    {
        var cut = await RenderWithHabitsCreatedOnAsync(Monday, "Read");

        var habit = (await _store.LoadAsync()).Log.Habits[0];
        Assert.Equal($"habit/{habit.Id.Value}", Row(cut, "Read").QuerySelector(".habit-name a")!.GetAttribute("href"));
    }

    [Fact]
    public async Task Each_habit_name_link_says_it_opens_history_without_renaming_the_row()
    {
        var cut = await RenderWithHabitsCreatedOnAsync(Monday, "Read", "Run");

        var descriptionId = Row(cut, "Read").QuerySelector(".habit-name a")!.GetAttribute("aria-describedby");
        Assert.Equal("Opens history", cut.Find($"#{descriptionId}").TextContent);
        Assert.Equal(descriptionId, Row(cut, "Run").QuerySelector(".habit-name a")!.GetAttribute("aria-describedby"));
        Assert.Equal("Read", Row(cut, "Read").QuerySelector(".habit-name")!.TextContent);
    }

    [Fact]
    public async Task Days_up_to_today_are_buttons_and_later_days_are_not()
    {
        var cut = await RenderWithHabitsCreatedOnAsync(Monday, "Read");

        var labels = Row(cut, "Read").QuerySelectorAll("button").Select(b => b.GetAttribute("aria-label"));
        Assert.Equal(["Mon 30 Nov", "Tue 1 Dec", "Wed 2 Dec", "Thu 3 Dec, today"], labels);
    }

    [Fact]
    public async Task Days_before_the_habit_was_created_are_not_buttons()
    {
        var cut = await RenderWithHabitsCreatedOnAsync(Wednesday, "Read");

        var labels = Row(cut, "Read").QuerySelectorAll("button").Select(b => b.GetAttribute("aria-label"));
        Assert.Equal(["Wed 2 Dec", "Thu 3 Dec, today"], labels);
    }

    [Fact]
    public async Task Shows_x_of_y_active_days_so_far_including_today()
    {
        var cut = await RenderWithHabitsCreatedOnAsync(Wednesday, "Read");

        Assert.Equal("0 of 2 days", Row(cut, "Read").QuerySelector(".row-progress")!.TextContent);
    }

    [Fact]
    public async Task Backfilling_a_missed_day_completes_it_and_updates_every_count()
    {
        var cut = await RenderWithHabitsCreatedOnAsync(Monday, "Read", "Run");

        Cell(cut, "Read", "Tue 1 Dec").Click();

        Assert.Equal("true", Cell(cut, "Read", "Tue 1 Dec").GetAttribute("aria-pressed"));
        Assert.Equal("1 of 4 days", Row(cut, "Read").QuerySelector(".row-progress")!.TextContent);
        Assert.Contains("13%", cut.Find(".week-overall").TextContent); // 1 of 8
        var saved = (await _store.LoadAsync()).Log;
        Assert.True(saved.IsCompleted(saved.Habits[0].Id, new DateOnly(2026, 12, 1)));
    }

    [Fact]
    public async Task Tapping_a_completed_day_uncompletes_it()
    {
        var cut = await RenderWithHabitsCreatedOnAsync(Monday, "Read");
        Cell(cut, "Read", "Tue 1 Dec").Click();

        Cell(cut, "Read", "Tue 1 Dec").Click();

        Assert.Equal("false", Cell(cut, "Read", "Tue 1 Dec").GetAttribute("aria-pressed"));
    }

    [Fact]
    public async Task The_overall_percentage_is_announced_politely()
    {
        var cut = await RenderWithHabitsCreatedOnAsync(Monday, "Read");

        var overall = cut.Find(".week-overall");
        Assert.Equal("status", overall.GetAttribute("role"));
        Assert.Contains("0%", overall.TextContent);
    }

    [Fact]
    public async Task The_overall_percentage_shows_a_dash_when_no_day_is_active_yet()
    {
        var cut = await RenderWithHabitsCreatedOnAsync(Thursday.AddDays(1), "Read");

        Assert.Contains("—", cut.Find(".week-overall").TextContent);
    }

    [Fact]
    public async Task A_tap_after_midnight_saves_the_tapped_day_and_explains_what_happened()
    {
        var cut = await RenderWithHabitsCreatedOnAsync(Monday, "Read");
        _time.SetMiddayOn(NextMonday);

        Cell(cut, "Read", "Wed 2 Dec").Click();

        Assert.Equal("Saved for Wed 2 Dec. It's now Mon 7 Dec.", cut.Find(".date-change p").TextContent);
        Assert.Contains("Mon", cut.Find(".day-header.today").TextContent);
        Assert.Contains("7", cut.Find(".day-header.today").TextContent);
    }

    [Fact]
    public async Task Dismissing_the_message_moves_focus_to_the_heading()
    {
        var cut = await RenderWithHabitsCreatedOnAsync(Monday, "Read");
        _time.SetMiddayOn(NextMonday);
        Cell(cut, "Read", "Wed 2 Dec").Click();

        cut.Find(".date-change button").Click();

        JSInterop.VerifyFocusAsyncInvoke();
    }

    [Fact]
    public void With_no_habits_points_to_the_today_page()
    {
        var cut = Render<ThisWeek>();

        Assert.Empty(cut.FindAll(".week-row"));
        Assert.Equal("./", cut.Find(".week-empty a").GetAttribute("href"));
    }

    [Fact]
    public void Shows_a_loading_message_until_the_habits_are_loaded()
    {
        var store = new FakeHabitStore();
        store.HoldNextLoad();
        Services.AddSingleton<IHabitStore>(store);

        var cut = Render<ThisWeek>();

        Assert.Single(cut.FindAll(".loading"));
        Assert.Empty(cut.FindAll(".week-empty"));
    }

    [Fact]
    public async Task Shows_storage_warnings()
    {
        var cut = await RenderWithHabitsCreatedOnAsync(Monday, "Read");

        Assert.Single(cut.FindComponents<StorageMessages>());
    }

    // ---- Paused habits (US-11) ----

    private async Task<IRenderedComponent<ThisWeek>> RenderWithReadPausedOnAsync(DateOnly pausedOn)
    {
        var log = HabitLog.Empty.AddHabit("Read", Monday.AddDays(-10)).Log;
        log = log.Pause(log.Habits[0].Id, pausedOn);
        await _store.SaveAsync(log);
        return Render<ThisWeek>();
    }

    [Fact]
    public async Task A_paused_habit_is_labelled_and_its_paused_days_are_shown_but_not_interactive()
    {
        var cut = await RenderWithReadPausedOnAsync(Wednesday);

        var row = Row(cut, "Read");
        Assert.Equal("Paused", row.QuerySelector(".paused-label")!.TextContent);
        Assert.Equal(["Mon 30 Nov", "Tue 1 Dec"], row.QuerySelectorAll("button").Select(b => b.GetAttribute("aria-label")));
        Assert.Contains(row.QuerySelectorAll(".visually-hidden"), d => d.TextContent == "Wed 2 Dec, paused");
        Assert.Contains(row.QuerySelectorAll(".visually-hidden"), d => d.TextContent == "Thu 3 Dec, today, paused");
    }

    [Fact]
    public async Task A_paused_habits_progress_leaves_out_its_paused_days()
    {
        var cut = await RenderWithReadPausedOnAsync(Wednesday);

        Assert.Equal("0 of 2 days", Row(cut, "Read").QuerySelector(".row-progress")!.TextContent);
    }

    [Fact]
    public async Task An_active_habit_has_no_paused_label()
    {
        var cut = await RenderWithHabitsCreatedOnAsync(Monday, "Read");

        Assert.Empty(cut.FindAll(".paused-label"));
    }
}
