namespace TripTracker.SharedKernel.TripTracker.Tracking;

/// <summary>Statistics of a trip's recorded route (FR-12).</summary>
/// <param name="DistanceKm">Length of the route through every stored point, in kilometers, rounded to meters.</param>
/// <param name="PointCount">Stored points.</param>
/// <param name="StartedAt">When the first point was recorded; null for an empty route.</param>
/// <param name="EndedAt">When the last point was recorded; null for an empty route.</param>
public sealed record TrackSummaryDto(double DistanceKm, int PointCount, DateTimeOffset? StartedAt, DateTimeOffset? EndedAt);
