using CSharpFunctionalExtensions;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.Trips.Contracts;

namespace TripTracker.Administration.Tests.Fakes;

/// <summary>Records what it was asked and answers what the test prepared.</summary>
internal sealed class FakeTripModeration : ITripModeration
{
    public UnitResult<Error> Answer { get; set; } = UnitResult.Success<Error>();

    public List<Guid> Hidden { get; } = [];

    public List<Guid> Restored { get; } = [];

    public Task<UnitResult<Error>> HideAsync(Guid tripId, CancellationToken ct)
    {
        Hidden.Add(tripId);
        return Task.FromResult(Answer);
    }

    public Task<UnitResult<Error>> RestoreAsync(Guid tripId, CancellationToken ct)
    {
        Restored.Add(tripId);
        return Task.FromResult(Answer);
    }
}
