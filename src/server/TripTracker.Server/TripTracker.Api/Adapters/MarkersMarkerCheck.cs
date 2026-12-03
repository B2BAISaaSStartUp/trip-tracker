using CSharpFunctionalExtensions;
using TripTracker.Markers.Contracts;
using TripTracker.Photos.Contracts;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Api.Adapters;

/// <summary>
/// Tells Photos whether a marker is on a trip (FR-16), using the Markers module. It lives in the API project, which
/// already knows both modules, so Photos does not have to depend on Markers.
/// </summary>
public sealed class MarkersMarkerCheck : IMarkerCheck
{
    private readonly IServiceProvider _services;

    // The marker service is not taken in the constructor on purpose. Deleting a marker runs the deletion hooks, one
    // of which uses the photo service, and the photo service uses this check: asking for IMarkerService here would
    // make the three wait for each other and the container would refuse to build any of them.
    public MarkersMarkerCheck(IServiceProvider services)
    {
        _services = services;
    }

    public async Task<Result<bool, Error>> ExistsOnTripAsync(Guid tripId, Guid markerId, CancellationToken ct)
    {
        var markers = _services.GetRequiredService<IMarkerService>();

        // The listing is the only read the Markers contract offers; a trip has few markers.
        var onTrip = await markers.ListAsync(tripId, ct);
        return onTrip.Map(list => list.Any(marker => marker.Id == markerId && marker.TripId == tripId));
    }
}
