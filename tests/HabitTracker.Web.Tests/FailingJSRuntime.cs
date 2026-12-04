using Microsoft.JSInterop;

namespace HabitTracker.Web.Tests;

/// <summary>
/// Simulates JS failures that bUnit can't: calls returning an <see cref="IJSObjectReference"/> can't be set up to throw.
/// </summary>
public sealed class FailingJSRuntime(bool importSucceeds) : IJSRuntime
{
    public FailingModule Module { get; } = new();

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
        InvokeAsync<TValue>(identifier, CancellationToken.None, args);

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
        importSucceeds
            ? ValueTask.FromResult((TValue)(object)Module)
            : throw new JSException("Failed to fetch dynamically imported module");

    /// <summary>A loaded module whose functions all throw.</summary>
    public sealed class FailingModule : IJSObjectReference
    {
        public bool Disposed { get; private set; }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            throw new JSException($"{identifier} failed");

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
            throw new JSException($"{identifier} failed");

        public ValueTask DisposeAsync()
        {
            Disposed = true;
            return ValueTask.CompletedTask;
        }
    }
}
