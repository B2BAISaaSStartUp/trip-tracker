import 'dart:typed_data';

import 'package:uuid/uuid.dart';

import '../location/geo_distance.dart';
import '../photos/photo_limits.dart';
import '../photos/picked_photo.dart';
import '../tracking/track_point.dart';
import 'api_client.dart';
import 'api_exception.dart';
import 'route_point.dart';
import 'route_summary.dart';
import 'trip.dart';
import 'trip_marker.dart';
import 'trip_photo.dart';
import 'upload_result.dart';

/// [ApiClient] with built-in demo trips, routes and markers. Used until the app can sign in to a real
/// server, and in tests.
class FakeApiClient implements ApiClient {
  FakeApiClient({
    List<Trip>? trips,
    Map<String, List<RoutePoint>>? routes,
    Map<String, List<TripMarker>>? markers,
    this.delay = const Duration(milliseconds: 400),
  })  : trips = List.of(trips ?? demoTrips),
        // Copies: new trips and uploaded points go to this client's own lists, never to the shared demo lists.
        routes = {for (final entry in (routes ?? demoRoutes).entries) entry.key: List.of(entry.value)},
        // A copy: the demo lists are shared and constant, and this client edits its own.
        markers = markers ?? {for (final entry in demoMarkers.entries) entry.key: List.of(entry.value)};

  static const _uuid = Uuid();

  final List<Trip> trips;
  final Map<String, List<RoutePoint>> routes;
  final Map<String, List<TripMarker>> markers;

  /// Pretend network time, so loading states are visible.
  final Duration delay;

  /// Points "uploaded" so far, keyed by `clientPointId`, like the server's idempotent store.
  final Map<String, TrackPoint> uploaded = {};

  /// Trips whose recording was finished, in call order.
  final List<String> finished = [];

  /// Uploaded photos per trip, and their bytes by photo id. The demo starts without photos.
  final Map<String, List<TripPhoto>> photos = {};
  final Map<String, Uint8List> photoBytes = {};

  /// How many photos were uploaded; tests check that a refused photo never reached the "server".
  int photoUploads = 0;

  static const carpathiansId = '3f2b8f0e-1c1a-4f4e-9d2a-7c1e5b6a0a01';
  static const lvivId = '3f2b8f0e-1c1a-4f4e-9d2a-7c1e5b6a0a02';
  static const odesaId = '3f2b8f0e-1c1a-4f4e-9d2a-7c1e5b6a0a03';

  static final demoTrips = [
    Trip(
      id: carpathiansId,
      title: 'Carpathians hike',
      description: 'From the Zaroslyak base up Hoverla, then along the Chornohora ridge to Nesamovyte lake.',
      startDate: DateTime(2026, 7, 12),
      endDate: DateTime(2026, 7, 18),
      accessLevel: TripAccessLevel.public,
      shareToken: 'demo-carpathians',
    ),
    Trip(
      id: lvivId,
      title: 'Lviv weekend',
      description: 'A walk from the Opera through the Market Square up to the High Castle.',
      startDate: DateTime(2026, 5, 2),
      endDate: DateTime(2026, 5, 4),
      accessLevel: TripAccessLevel.byLink,
      shareToken: 'demo-lviv',
    ),
    // No route and no markers yet: shows the empty state.
    Trip(
      id: odesaId,
      title: 'Odesa by the sea',
      startDate: DateTime(2025, 8, 20),
      endDate: DateTime(2025, 8, 27),
      accessLevel: TripAccessLevel.private,
      shareToken: 'demo-odesa',
    ),
  ];

  static final demoRoutes = <String, List<RoutePoint>>{
    carpathiansId: _route(DateTime.utc(2026, 7, 13, 7), const [
      (48.1631, 24.5422), // Zaroslyak base
      (48.1622, 24.5260),
      (48.1611, 24.5120),
      (48.1601, 24.5003), // Hoverla
      (48.1552, 24.5110), // Breskul
      (48.1478, 24.5290), // Pozhyzhevska
      (48.1360, 24.5480), // Dantsyzh
      (48.1276, 24.5612), // Nesamovyte lake
    ]),
    lvivId: _route(DateTime.utc(2026, 5, 3, 9), const [
      (49.8440, 24.0262), // Opera
      (49.8418, 24.0290),
      (49.8419, 24.0316), // Market Square
      (49.8436, 24.0355),
      (49.8462, 24.0383),
      (49.8486, 24.0393), // High Castle
    ]),
  };

