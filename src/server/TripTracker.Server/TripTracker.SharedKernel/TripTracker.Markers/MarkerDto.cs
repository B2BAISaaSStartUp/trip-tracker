namespace TripTracker.SharedKernel.TripTracker.Markers;

/// <summary>A marker on a trip's map. <c>VisitDate</c> is <c>yyyy-MM-dd</c> or null.</summary>
public sealed record MarkerDto(
    Guid Id,
    Guid TripId,
    string Title,
    string? Description,
    MarkerCategory Category,
    double Latitude,
    double Longitude,
    DateOnly? VisitDate,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);
