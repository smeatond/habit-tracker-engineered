using HabitTracker.Web.Storage;
using Microsoft.JSInterop;

namespace HabitTracker.Web.Tests;

/// <summary>
/// An in-memory localStorage behind the <c>storage.js</c> module (ADR-0007), with switches to make each kind of call fail.
/// Hand-written because bUnit can't make a module import fail, and its setups can't share stored state between calls.
/// </summary>
public sealed class FakeBrowserStorage : IJSRuntime
{
    private readonly Module _module;

    public FakeBrowserStorage() => _module = new Module(this);

    public Dictionary<string, string> Items { get; } = [];

    /// <summary>Every key written, in order, including failed attempts.</summary>
    public List<string> WriteAttempts { get; } = [];

    public bool ImportFails { get; set; }

    public bool ReadsFail { get; set; }

    /// <summary>Writes to matching keys throw, like a full quota.</summary>
    public Predicate<string> WritesFailFor { get; set; } = _ => false;

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
        InvokeAsync<TValue>(identifier, CancellationToken.None, args);

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
    {
        if (identifier != "import" || args?[0] as string != LocalStorageHabitStore.ModulePath)
        {
            throw new InvalidOperationException($"Unexpected call: {identifier}");
        }
        if (ImportFails)
        {
            throw new JSException("Failed to fetch dynamically imported module");
        }
        return ValueTask.FromResult((TValue)(object)_module);
    }

    private sealed class Module(FakeBrowserStorage storage) : IJSObjectReference
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            InvokeAsync<TValue>(identifier, CancellationToken.None, args);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            var key = (string)args![0]!;
            object? result = identifier switch
            {
                "getItem" => Read(() => storage.Items.GetValueOrDefault(key)),
                "keysStartingWith" => Read(() => storage.Items.Keys.Where(k => k.StartsWith(key, StringComparison.Ordinal)).ToArray()),
                "setItem" => Write(key, (string)args[1]!),
                _ => throw new InvalidOperationException($"Unexpected module call: {identifier}"),
            };
            return ValueTask.FromResult((TValue)result!);
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        private T Read<T>(Func<T> read) =>
            storage.ReadsFail ? throw new JSException("SecurityError: The operation is insecure.") : read();

        private object? Write(string key, string value)
        {
            storage.WriteAttempts.Add(key);
            if (storage.WritesFailFor(key))
            {
                throw new JSException("QuotaExceededError: The quota has been exceeded.");
            }
            storage.Items[key] = value;
            return null;
        }
    }
}
