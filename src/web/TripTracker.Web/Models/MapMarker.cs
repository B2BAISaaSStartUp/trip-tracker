namespace TripTracker.Web.Models;

/// <summary>A marker as the map shows it. Both texts are written by users and shown as plain text.</summary>
/// <param name="Latitude">Degrees north.</param>
/// <param name="Longitude">Degrees east.</param>
/// <param name="Title">The marker's name.</param>
/// <param name="Details">The line under the name, for example <c>Lodging · 2026-07-02</c>.</param>
public sealed record MapMarker(double Latitude, double Longitude, string Title, string Details);
