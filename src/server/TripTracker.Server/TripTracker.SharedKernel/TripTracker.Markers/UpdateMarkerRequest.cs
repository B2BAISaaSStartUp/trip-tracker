namespace TripTracker.SharedKernel.TripTracker.Markers;

/// <summary>
/// Request to change a marker. Every field is replaced, as in <see cref="CreateMarkerRequest"/>:
/// a missing or null <c>visitDate</c> clears the date.
/// </summary>
public sealed record UpdateMarkerRequest(
    string Title,
    string? Description,
    MarkerCategory Category,
    double Latitude,
    double Longitude,
    DateOnly? VisitDate = null);
