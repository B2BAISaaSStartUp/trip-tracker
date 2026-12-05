namespace TripTracker.Api.Tests.Support;

/// <summary>One list of calls shared by the fakes of a test, so that their order can be asserted.</summary>
internal sealed class CallLog
{
    private readonly List<(object Call, CancellationToken Token)> _calls = [];

    public IReadOnlyList<object> Calls => _calls.Select(c => c.Call).ToList();

    public IReadOnlyList<CancellationToken> Tokens => _calls.Select(c => c.Token).ToList();

    public void Add(object call, CancellationToken ct) => _calls.Add((call, ct));
}

/// <summary>A call of a module service.</summary>
internal sealed record ServiceCall(string Operation, Guid TripId, Guid? ItemId = null, object? Argument = null);
