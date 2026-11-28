using CSharpFunctionalExtensions;
using TripTracker.Administration.Contracts;
using TripTracker.Identity.Contracts;
using TripTracker.SharedKernel.TripTracker.Administration;
using TripTracker.SharedKernel.TripTracker.Core;
using TripTracker.SharedKernel.TripTracker.Identity;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.SharedKernel.TripTracker.Trips;
using TripTracker.Trips.Contracts;

namespace TripTracker.Administration.Application;

/// <summary>
/// Brings together what Identity, Trips and the storage source offer to administrators. The rules for accounts,
/// trips and paging belong to the modules that own the data, so their results are passed on unchanged.
/// </summary>
internal sealed class AdminService : IAdminService
{
    private readonly IUserDirectory _users;
    private readonly IUserManagement _accounts;
    private readonly ITripModerationQuery _trips;
    private readonly ITripModeration _moderation;
    private readonly IStorageStatisticsSource _storage;

    public AdminService(
        IUserDirectory users,
        IUserManagement accounts,
        ITripModerationQuery trips,
        ITripModeration moderation,
        IStorageStatisticsSource storage)
    {
        _users = users;
        _accounts = accounts;
        _trips = trips;
        _moderation = moderation;
        _storage = storage;
    }

    public Task<Result<PagedList<UserDto>, Error>> ListUsersAsync(ListUsersQuery query, CancellationToken ct) =>
        _users.ListAsync(query, ct);

    public Task<UnitResult<Error>> BlockUserAsync(Guid userId, CancellationToken ct) =>
        _accounts.BlockAsync(userId, ct);

    public Task<UnitResult<Error>> UnblockUserAsync(Guid userId, CancellationToken ct) =>
        _accounts.UnblockAsync(userId, ct);

    public Task<Result<PagedList<ModerationTripDto>, Error>> ListTripsAsync(
        ListModerationTripsQuery query,
        CancellationToken ct) =>
        _trips.ListAsync(query, ct);

    public Task<UnitResult<Error>> HideTripAsync(Guid tripId, CancellationToken ct) =>
        _moderation.HideAsync(tripId, ct);

    public Task<UnitResult<Error>> RestoreTripAsync(Guid tripId, CancellationToken ct) =>
        _moderation.RestoreAsync(tripId, ct);

    public async Task<Result<SystemStatisticsDto, Error>> GetStatisticsAsync(CancellationToken ct)
    {
        // The only total that can report a failure goes first. The three run one after another, because a
        // request's database contexts must not be used in parallel.
        var storage = await _storage.GetStorageBytesAsync(ct);
        if (storage.IsFailure)
        {
            return storage.Error;
        }

        var userCount = await _users.CountAsync(ct);
        var tripCount = await _trips.CountAllAsync(ct);

        return new SystemStatisticsDto(userCount, tripCount, storage.Value);
    }
}
