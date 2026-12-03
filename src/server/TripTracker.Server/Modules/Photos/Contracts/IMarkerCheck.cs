using CSharpFunctionalExtensions;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Photos.Contracts;

/// <summary>
/// Tells whether a marker exists on a trip. Photos does not know the Markers module, so the host supplies this
/// check (the API project implements it with <c>IMarkerService</c>). Photos uses it before a photo is attached to a
/// marker, so a photo cannot point at a marker that is unknown or belongs to another trip.
/// </summary>
public interface IMarkerCheck
{
    /// <summary>
    /// <c>true</c> when the marker exists and belongs to the trip. A marker of another trip gives <c>false</c>,
    /// the same as an unknown one. A failure means the answer could not be found.
    /// </summary>
    Task<Result<bool, Error>> ExistsOnTripAsync(Guid tripId, Guid markerId, CancellationToken ct);
}
