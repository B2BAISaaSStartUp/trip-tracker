using Microsoft.AspNetCore.Components;
using TripTracker.Web.Models;

namespace TripTracker.Web.Services;

/// <summary>Draws the map of a trip. The only part of the client that needs a map library.</summary>
public interface IMapRenderer
{
    /// <summary>
    /// Draws a map into <paramref name="container"/> with the route as a line and the markers on it, framed to show
    /// them all. At least one point or marker must be given.
    /// </summary>
    /// <returns>
    /// The drawn map, which can then be moved to a place; disposing it removes the map. <c>null</c> when it could not
    /// be drawn, for example because the map library could not be loaded.
    /// </returns>
    ValueTask<IMapView?> RenderAsync(
        ElementReference container,
        IReadOnlyList<MapPoint> route,
        IReadOnlyList<MapMarker> markers);
}
