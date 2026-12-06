using TripTracker.SharedKernel.TripTracker.Markers;
using TripTracker.SharedKernel.TripTracker.Photos;

namespace TripTracker.Web.Models;

/// <summary>Works out where on the map a photo belongs.</summary>
public static class PhotoPlaces
{
    /// <summary>The line under the name of a place that comes from the photo itself.</summary>
    public const string TakenHere = "Where the photo was taken";

    /// <summary>
    /// The place of a photo: where it was taken, when the API sent that (only the person who uploaded the photo gets
    /// it), otherwise the marker the photo is attached to. <c>null</c> when it has neither, or when its marker is not
    /// among <paramref name="markers"/>, for example because they could not be loaded.
    /// </summary>
    /// <param name="photo">The photo.</param>
    /// <param name="markers">
    /// The markers of the trip, in the order the map was drawn with them: a marker's position in this list is what
    /// <see cref="MapPlace.MarkerIndex"/> refers to.
    /// </param>
    public static MapPlace? Find(PhotoDto photo, IReadOnlyList<MarkerDto> markers)
    {
        if (photo.Latitude is >= -90 and <= 90 and { } latitude && photo.Longitude is >= -180 and <= 180 and { } longitude)
        {
            return new MapPlace(latitude, longitude, photo.FileName, TakenHere, null);
        }

        if (photo.MarkerId is not { } markerId)
        {
            return null;
        }

        for (var index = 0; index < markers.Count; index++)
        {
            if (markers[index].Id == markerId)
            {
                var marker = markers[index];
                return new MapPlace(
                    marker.Latitude,
                    marker.Longitude,
                    marker.Title,
                    DisplayText.MarkerDetails(marker.Category, marker.VisitDate),
                    index);
            }
        }

        return null;
    }
}
