using CSharpFunctionalExtensions;
using TripTracker.SharedKernel.TripTracker.Core;
using TripTracker.SharedKernel.TripTracker.Identity;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Identity.Contracts;

/// <summary>
/// Finding and counting accounts for the Administration module (FR-21). It only reads; changes go through
/// <see cref="IUserManagement"/>. The caller is responsible for checking the Admin role.
/// </summary>
public interface IUserDirectory
{
    /// <summary>
    /// Returns one page of accounts, newest first. A search text keeps the accounts whose e-mail or name contains
    /// it, ignoring letter case. Fails with Validation when the query is out of range.
    /// </summary>
    Task<Result<PagedList<UserDto>, Error>> ListAsync(ListUsersQuery query, CancellationToken ct);

    /// <summary>Counts all accounts, including administrators and blocked accounts.</summary>
    Task<long> CountAsync(CancellationToken ct);
}