  static final demoMarkers = <String, List<TripMarker>>{
    carpathiansId: const [
      TripMarker(
        id: 'm-1',
        title: 'Zaroslyak camp',
        description: 'Start of the trail, parking and a shelter.',
        category: MarkerCategory.lodging,
        latitude: 48.1631,
        longitude: 24.5422,
      ),
      TripMarker(
        id: 'm-2',
        title: 'Hoverla summit',
        description: 'The highest point of Ukraine, 2061 m.',
        category: MarkerCategory.landmark,
        latitude: 48.1601,
        longitude: 24.5003,
      ),
      TripMarker(
        id: 'm-3',
        title: 'Nesamovyte lake',
        category: MarkerCategory.nature,
        latitude: 48.1276,
        longitude: 24.5612,
      ),
    ],
    lvivId: const [
      TripMarker(
        id: 'm-4',
        title: 'Market Square',
        description: 'Rynok Square and the City Hall tower.',
        category: MarkerCategory.landmark,
        latitude: 49.8419,
        longitude: 24.0316,
      ),
      TripMarker(
        id: 'm-5',
        title: 'Coffee break',
        category: MarkerCategory.food,
        latitude: 49.8413,
        longitude: 24.0326,
      ),
      TripMarker(
        id: 'm-6',
        title: 'High Castle',
        description: 'The best view over the old town.',
        category: MarkerCategory.nature,
        latitude: 49.8486,
        longitude: 24.0393,
      ),
    ],
  };

  /// Fills the legs between [waypoints] with intermediate points, one every few minutes, so the line
  /// looks like a recorded route rather than a few straight segments.
  static List<RoutePoint> _route(DateTime start, List<(double, double)> waypoints, {int stepsPerLeg = 6}) {
    final points = <RoutePoint>[];
    var time = start;
    for (var leg = 0; leg < waypoints.length - 1; leg++) {
      final (lat1, lon1) = waypoints[leg];
      final (lat2, lon2) = waypoints[leg + 1];
      for (var step = 0; step < stepsPerLeg; step++) {
        final t = step / stepsPerLeg;
        // A small sideways wobble, as a real GPS track never runs perfectly straight.
        final wobble = (step.isEven ? 1 : -1) * 0.00012;
        points.add(RoutePoint(
          latitude: lat1 + (lat2 - lat1) * t + wobble,
          longitude: lon1 + (lon2 - lon1) * t - wobble,
          recordedAt: time,
        ));
        time = time.add(const Duration(minutes: 4));
      }
    }

    final (lastLat, lastLon) = waypoints.last;
    points.add(RoutePoint(latitude: lastLat, longitude: lastLon, recordedAt: time));
    return points;
  }

  @override
  Future<List<Trip>> getMyTrips() async {
    await Future<void>.delayed(delay);
    // Like the server: the latest start date first.
    final sorted = List.of(trips)..sort((a, b) => b.startDate.compareTo(a.startDate));
    return List.unmodifiable(sorted);
  }

  @override
  Future<Trip> createTrip(TripDraft draft) async {
    await Future<void>.delayed(delay);
    final trip = _tripFrom(draft, id: _uuid.v4(), accessLevel: TripAccessLevel.private, shareToken: _uuid.v4());
    trips.add(trip);
    return trip;
  }

  @override
  Future<Trip> updateTrip(String tripId, TripDraft draft) async {
    await Future<void>.delayed(delay);
    final index = _indexOfTrip(tripId);
    final old = trips[index];
    return trips[index] = _tripFrom(draft, id: tripId, accessLevel: old.accessLevel, shareToken: old.shareToken);
  }

  @override
  Future<void> deleteTrip(String tripId) async {
    await Future<void>.delayed(delay);
    trips.removeAt(_indexOfTrip(tripId));
    // Like the server, deleting a trip removes its route, markers and photos.
    routes.remove(tripId);
    markers.remove(tripId);
    for (final photo in photos.remove(tripId) ?? const <TripPhoto>[]) {
      photoBytes.remove(photo.id);
    }
  }

