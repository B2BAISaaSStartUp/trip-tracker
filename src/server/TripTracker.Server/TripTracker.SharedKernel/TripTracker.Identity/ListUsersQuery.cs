namespace TripTracker.SharedKernel.TripTracker.Identity;

/// <summary>Search and paging options for the administrator's list of accounts (FR-21).</summary>
public sealed record ListUsersQuery
{
    /// <summary>Page size used when none is given.</summary>
    public const int DefaultPageSize = 20;

    /// <summary>Largest page size accepted.</summary>
    public const int MaxPageSize = 100;

    /// <summary>
    /// Highest page number accepted. Up to it, the number of accounts to skip fits in an <see cref="int"/> for every
    /// page size.
    /// </summary>
    public const int MaxPage = int.MaxValue / MaxPageSize;

    /// <summary>Longest search text accepted: the length of the longest e-mail.</summary>
    public const int SearchMaxLength = 256;

    /// <summary>Case-insensitive text that the e-mail or the name must contain; empty means no filter.</summary>
    public string? Search { get; init; }

    /// <summary>1-based page number, up to <see cref="MaxPage"/>.</summary>
    public int Page { get; init; } = 1;

    /// <summary>Items per page, 1 to <see cref="MaxPageSize"/>.</summary>
    public int PageSize { get; init; } = DefaultPageSize;
}
