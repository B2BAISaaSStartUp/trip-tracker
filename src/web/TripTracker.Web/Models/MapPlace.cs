namespace TripTracker.Web.Models;

/// <summary>A place the map is asked to show, for example where a photo was taken. Both texts are shown as plain text.</summary>
/// <param name="Latitude">Degrees north.</param>
/// <param name="Longitude">Degrees east.</param>
/// <param name="Title">The name of the place.</param>
/// <param name="Details">The line under the name.</param>
/// <param name="MarkerIndex">
/// The position, in the markers the map was drawn with, of the marker that stands at this place; <c>null</c> when
/// the place has none and the map shows a temporary one.
/// </param>
public sealed record MapPlace(double Latitude, double Longitude, string Title, string Details, int? MarkerIndex);
