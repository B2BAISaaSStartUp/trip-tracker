using Microsoft.EntityFrameworkCore;
using TripTracker.SharedKernel.TripTracker.Core;
using TripTracker.SharedKernel.TripTracker.Trips;
using TripTracker.Trips.Domain;

namespace TripTracker.Trips.Persistence;

/// <summary>EF Core implementation of <see cref="ITripModerationListing"/>.</summary>
internal sealed class TripModerationListing : ITripModerationListing
{
    private readonly TripsDbContext _db;

    public TripModerationListing(TripsDbContext db)
    {
        _db = db;
    }

    public async Task<PagedList<Trip>> ListAsync(bool? hidden, int page, int pageSize, CancellationToken ct)
    {
        var trips = _db.Trips.AsNoTracking();

        // Only a public trip can be hidden, but it stays hidden when its owner changes the access level afterwards.
        trips = hidden switch
        {
            true => trips.Where(t => t.IsHidden),
            false => trips.Where(t => !t.IsHidden && t.AccessLevel == TripAccessLevel.Public),
            null => trips.Where(t => t.IsHidden || t.AccessLevel == TripAccessLevel.Public),
        };

        var total = await trips.LongCountAsync(ct);
        var items = await trips
            .OrderByDescending(t => t.CreatedAt)
            .ThenBy(t => t.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return new PagedList<Trip>
        {
            Items = items,
            TotalCount = total,
            Page = page,
            PageSize = pageSize,
        };
    }

    public Task<long> CountAllAsync(CancellationToken ct) => _db.Trips.LongCountAsync(ct);
}
