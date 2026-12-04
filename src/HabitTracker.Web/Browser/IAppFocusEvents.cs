namespace HabitTracker.Web.Browser;

/// <summary>Raised when the app becomes visible or focused again (ADR-0001).</summary>
public interface IAppFocusEvents
{
    event Action? FocusRegained;

    Task StartAsync();
}
