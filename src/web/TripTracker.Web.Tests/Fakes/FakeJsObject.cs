using Microsoft.JSInterop;

namespace TripTracker.Web.Tests.Fakes;

/// <summary>
/// Stands for the browser's JavaScript, a module in it or an object of a module: records the calls and answers each
/// with what was prepared for its name.
/// </summary>
internal sealed class FakeJsObject : IJSRuntime, IJSObjectReference
{
    public Dictionary<string, object> Returns { get; } = [];

    public Dictionary<string, Exception> Throws { get; } = [];

    public List<(string Identifier, object?[] Arguments)> Calls { get; } = [];

    public int Disposals { get; private set; }

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
    {
        Calls.Add((identifier, args ?? []));
        if (Throws.TryGetValue(identifier, out var exception))
        {
            return ValueTask.FromException<TValue>(exception);
        }

        return ValueTask.FromResult(Returns.TryGetValue(identifier, out var value) ? (TValue)value : default!);
    }

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
        InvokeAsync<TValue>(identifier, args);

    public ValueTask DisposeAsync()
    {
        Disposals++;
        return ValueTask.CompletedTask;
    }
}
