namespace TripTracker.SharedKernel.TripTracker.Profile;

/// <summary>The signed-in user's travel statistics (FR-05).</summary>
/// <param name="TripCount">Number of trips the user owns.</param>
/// <param name="CountriesVisited">
/// Number of countries visited. Not available until Tracking provides route statistics: <c>null</c> means "unknown",
/// not zero.
/// </param>
/// <param name="DistanceKm">
/// Kilometres travelled. Not available until Tracking provides route statistics: <c>null</c> means "unknown", not zero.
/// </param>
public sealed record ProfileStatisticsDto(long TripCount, int? CountriesVisited, double? DistanceKm);
