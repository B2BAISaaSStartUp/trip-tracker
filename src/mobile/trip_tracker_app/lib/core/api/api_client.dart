import '../tracking/track_point.dart';
import 'route_point.dart';
import 'trip.dart';
import 'trip_marker.dart';
import 'upload_result.dart';

/// Everything the app asks the Trip Tracker API. Screens depend on this interface only,
/// so tests and the demo mode can swap the implementation.
abstract interface class ApiClient {
  /// Trips of the signed-in user, newest first.
  Future<List<Trip>> getMyTrips();

  /// The recorded route of a trip, oldest point first (Tracking module).
  Future<List<RoutePoint>> getRoute(String tripId);

  /// The markers of a trip, oldest first (Markers module).
  Future<List<TripMarker>> getMarkers(String tripId);

  /// Puts a new marker on a trip's map and returns it as the server stored it.
  Future<TripMarker> createMarker(String tripId, MarkerDraft draft);

  /// Replaces every field of a marker and returns the stored result.
  Future<TripMarker> updateMarker(String tripId, String markerId, MarkerDraft draft);

  /// Removes a marker. The photos that were attached to it stay in the trip gallery.
  Future<void> deleteMarker(String tripId, String markerId);

  /// Sends a batch of buffered route points of one trip. Safe to repeat: the server stores
  /// every point once, matched by its `clientPointId`.
  Future<UploadResult> uploadTrackPoints(String tripId, List<TrackPoint> points);
}
