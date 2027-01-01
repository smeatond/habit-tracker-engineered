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

/// <summary>US-08 (history).</summary>
public class HistoryPageTests : BunitContext
{
    private static readonly DateOnly Thursday3Dec = new(2026, 12, 3);
    private static readonly DateOnly Friday20Nov = new(2026, 11, 20);

    private readonly TestTimeProvider _time = TestTimeProvider.AtMiddayOn(Thursday3Dec);
    private readonly FakeAppFocusEvents _focusEvents = new();
    private readonly InMemoryHabitStore _store = new();

    public HistoryPageTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-GB");
        Services.AddSingleton<TimeProvider>(_time);
        Services.AddSingleton<IHabitStore>(_store);
        Services.AddSingleton<IAppFocusEvents>(_focusEvents);
        Services.AddSingleton<IFileDownload>(new FakeFileDownload());
        Services.AddSingleton<BackupDownloader>();
        Services.AddSingleton<HabitTrackerService>();
    }

    /// <summary>Stores "Read", created on <paramref name="createdOn"/> with the given days done, and opens its history.</summary>
    private async Task<IRenderedComponent<HabitHistory>> RenderHistoryAsync(DateOnly createdOn, params DateOnly[] completedDays)
    {
        var log = HabitLog.Empty.AddHabit("Read", createdOn).Log;
        var habit = log.Habits[0];
        foreach (var day in completedDays)
        {
            log = log.Toggle(habit.Id, day, day).Log;
        }
        await _store.SaveAsync(log);
        return Render<HabitHistory>(p => p.Add(c => c.Id, habit.Id.Value));
    }

    private static string MonthHeading(IRenderedComponent<HabitHistory> cut) => cut.Find("#month-heading").TextContent;

    private static AngleSharp.Dom.IElement Step(IRenderedComponent<HabitHistory> cut, string label) =>
        cut.Find($".month-step[aria-label='{label}']");

    private static AngleSharp.Dom.IElement Cell(IRenderedComponent<HabitHistory> cut, string label) =>
        cut.FindAll(".calendar button").Single(b => b.GetAttribute("aria-label") == label);

    private static IReadOnlyList<string> ButtonLabels(IRenderedComponent<HabitHistory> cut) =>
        cut.FindAll(".calendar button").Select(b => b.GetAttribute("aria-label")!).ToList();

    [Fact]
    public async Task Opens_on_the_current_month_with_every_day_in_it()
    {
        var cut = await RenderHistoryAsync(Friday20Nov);

        Assert.Equal("Read", cut.Find("h1").TextContent);
        Assert.Equal("December 2026", MonthHeading(cut));
        Assert.Equal(31, cut.FindAll(".calendar .day-cell").Count);
    }

    [Fact]
    public async Task Weeks_start_on_monday_even_when_the_culture_starts_on_sunday()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
        var cut = await RenderHistoryAsync(Friday20Nov);

        var headers = cut.FindAll(".day-headers span").Select(h => h.TextContent).ToList();
        Assert.Equal("Mon", headers[0]);
        Assert.Equal("Sun", headers[6]);
        // 1 December 2026 is a Tuesday, so one blank comes before it.
        Assert.Single(cut.FindAll(".calendar .blank"));
    }

    [Fact]
    public async Task Each_day_shows_its_state_as_in_the_week_view()
    {
        var cut = await RenderHistoryAsync(new DateOnly(2026, 12, 2), new DateOnly(2026, 12, 2));

        var cells = cut.FindComponents<DayCell>().ToDictionary(c => c.Instance.Day.Day, c => c.Instance.State);
        Assert.Equal(DayState.BeforeCreation, cells[1]);
        Assert.Equal(DayState.Completed, cells[2]);
        Assert.Equal(DayState.TodayNotDone, cells[3]);
        Assert.Equal(DayState.Future, cells[4]);
        Assert.Single(cut.FindAll(".calendar .day-cell.today"));
        Assert.Single(cut.FindComponents<DayStateLegend>());
    }

    [Fact]
    public async Task Shows_x_of_y_days_completed_including_today()
    {
        var cut = await RenderHistoryAsync(Friday20Nov, new DateOnly(2026, 12, 1));

        Assert.Equal("1 of 3 days completed", cut.Find(".month-progress").TextContent);
    }

    [Fact]
    public async Task A_month_with_one_active_day_is_singular()
    {
        var cut = await RenderHistoryAsync(Thursday3Dec);

        Assert.Equal("0 of 1 day completed", cut.Find(".month-progress").TextContent);
    }

    [Fact]
    public async Task Can_go_back_to_the_creation_month_and_no_further()
    {
        var cut = await RenderHistoryAsync(Friday20Nov, Friday20Nov);

        Step(cut, "Previous month").Click();

        Assert.Equal("November 2026", MonthHeading(cut));
        Assert.Equal("1 of 11 days completed", cut.Find(".month-progress").TextContent);
        Assert.Equal("true", Step(cut, "Previous month").GetAttribute("aria-disabled"));

        Step(cut, "Previous month").Click();

        Assert.Equal("November 2026", MonthHeading(cut));
    }

    [Fact]
    public async Task Can_go_forward_up_to_the_current_month_and_no_further()
    {
        var cut = await RenderHistoryAsync(new DateOnly(2026, 10, 5));
        Step(cut, "Previous month").Click();
        Step(cut, "Previous month").Click();

        Step(cut, "Next month").Click();
        Step(cut, "Next month").Click();

        Assert.Equal("December 2026", MonthHeading(cut));
        Assert.Equal("true", Step(cut, "Next month").GetAttribute("aria-disabled"));

        Step(cut, "Next month").Click();

        Assert.Equal("December 2026", MonthHeading(cut));
    }

    [Fact]
    public async Task A_habit_created_this_month_cannot_step_either_way()
    {
        var cut = await RenderHistoryAsync(Thursday3Dec);

        Assert.Equal("true", Step(cut, "Previous month").GetAttribute("aria-disabled"));
        Assert.Equal("true", Step(cut, "Next month").GetAttribute("aria-disabled"));
    }

    [Fact]
    public async Task The_month_change_is_announced_politely()
    {
        var cut = await RenderHistoryAsync(Friday20Nov);

        Assert.Equal("polite", cut.Find("#month-heading").GetAttribute("aria-live"));
        Assert.Equal("month-heading", cut.Find(".calendar").GetAttribute("aria-labelledby"));
    }

    [Fact]
    public async Task Days_in_the_editable_window_from_last_month_can_be_backfilled()
    {
        var cut = await RenderHistoryAsync(Friday20Nov);
        Step(cut, "Previous month").Click();

        // Today is Thu 3 Dec, so the editable window starts on Thu 26 Nov.
        Assert.Equal(["Thu 26 Nov", "Fri 27 Nov", "Sat 28 Nov", "Sun 29 Nov", "Mon 30 Nov"], ButtonLabels(cut));

        Cell(cut, "Fri 27 Nov").Click();

        Assert.Equal("true", Cell(cut, "Fri 27 Nov").GetAttribute("aria-pressed"));
        Assert.Equal("1 of 11 days completed", cut.Find(".month-progress").TextContent);
        var saved = (await _store.LoadAsync()).Log;
        Assert.True(saved.IsCompleted(saved.Habits[0].Id, new DateOnly(2026, 11, 27)));
    }

    [Fact]
    public async Task Days_outside_the_editable_window_are_not_interactive()
    {
        var cut = await RenderHistoryAsync(Friday20Nov, Friday20Nov);
        Step(cut, "Previous month").Click();

        var friday20 = cut.FindComponents<DayCell>().Single(c => c.Instance.Day == Friday20Nov);
        Assert.Empty(friday20.FindAll("button"));
        Assert.Equal("Fri 20 Nov, done", friday20.Find(".visually-hidden").TextContent);
    }

    [Fact]
    public async Task A_tap_after_midnight_saves_the_tapped_day_and_explains_what_happened()
    {
        var cut = await RenderHistoryAsync(Friday20Nov);
        _time.SetMiddayOn(new DateOnly(2026, 12, 7));

        Cell(cut, "Wed 2 Dec").Click();

        Assert.Equal("Saved for Wed 2 Dec. It's now Mon 7 Dec.", cut.Find(".date-change p").TextContent);
        Assert.Contains("Mon 7 Dec, today", ButtonLabels(cut));
    }

    [Fact]
    public async Task Follows_today_into_a_new_month_unless_another_month_was_chosen()
    {
        var cut = await RenderHistoryAsync(Friday20Nov);
        _time.SetMiddayOn(new DateOnly(2027, 1, 1));

        _focusEvents.RaiseFocusRegained();

        Assert.Equal("January 2027", MonthHeading(cut));

        Step(cut, "Previous month").Click();
        _time.SetMiddayOn(new DateOnly(2027, 2, 1));
        _focusEvents.RaiseFocusRegained();

        Assert.Equal("December 2026", MonthHeading(cut));
    }

    [Fact]
    public async Task Stepping_back_to_the_current_month_follows_today_again()
    {
        var cut = await RenderHistoryAsync(Friday20Nov);
        Step(cut, "Previous month").Click();
        Step(cut, "Next month").Click();

        _time.SetMiddayOn(new DateOnly(2027, 1, 1));
        _focusEvents.RaiseFocusRegained();

        Assert.Equal("January 2027", MonthHeading(cut));
    }

    [Fact]
    public async Task An_unknown_habit_says_it_was_not_found()
    {
        await _store.SaveAsync(HabitLog.Empty.AddHabit("Read", Friday20Nov).Log);

        var cut = Render<HabitHistory>(p => p.Add(c => c.Id, Guid.NewGuid()));

        Assert.Equal("Habit not found", cut.Find("h1").TextContent);
        Assert.Equal("./", cut.Find("a").GetAttribute("href"));
        Assert.Empty(cut.FindAll(".calendar"));
    }

    [Fact]
    public void Shows_a_loading_message_until_the_habits_are_loaded()
    {
        var store = new FakeHabitStore();
        store.HoldNextLoad();
        Services.AddSingleton<IHabitStore>(store);

        var cut = Render<HabitHistory>(p => p.Add(c => c.Id, Guid.NewGuid()));

        Assert.Single(cut.FindAll(".loading"));
        Assert.Empty(cut.FindAll(".calendar"));
    }

    [Fact]
    public async Task Shows_storage_warnings()
    {
        var cut = await RenderHistoryAsync(Friday20Nov);

        Assert.Single(cut.FindComponents<StorageMessages>());
    }

    private static string Stat(IRenderedComponent<HabitHistory> cut, string name) =>
        cut.FindAll(".stats dl > div").Single(d => d.QuerySelector("dt")!.TextContent == name).QuerySelector("dd")!.TextContent;

    [Fact]
    public async Task Shows_the_habits_statistics()
    {
        var cut = await RenderHistoryAsync(Friday20Nov, new DateOnly(2026, 11, 20), new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 2));

        // 20 Nov to 2 Dec is 13 days before today; today isn't done, so it doesn't count yet.
        Assert.Equal("2 days", Stat(cut, "Current streak"));
        Assert.Equal("2 days", Stat(cut, "Longest streak"));
        Assert.Equal("23%", Stat(cut, "Completion rate"));
        Assert.Equal("3", Stat(cut, "Total completions"));
    }

    [Fact]
    public async Task Statistics_update_immediately_after_a_toggle()
    {
        var cut = await RenderHistoryAsync(Friday20Nov, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 2));

        Cell(cut, "Thu 3 Dec, today").Click();

        Assert.Equal("3 days", Stat(cut, "Current streak"));
        Assert.Equal("3 days", Stat(cut, "Longest streak"));
        Assert.Equal("21%", Stat(cut, "Completion rate"));
        Assert.Equal("3", Stat(cut, "Total completions"));
    }

    [Fact]
    public async Task A_single_day_streak_is_singular()
    {
        var cut = await RenderHistoryAsync(Friday20Nov, new DateOnly(2026, 12, 2));

        Assert.Equal("1 day", Stat(cut, "Current streak"));
    }

    [Fact]
    public async Task A_habit_created_today_and_not_done_shows_a_dash_for_its_rate()
    {
        var cut = await RenderHistoryAsync(Thursday3Dec);

        var rate = cut.FindAll(".stats dd")[2];
        Assert.Equal("—", rate.QuerySelector("[aria-hidden='true']")!.TextContent);
        Assert.Equal("no days to count yet", rate.QuerySelector(".visually-hidden")!.TextContent);
        Assert.Equal("0 days", Stat(cut, "Current streak"));
        Assert.Equal("0", Stat(cut, "Total completions"));
    }

    // ---- Paused habits (US-11) ----

    [Fact]
    public async Task A_paused_habit_is_labelled_and_its_paused_days_are_described()
    {
        var log = HabitLog.Empty.AddHabit("Read", Friday20Nov).Log;
        log = log.Pause(log.Habits[0].Id, new DateOnly(2026, 12, 2));
        await _store.SaveAsync(log);

        var cut = Render<HabitHistory>(p => p.Add(c => c.Id, log.Habits[0].Id.Value));

        Assert.Equal("Paused", cut.Find(".history-header .paused-label").TextContent);
        Assert.Equal(["Tue 1 Dec"], ButtonLabels(cut));
        Assert.Contains(cut.FindAll(".calendar .visually-hidden"), d => d.TextContent == "Wed 2 Dec, paused");
        Assert.Equal("0 of 1 day completed", cut.Find(".month-progress").TextContent);
    }

    [Fact]
    public async Task An_active_habit_has_no_paused_label()
    {
        var cut = await RenderHistoryAsync(Friday20Nov);

        Assert.Empty(cut.FindAll(".paused-label"));
    }
}
