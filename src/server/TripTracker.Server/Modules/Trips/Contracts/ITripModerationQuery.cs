using CSharpFunctionalExtensions;
using TripTracker.SharedKernel.TripTracker.Core;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.SharedKernel.TripTracker.Trips;

namespace TripTracker.Trips.Contracts;

/// <summary>
/// Finding trips to moderate and counting trips, for the Administration module (FR-21). It only reads; changes go
/// through <see cref="ITripModeration"/>. The caller is responsible for checking the Admin role.
/// </summary>
public interface ITripModerationQuery
{
    /// <summary>
    /// Returns one page of the trips that moderation concerns, newest first: public trips, and hidden trips even if
    /// their owner has since made them private or shared them by link. Other trips are never listed. Fails with
    /// Validation when the query is out of range.
    /// </summary>
    Task<Result<PagedList<ModerationTripDto>, Error>> ListAsync(ListModerationTripsQuery query, CancellationToken ct);

    /// <summary>Counts all trips of all users, whatever their access level and whether or not they are hidden.</summary>
    Task<long> CountAllAsync(CancellationToken ct);
}
