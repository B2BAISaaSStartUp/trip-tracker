namespace TripTracker.Profile.Contracts;

/// <summary>Statistics that come from route data. <c>null</c> means "unknown", not zero.</summary>
/// <param name="CountriesVisited">Number of countries visited. Not available until Tracking exists.</param>
/// <param name="DistanceKm">Kilometres travelled. Not available until Tracking exists.</param>
public sealed record TravelStatistics(int? CountriesVisited, double? DistanceKm);
