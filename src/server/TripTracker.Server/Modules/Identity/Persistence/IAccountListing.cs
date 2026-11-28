using TripTracker.Identity.Domain;
using TripTracker.SharedKernel.TripTracker.Core;

namespace TripTracker.Identity.Persistence;

/// <summary>Queries over all accounts.</summary>
internal interface IAccountListing
{
    /// <summary>
    /// Returns one page of accounts, newest first and then by id, so that the order never changes between pages.
    /// </summary>
    /// <param name="search">Text the e-mail or name must contain, ignoring letter case; <c>null</c> for no filter.</param>
    /// <param name="page">1-based page number.</param>
    /// <param name="pageSize">Items per page.</param>
    /// <param name="ct">Cancels the query.</param>
    Task<PagedList<AppUser>> ListAsync(string? search, int page, int pageSize, CancellationToken ct);

    Task<long> CountAsync(CancellationToken ct);
}
