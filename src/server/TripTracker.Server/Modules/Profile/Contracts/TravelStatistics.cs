namespace TripTracker.Profile.Contracts;

/// <summary>Statistics that come from route data. <c>null</c> means "unknown", not zero.</summary>
/// <param name="CountriesVisited">Number of countries visited. Not available until Tracking provides route statistics.</param>
/// <param name="DistanceKm">Kilometres travelled. Not available until Tracking provides route statistics.</param>
public sealed record TravelStatistics(int? CountriesVisited, double? DistanceKm);
