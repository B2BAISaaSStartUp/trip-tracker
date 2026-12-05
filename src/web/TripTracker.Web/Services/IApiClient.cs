using TripTracker.SharedKernel.TripTracker.Core;
using TripTracker.SharedKernel.TripTracker.Identity;
using TripTracker.SharedKernel.TripTracker.Markers;
using TripTracker.SharedKernel.TripTracker.Tracking;
using TripTracker.SharedKernel.TripTracker.Trips;
using TripTracker.Web.Models;

namespace TripTracker.Web.Services;

/// <summary>
/// The REST API calls the web client makes. Failures, including 4xx and 5xx responses and an unreachable
/// server, come back as a failed result. Only a cancellation requested by the caller throws.
/// </summary>
public interface IApiClient
{
    /// <summary>Creates an account and signs it in (<c>POST api/auth/register</c>).</summary>
    Task<ApiResult<AuthResponse>> RegisterAsync(RegisterRequest request, CancellationToken ct = default);

    /// <summary>Signs in with e-mail and password (<c>POST api/auth/login</c>).</summary>
    Task<ApiResult<AuthResponse>> LoginAsync(LoginRequest request, CancellationToken ct = default);

    /// <summary>Lists the signed-in user's trips (<c>GET api/trips</c>).</summary>
    Task<ApiResult<PagedList<TripDto>>> GetTripsAsync(ListTripsQuery query, CancellationToken ct = default);

    /// <summary>Gets one trip the signed-in user may see (<c>GET api/trips/{id}</c>).</summary>
    Task<ApiResult<TripDto>> GetTripAsync(Guid tripId, CancellationToken ct = default);

    /// <summary>
    /// Gets the route of a trip as it is drawn on the map, oldest point first
    /// (<c>GET api/trips/{id}/track?simplified=true</c>). Empty when nothing was recorded.
    /// </summary>
    Task<ApiResult<IReadOnlyList<TrackPointDto>>> GetSimplifiedRouteAsync(Guid tripId, CancellationToken ct = default);

    /// <summary>Gets the length and recording times of a trip's route (<c>GET api/trips/{id}/track/summary</c>).</summary>
    Task<ApiResult<TrackSummaryDto>> GetTrackSummaryAsync(Guid tripId, CancellationToken ct = default);

    /// <summary>Lists the markers of a trip, oldest first (<c>GET api/trips/{id}/markers</c>).</summary>
    Task<ApiResult<IReadOnlyList<MarkerDto>>> GetMarkersAsync(Guid tripId, CancellationToken ct = default);

    /// <summary>
    /// Gets the trip behind a share link (<c>GET api/trips/shared/{shareToken}</c>). Like the other calls for a
    /// shared trip, it is made as a guest, so that the answer does not depend on who is signed in.
    /// </summary>
    Task<ApiResult<SharedTripDto>> GetSharedTripAsync(string shareToken, CancellationToken ct = default);

    /// <summary>
    /// <see cref="GetSimplifiedRouteAsync"/> as a guest with a share link
    /// (<c>GET api/trips/{id}/track?simplified=true&amp;shareToken={shareToken}</c>).
    /// </summary>
    Task<ApiResult<IReadOnlyList<TrackPointDto>>> GetSharedRouteAsync(
        Guid tripId,
        string shareToken,
        CancellationToken ct = default);

    /// <summary>
    /// <see cref="GetTrackSummaryAsync"/> as a guest with a share link
    /// (<c>GET api/trips/{id}/track/summary?shareToken={shareToken}</c>).
    /// </summary>
    Task<ApiResult<TrackSummaryDto>> GetSharedTrackSummaryAsync(
        Guid tripId,
        string shareToken,
        CancellationToken ct = default);

    /// <summary>
    /// <see cref="GetMarkersAsync"/> as a guest with a share link
    /// (<c>GET api/trips/{id}/markers?shareToken={shareToken}</c>).
    /// </summary>
    Task<ApiResult<IReadOnlyList<MarkerDto>>> GetSharedMarkersAsync(
        Guid tripId,
        string shareToken,
        CancellationToken ct = default);
}
