using CSharpFunctionalExtensions;
using TripTracker.Photos.Contracts;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Photos.Tests.Fakes;

/// <summary>Knows only the markers that a test adds, each on one trip; records what it was asked.</summary>
internal sealed class FakeMarkerCheck : IMarkerCheck
{
    private readonly HashSet<(Guid TripId, Guid MarkerId)> _known = [];

    public List<(Guid TripId, Guid MarkerId)> Calls { get; } = [];

    /// <summary>When set, every question fails with this error.</summary>
    public Error? Failure { get; set; }

    public void Add(Guid tripId, Guid markerId) => _known.Add((tripId, markerId));

    public Task<Result<bool, Error>> ExistsOnTripAsync(Guid tripId, Guid markerId, CancellationToken ct)
    {
        Calls.Add((tripId, markerId));

        if (Failure is { } failure)
        {
            return Task.FromResult(Result.Failure<bool, Error>(failure));
        }

        return Task.FromResult(Result.Success<bool, Error>(_known.Contains((tripId, markerId))));
    }
}
