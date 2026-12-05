using CSharpFunctionalExtensions;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.SharedKernel.TripTracker.Tracking;

namespace TripTracker.Tracking.Contracts;

/// <summary>
/// The recorded route of a trip. These methods do not check access to the trip: the caller (the REST layer) must
/// first ask <c>ITripAccess</c> - Read for reading, Write for everything else. Changes still require a signed-in user.
/// </summary>
public interface ITrackingService
{
    /// <summary>
    /// Stores a batch of points. Idempotent (NFR-08): a point whose <c>ClientPointId</c> is already stored for the
    /// trip is skipped, so resending a batch after a lost response stores nothing twice. Invalid points are
    /// rejected one by one: the valid points of the batch are still stored, and the result lists the rejected ones.
    /// Only a problem with the batch as a whole (empty, too large, not signed in) fails the call.
    /// </summary>
    Task<Result<TrackUploadResultDto, Error>> UploadPointsAsync(
        Guid tripId,
        UploadTrackPointsRequest request,
        CancellationToken ct);

    /// <summary>Returns the route of a trip, oldest point first.</summary>
    Task<Result<IReadOnlyList<TrackPointDto>, Error>> GetRouteAsync(Guid tripId, CancellationToken ct);

    /// <summary>
    /// Returns the route simplified at the last <see cref="FinishRecordingAsync"/>: within 50 m of every recorded
    /// point, oldest point first. Points uploaded after that finish are not in it until the next finish. A route
    /// that was never finished is returned in full.
    /// </summary>
    Task<Result<IReadOnlyList<TrackPointDto>, Error>> GetSimplifiedRouteAsync(Guid tripId, CancellationToken ct);

    /// <summary>Length, point count, first and last recording times and time on the move of the route (FR-12).</summary>
    Task<Result<TrackSummaryDto, Error>> GetSummaryAsync(Guid tripId, CancellationToken ct);

    /// <summary>
    /// Marks the end of route recording: simplifies the route (Douglas-Peucker, 50 m) for
    /// <see cref="GetSimplifiedRouteAsync"/>. Safe to call again, for example after points that arrived late; each
    /// call works from every stored point.
    /// </summary>
    Task<UnitResult<Error>> FinishRecordingAsync(Guid tripId, CancellationToken ct);
}
