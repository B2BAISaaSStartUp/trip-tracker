using CSharpFunctionalExtensions;
using TripTracker.SharedKernel.TripTracker.Core;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.SharedKernel.TripTracker.Trips;
using TripTracker.Trips.Contracts;

namespace TripTracker.Administration.Tests.Fakes;

/// <summary>Records what it was asked and answers what the test prepared.</summary>
internal sealed class FakeTripModerationQuery : ITripModerationQuery
{
    public Result<PagedList<ModerationTripDto>, Error> Page { get; set; } = new PagedList<ModerationTripDto>();

    public long Count { get; set; }

    public List<ListModerationTripsQuery> Queries { get; } = [];

    public int CountCalls { get; private set; }

    public Task<Result<PagedList<ModerationTripDto>, Error>> ListAsync(
        ListModerationTripsQuery query,
        CancellationToken ct)
    {
        Queries.Add(query);
        return Task.FromResult(Page);
    }

    public Task<long> CountAllAsync(CancellationToken ct)
    {
        CountCalls++;
        return Task.FromResult(Count);
    }
}
