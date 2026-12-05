namespace TripTracker.SharedKernel.TripTracker.Tracking;

/// <summary>Statistics of a trip's recorded route (FR-12).</summary>
/// <param name="DistanceKm">Length of the route through every stored point, in kilometers, rounded to meters.</param>
/// <param name="PointCount">Stored points.</param>
/// <param name="StartedAt">When the first point was recorded; null for an empty route.</param>
/// <param name="EndedAt">When the last point was recorded; null for an empty route.</param>
/// <param name="MovingSeconds">
/// Time on the move, without pauses: a gap between points counts when it is at most 10 minutes, or when the
/// average speed in it is at least 1 km/h. So a stop between two recordings does not count, a metro ride does.
/// </param>
public sealed record TrackSummaryDto(
    double DistanceKm,
    int PointCount,
    DateTimeOffset? StartedAt,
    DateTimeOffset? EndedAt,
    long MovingSeconds);
