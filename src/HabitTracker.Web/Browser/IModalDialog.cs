using Microsoft.AspNetCore.Components;

namespace HabitTracker.Web.Browser;

/// <summary>Opens a <c>&lt;dialog&gt;</c> as a modal: focus stays inside and the rest of the page is inert (ADR-0008).</summary>
public interface IModalDialog
{
    /// <returns>False if the browser couldn't open it as a modal.</returns>
    Task<bool> ShowModalAsync(ElementReference dialog);
}
