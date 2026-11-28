namespace TripTracker.SharedKernel.TripTracker.Trips;

/// <summary>Filter and paging options for the administrator's list of trips to moderate (FR-21).</summary>
public sealed record ListModerationTripsQuery
{
    /// <summary>Page size used when none is given.</summary>
    public const int DefaultPageSize = 20;

    /// <summary>Largest page size accepted.</summary>
    public const int MaxPageSize = 100;

    /// <summary>
    /// Highest page number accepted. Up to it, the number of trips to skip fits in an <see cref="int"/> for every
    /// page size.
    /// </summary>
    public const int MaxPage = int.MaxValue / MaxPageSize;

    /// <summary>
    /// <c>true</c> for hidden trips only, <c>false</c> for visible public trips only, <c>null</c> for both.
    /// </summary>
    public bool? Hidden { get; init; }

    /// <summary>1-based page number, up to <see cref="MaxPage"/>.</summary>
    public int Page { get; init; } = 1;

    /// <summary>Items per page, 1 to <see cref="MaxPageSize"/>.</summary>
    public int PageSize { get; init; } = DefaultPageSize;
}
