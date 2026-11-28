using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TripTracker.Administration.Contracts;
using TripTracker.SharedKernel.TripTracker.Administration;
using TripTracker.SharedKernel.TripTracker.Core;
using TripTracker.SharedKernel.TripTracker.Framework;
using TripTracker.SharedKernel.TripTracker.Framework.EndpointResults;
using TripTracker.SharedKernel.TripTracker.Identity;
using TripTracker.SharedKernel.TripTracker.Trips;

namespace TripTracker.Api.Controllers;

/// <summary>
/// HTTP endpoints for the administrator's panel (FR-21). Maps requests to <see cref="IAdminService"/> and returns
/// its result. This is the trust boundary: the service checks no role, so every action here admits administrators
/// only. Others get 401 when they are not signed in and 403 when they are.
/// </summary>
public sealed class AdminController : ApplicationController
{
    private readonly IAdminService _admin;

    public AdminController(IAdminService admin)
    {
        _admin = admin;
    }

    /// <summary>Lists accounts, newest first, with search and paging.</summary>
    [HttpGet("users")]
    [Authorize(Roles = RoleNames.ADMIN)]
    public async Task<EndpointResult<PagedList<UserDto>>> ListUsers(
        [FromQuery] ListUsersQuery query,
        CancellationToken ct) =>
        await _admin.ListUsersAsync(query, ct);

    /// <summary>Blocks an account. Administrators cannot be blocked.</summary>
    [HttpPut("users/{userId:guid}/block")]
    [Authorize(Roles = RoleNames.ADMIN)]
    public async Task<EndpointResult> BlockUser(Guid userId, CancellationToken ct) =>
        await _admin.BlockUserAsync(userId, ct);

    /// <summary>Unblocks an account.</summary>
    [HttpDelete("users/{userId:guid}/block")]
    [Authorize(Roles = RoleNames.ADMIN)]
    public async Task<EndpointResult> UnblockUser(Guid userId, CancellationToken ct) =>
        await _admin.UnblockUserAsync(userId, ct);

    /// <summary>Lists public and hidden trips, newest first. Omit <c>hidden</c> for both.</summary>
    [HttpGet("trips")]
    [Authorize(Roles = RoleNames.ADMIN)]
    public async Task<EndpointResult<PagedList<ModerationTripDto>>> ListTrips(
        [FromQuery] ListModerationTripsQuery query,
        CancellationToken ct) =>
        await _admin.ListTripsAsync(query, ct);

    /// <summary>Hides a public trip from everyone except its owner.</summary>
    [HttpPut("trips/{tripId:guid}/hidden")]
    [Authorize(Roles = RoleNames.ADMIN)]
    public async Task<EndpointResult> HideTrip(Guid tripId, CancellationToken ct) =>
        await _admin.HideTripAsync(tripId, ct);

    /// <summary>Makes a hidden trip visible again.</summary>
    [HttpDelete("trips/{tripId:guid}/hidden")]
    [Authorize(Roles = RoleNames.ADMIN)]
    public async Task<EndpointResult> RestoreTrip(Guid tripId, CancellationToken ct) =>
        await _admin.RestoreTripAsync(tripId, ct);

    /// <summary>Gets the number of users and trips, and the storage taken by photos.</summary>
    [HttpGet("statistics")]
    [Authorize(Roles = RoleNames.ADMIN)]
    public async Task<EndpointResult<SystemStatisticsDto>> GetStatistics(CancellationToken ct) =>
        await _admin.GetStatisticsAsync(ct);
}
