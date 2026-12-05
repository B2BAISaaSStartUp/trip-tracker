using CSharpFunctionalExtensions;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.Trips.Contracts;

namespace TripTracker.Api.Tests.Support;

/// <summary>Writes each request into the log and allows it, unless <see cref="Refusal"/> is set.</summary>
internal sealed class FakeTripAccess : ITripAccess
{
    private readonly CallLog _log;

    public FakeTripAccess(CallLog log)
    {
        _log = log;
    }

    public Error? Refusal { get; set; }

    /// <summary>The answer is given only once this task completes.</summary>
    public Task Decision { get; set; } = Task.CompletedTask;

    public async Task<UnitResult<Error>> CheckAsync(TripAccessRequest request, CancellationToken ct)
    {
        _log.Add(request, ct);
        await Decision;
        return Refusal is { } error ? UnitResult.Failure(error) : UnitResult.Success<Error>();
    }
}
