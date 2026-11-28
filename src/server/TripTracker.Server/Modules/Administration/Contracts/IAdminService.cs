using CSharpFunctionalExtensions;
using TripTracker.SharedKernel.TripTracker.Administration;
using TripTracker.SharedKernel.TripTracker.Core;
using TripTracker.SharedKernel.TripTracker.Identity;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.SharedKernel.TripTracker.Trips;

namespace TripTracker.Administration.Contracts;

/// <summary>
/// The administrator's panel (FR-21): accounts, trip moderation and system totals. It does no role check: the
/// caller (the REST layer) must let only administrators in.
/// </summary>
public interface IAdminService
{
    /// <summary>
    /// Returns one page of accounts, newest first. A search text keeps the accounts whose e-mail or name contains
    /// it, ignoring letter case. Fails with Validation when the query is out of range.
    /// </summary>
    Task<Result<PagedList<UserDto>, Error>> ListUsersAsync(ListUsersQuery query, CancellationToken ct);

    /// <summary>
    /// Blocks an account and ends its sessions; the user's trips stay as they are. Fails with NotFound for an
    /// unknown account, and with Conflict for an administrator's account or when other requests keep changing the
    /// account. Blocking a blocked account succeeds.
    /// </summary>
    Task<UnitResult<Error>> BlockUserAsync(Guid userId, CancellationToken ct);

    /// <summary>
    /// Lets a blocked account sign in again. Fails with NotFound for an unknown account, and with Conflict when
    /// other requests keep changing the account. Unblocking an active account succeeds.
    /// </summary>
    Task<UnitResult<Error>> UnblockUserAsync(Guid userId, CancellationToken ct);

    /// <summary>
    /// Returns one page of the trips that moderation concerns, newest first: public trips, and hidden trips
    /// whatever their access level is now. Fails with Validation when the query is out of range.
    /// </summary>
    Task<Result<PagedList<ModerationTripDto>, Error>> ListTripsAsync(
        ListModerationTripsQuery query,
        CancellationToken ct);

    /// <summary>
    /// Hides a public trip from everyone except its owner. Fails with NotFound for an unknown or deleted trip, and
    /// with Conflict for a trip that is not public. Hiding a hidden public trip succeeds.
    /// </summary>
    Task<UnitResult<Error>> HideTripAsync(Guid tripId, CancellationToken ct);

    /// <summary>
    /// Makes a hidden trip visible again. Fails with NotFound for an unknown or deleted trip. Restoring a visible
    /// trip succeeds.
    /// </summary>
    Task<UnitResult<Error>> RestoreTripAsync(Guid tripId, CancellationToken ct);

    /// <summary>Counts users, trips and photo storage. Fails when the storage total cannot be read.</summary>
    Task<Result<SystemStatisticsDto, Error>> GetStatisticsAsync(CancellationToken ct);
}
