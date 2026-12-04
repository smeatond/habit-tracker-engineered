using HabitTracker.Web.Browser;

namespace HabitTracker.Web.Tests;

public sealed class FakeAppFocusEvents : IAppFocusEvents
{
    public event Action? FocusRegained;

    public bool Started { get; private set; }

    public Task StartAsync()
    {
        Started = true;
        return Task.CompletedTask;
    }

    public void RaiseFocusRegained() => FocusRegained?.Invoke();
}
