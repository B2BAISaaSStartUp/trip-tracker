using CSharpFunctionalExtensions;
using TripTracker.Profile.Contracts;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.SharedKernel.TripTracker.Trips;
using TripTracker.Trips.Contracts;

namespace TripTracker.Api.Adapters;

/// <summary>
/// Gives Profile the number of the signed-in user's trips (FR-05). It lives in the API project, which already knows
/// both modules, so Profile does not have to depend on Trips.
/// </summary>
public sealed class TripsTripCountSource : ITripCountSource
{
    private readonly ITripService _trips;

    public TripsTripCountSource(ITripService trips)
    {
        _trips = trips;
    }

    public async Task<Result<long, Error>> CountOwnTripsAsync(CancellationToken ct)
    {
        // The trip list reports the total number of the caller's trips; one item is the smallest page it allows.
        var page = await _trips.ListAsync(new ListTripsQuery { PageSize = 1 }, ct);
        return page.Map(p => p.TotalCount);
    }
}
