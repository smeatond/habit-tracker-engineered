namespace HabitTracker.Web.Services;

/// <summary>A tap landed on a date that was no longer today (US-03 AC6).</summary>
public sealed record DateChangeNotice(DateOnly TappedDate, DateOnly NewToday, bool Saved);
