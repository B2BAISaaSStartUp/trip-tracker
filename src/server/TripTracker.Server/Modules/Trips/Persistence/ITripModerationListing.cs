using TripTracker.SharedKernel.TripTracker.Core;
using TripTracker.Trips.Domain;

namespace TripTracker.Trips.Persistence;

/// <summary>Queries over the trips of all users.</summary>
internal interface ITripModerationListing
{
    /// <summary>
    /// Returns one page of public and hidden trips, newest first and then by id, so that the order never changes
    /// between pages.
    /// </summary>
    /// <param name="hidden">
    /// <c>true</c> for hidden trips only, <c>false</c> for visible public trips only, <c>null</c> for both.
    /// </param>
    /// <param name="page">1-based page number.</param>
    /// <param name="pageSize">Items per page.</param>
    /// <param name="ct">Cancels the query.</param>
    Task<PagedList<Trip>> ListAsync(bool? hidden, int page, int pageSize, CancellationToken ct);

    Task<long> CountAllAsync(CancellationToken ct);
}
