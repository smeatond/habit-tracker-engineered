using HabitTracker.Web.Browser;
using Microsoft.AspNetCore.Components;

namespace HabitTracker.Web.Tests;

public sealed class FakeModalDialog : IModalDialog
{
    public int ShowCount { get; private set; }

    public bool Succeeds { get; set; } = true;

    public Task<bool> ShowModalAsync(ElementReference dialog)
    {
        ShowCount++;
        return Task.FromResult(Succeeds);
    }
}