  @override
  Future<Trip> changeTripAccess(String tripId, TripAccessLevel level) async {
    await Future<void>.delayed(delay);
    final index = _indexOfTrip(tripId);
    final old = trips[index];
    return trips[index] = Trip(
      id: old.id,
      title: old.title,
      description: old.description,
      startDate: old.startDate,
      endDate: old.endDate,
      accessLevel: level,
      shareToken: old.shareToken,
    );
  }

  int _indexOfTrip(String tripId) {
    final index = trips.indexWhere((t) => t.id == tripId);
    if (index < 0) {
      throw const ApiException('Trip was not found', statusCode: 404, code: 'trip.not.found');
    }

    return index;
  }

  static Trip _tripFrom(
    TripDraft draft, {
    required String id,
    required TripAccessLevel accessLevel,
    required String? shareToken,
  }) =>
      Trip(
        id: id,
        title: draft.title,
        description: draft.description,
        startDate: draft.startDate,
        endDate: draft.endDate,
        accessLevel: accessLevel,
        shareToken: shareToken,
      );

  @override
  /// The demo does not simplify: the simplified route is the full one.
  Future<List<RoutePoint>> getRoute(String tripId, {bool simplified = false}) async {
    await Future<void>.delayed(delay);
    return List.unmodifiable(routes[tripId] ?? const <RoutePoint>[]);
  }

  @override
  Future<RouteSummary> getRouteSummary(String tripId) async {
    await Future<void>.delayed(delay);
    final route = routes[tripId] ?? const <RoutePoint>[];
    if (route.isEmpty) {
      return RouteSummary.empty;
    }

    var meters = 0.0;
    var moving = Duration.zero;
    for (var i = 1; i < route.length; i++) {
      final leg = distanceMeters(route[i - 1].latitude, route[i - 1].longitude, route[i].latitude, route[i].longitude);
      meters += leg;

      // The server's rule for time on the move: short gaps count, long ones only at walking speed or faster.
      final gap = route[i].recordedAt.difference(route[i - 1].recordedAt);
      if (gap <= Duration.zero) {
        continue;
      }
      final hours = gap.inMilliseconds / Duration.millisecondsPerHour;
      if (gap <= RouteSummary.maxGapWithoutPause || leg / 1000 / hours >= RouteSummary.minMovingSpeedKmh) {
        moving += gap;
      }
    }

    return RouteSummary(
      distanceKm: meters / 1000,
      pointCount: route.length,
      startedAt: route.first.recordedAt,
      endedAt: route.last.recordedAt,
      movingSeconds: moving.inSeconds,
    );
  }

  @override
  Future<void> finishRecording(String tripId) async {
    await Future<void>.delayed(delay);
    finished.add(tripId);
  }

  @override
  Future<List<TripMarker>> getMarkers(String tripId) async {
    await Future<void>.delayed(delay);
    return List.unmodifiable(markers[tripId] ?? const <TripMarker>[]);
  }

  @override
  Future<TripMarker> createMarker(String tripId, MarkerDraft draft) async {
    await Future<void>.delayed(delay);
    final marker = _fromDraft(_uuid.v4(), draft);
    markers.putIfAbsent(tripId, () => []).add(marker);
    return marker;
  }

  @override
  Future<TripMarker> updateMarker(String tripId, String markerId, MarkerDraft draft) async {
    await Future<void>.delayed(delay);
    final list = markers[tripId];
    final index = list?.indexWhere((m) => m.id == markerId) ?? -1;
    if (list == null || index < 0) {
      throw const ApiException('The marker was not found', statusCode: 404, code: 'marker.not.found');
    }

    return list[index] = _fromDraft(markerId, draft);
  }

  @override
  Future<void> deleteMarker(String tripId, String markerId) async {
    await Future<void>.delayed(delay);
    final removed = markers[tripId]?.indexWhere((m) => m.id == markerId) ?? -1;
    if (removed < 0) {
      throw const ApiException('The marker was not found', statusCode: 404, code: 'marker.not.found');
    }

    markers[tripId]!.removeAt(removed);
    // Like the server, the photos of a deleted marker stay in the trip gallery.
    photos[tripId] = [
      for (final photo in photos[tripId] ?? const <TripPhoto>[])
        photo.markerId == markerId ? _withMarker(photo, null) : photo,
    ];
  }

