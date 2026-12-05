import '../tracking/track_point.dart';
import 'route_point.dart';
import 'route_summary.dart';
import 'trip.dart';
import 'trip_marker.dart';
import 'upload_result.dart';

/// Everything the app asks the Trip Tracker API. Screens depend on this interface only,
/// so tests and the demo mode can swap the implementation.
abstract interface class ApiClient {
  /// Trips of the signed-in user, newest first.
  Future<List<Trip>> getMyTrips();

  /// Creates a private trip of the signed-in user and returns it as the server stored it (Trips module).
  Future<Trip> createTrip(TripDraft draft);

  /// Replaces the title, dates and description of a trip and returns the stored result.
  Future<Trip> updateTrip(String tripId, TripDraft draft);

  /// Removes a trip together with its route, markers and photos.
  Future<void> deleteTrip(String tripId);

  /// Changes who may see a trip and returns it. The share token stays the same.
  Future<Trip> changeTripAccess(String tripId, TripAccessLevel level);

  /// The recorded route of a trip, oldest point first (Tracking module). With [simplified], the route as simplified
  /// at the last [finishRecording] (within 50 m of every point), for drawing on the map.
  Future<List<RoutePoint>> getRoute(String tripId, {bool simplified = false});

  /// Length, point count and first and last recording times of a trip's route.
  Future<RouteSummary> getRouteSummary(String tripId);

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

  /// Tells the server a recording has ended, so it simplifies the route. Safe to repeat.
  Future<void> finishRecording(String tripId);
}
