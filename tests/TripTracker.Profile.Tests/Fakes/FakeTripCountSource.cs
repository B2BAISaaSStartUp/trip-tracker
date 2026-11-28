using CSharpFunctionalExtensions;
using TripTracker.Profile.Contracts;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Profile.Tests.Fakes;

internal sealed class FakeTripCountSource : ITripCountSource
{
    private readonly FakeCurrentUser _currentUser;

    public FakeTripCountSource(FakeCurrentUser currentUser)
    {
        _currentUser = currentUser;
    }

    public Dictionary<Guid, long> Counts { get; } = [];

    public Error? Failure { get; set; }

    public Task<Result<long, Error>> CountOwnTripsAsync(CancellationToken ct)
    {
        Result<long, Error> result = Failure is not null ? Failure : Counts.GetValueOrDefault(_currentUser.UserId);
        return Task.FromResult(result);
    }
}
