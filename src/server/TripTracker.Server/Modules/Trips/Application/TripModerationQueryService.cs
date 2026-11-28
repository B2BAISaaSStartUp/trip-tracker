using CSharpFunctionalExtensions;
using TripTracker.SharedKernel.TripTracker.Core;
using TripTracker.SharedKernel.TripTracker.Core.Validation;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.SharedKernel.TripTracker.Trips;
using TripTracker.Trips.Contracts;
using TripTracker.Trips.Persistence;

namespace TripTracker.Trips.Application;

internal sealed class TripModerationQueryService : ITripModerationQuery
{
    private readonly ITripModerationListing _trips;

    public TripModerationQueryService(ITripModerationListing trips)
    {
        _trips = trips;
    }

    public async Task<Result<PagedList<ModerationTripDto>, Error>> ListAsync(
        ListModerationTripsQuery query,
        CancellationToken ct)
    {
        var validation = new ListModerationTripsQueryValidator().Validate(query);
        if (!validation.IsValid)
        {
            return validation.ToList().First();
        }

        var page = await _trips.ListAsync(query.Hidden, query.Page, query.PageSize, ct);

        return new PagedList<ModerationTripDto>
        {
            Items = page.Items.Select(t => t.ToModerationDto()).ToList(),
            TotalCount = page.TotalCount,
            Page = page.Page,
            PageSize = page.PageSize,
        };
    }

    public Task<long> CountAllAsync(CancellationToken ct) => _trips.CountAllAsync(ct);
}
