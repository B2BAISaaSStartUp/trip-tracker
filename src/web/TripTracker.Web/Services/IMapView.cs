using TripTracker.Web.Models;

namespace TripTracker.Web.Services;

/// <summary>A map that has been drawn. Disposing it removes the map.</summary>
public interface IMapView : IAsyncDisposable
{
    /// <summary>
    /// Moves the map to a place and opens its popup, on the map that is already there. A place with a
    /// <see cref="MapPlace.MarkerIndex"/> is the marker of that position; any other gets a temporary marker, which
    /// the next call of this method or of <see cref="ClearPlaceAsync"/> removes. Nothing is added to the markers of
    /// the trip.
    /// </summary>
    /// <returns><c>false</c> when the map could not show it.</returns>
    ValueTask<bool> ShowPlaceAsync(MapPlace place);

    /// <summary>Removes the temporary marker, if there is one.</summary>
    ValueTask ClearPlaceAsync();
}