  @override
  Future<List<TripPhoto>> getPhotos(String tripId, {String? markerId}) async {
    await Future<void>.delayed(delay);
    final all = photos[tripId] ?? const <TripPhoto>[];
    return List.unmodifiable(markerId == null ? all : all.where((p) => p.markerId == markerId));
  }

  @override
  Future<TripPhoto> uploadPhoto(String tripId, PickedPhoto photo, {String? markerId}) async {
    await Future<void>.delayed(delay);
    photoUploads++;
    // The server's checks, with its error codes.
    if (PhotoLimits.problemWith(photo.name, photo.sizeBytes) case final problem?) {
      final tooLarge = photo.sizeBytes > PhotoLimits.maxFileBytes;
      throw ApiException(problem, statusCode: 400, code: tooLarge ? 'photo.file.too.large' : 'photo.format.unsupported');
    }
    final list = photos.putIfAbsent(tripId, () => []);
    if (markerId != null) {
      if (!(markers[tripId]?.any((m) => m.id == markerId) ?? false)) {
        throw const ApiException('The marker does not belong to this trip', statusCode: 400, code: 'photo.marker.invalid');
      }
      if (list.where((p) => p.markerId == markerId).length >= PhotoLimits.maxPerMarker) {
        throw const ApiException('The marker already has 20 photos', statusCode: 400, code: 'photo.marker.limit');
      }
    }

    final stored = TripPhoto(
      id: _uuid.v4(),
      tripId: tripId,
      markerId: markerId,
      fileName: photo.name,
      sizeBytes: photo.sizeBytes,
      uploadedAt: DateTime.now().toUtc(),
    );
    list.add(stored);
    photoBytes[stored.id] = await photo.readBytes();
    return stored;
  }

  @override
  Future<Uint8List> getPhotoBytes(String tripId, String photoId, {bool thumbnail = false}) async {
    await Future<void>.delayed(delay);
    return photoBytes[photoId] ??
        (throw const ApiException('The photo was not found', statusCode: 404, code: 'photo.not.found'));
  }

  @override
  Future<void> deletePhoto(String tripId, String photoId) async {
    await Future<void>.delayed(delay);
    final list = photos[tripId];
    final index = list?.indexWhere((p) => p.id == photoId) ?? -1;
    if (list == null || index < 0) {
      throw const ApiException('The photo was not found', statusCode: 404, code: 'photo.not.found');
    }
    list.removeAt(index);
    photoBytes.remove(photoId);
  }

  static TripPhoto _withMarker(TripPhoto photo, String? markerId) => TripPhoto(
        id: photo.id,
        tripId: photo.tripId,
        markerId: markerId,
        fileName: photo.fileName,
        sizeBytes: photo.sizeBytes,
        width: photo.width,
        height: photo.height,
        hasThumbnail: photo.hasThumbnail,
        uploadedAt: photo.uploadedAt,
      );

  static TripMarker _fromDraft(String id, MarkerDraft draft) => TripMarker(
        id: id,
        title: draft.title,
        description: draft.description,
        category: draft.category,
        latitude: draft.latitude,
        longitude: draft.longitude,
        visitDate: draft.visitDate,
      );

  @override
  Future<UploadResult> uploadTrackPoints(String tripId, List<TrackPoint> points) async {
    await Future<void>.delayed(delay);
    var stored = 0;
    for (final point in points) {
      if (!uploaded.containsKey(point.clientPointId)) {
        uploaded[point.clientPointId] = point;
        stored++;
        // Like the server, the route then shows the point, in recording order.
        routes.putIfAbsent(tripId, () => []).add(
              RoutePoint(latitude: point.latitude, longitude: point.longitude, recordedAt: point.recordedAt),
            );
      }
    }
    routes[tripId]?.sort((a, b) => a.recordedAt.compareTo(b.recordedAt));

    return UploadResult(received: points.length, stored: stored, duplicates: points.length - stored);
  }
}
