import 'dart:typed_data';

import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:trip_tracker_app/core/api/api_client.dart';
import 'package:trip_tracker_app/core/api/api_exception.dart';
import 'package:trip_tracker_app/core/api/fake_api_client.dart';
import 'package:trip_tracker_app/core/api/route_point.dart';
import 'package:trip_tracker_app/core/api/route_summary.dart';
import 'package:trip_tracker_app/core/api/trip.dart';
import 'package:trip_tracker_app/core/api/trip_marker.dart';
import 'package:trip_tracker_app/core/api/trip_photo.dart';
import 'package:trip_tracker_app/core/photos/picked_photo.dart';
import 'package:trip_tracker_app/core/api/upload_result.dart';
import 'package:trip_tracker_app/core/tracking/track_point.dart';
import 'package:trip_tracker_app/features/trips/trips_screen.dart';
import 'package:trip_tracker_app/theme/app_theme.dart';

/// Fails the first [failures] calls, then returns [trips].
class _FlakyApiClient implements ApiClient {
  _FlakyApiClient({required this.failures, required this.trips});

  int failures;
  final List<Trip> trips;
  int calls = 0;

  @override
  Future<List<Trip>> getMyTrips() async {
    calls++;
    if (failures > 0) {
      failures--;
      throw const ApiException('Cannot reach the server. Check the connection and try again.');
    }

    return trips;
  }

  @override
  Future<Trip> createTrip(TripDraft draft) => throw UnimplementedError();

  @override
  Future<Trip> updateTrip(String tripId, TripDraft draft) => throw UnimplementedError();

  @override
  Future<void> deleteTrip(String tripId) => throw UnimplementedError();

  @override
  Future<Trip> changeTripAccess(String tripId, TripAccessLevel level) => throw UnimplementedError();

  @override
  Future<List<RoutePoint>> getRoute(String tripId, {bool simplified = false}) async => const [];

  @override
  Future<RouteSummary> getRouteSummary(String tripId) async => RouteSummary.empty;

  @override
  Future<void> finishRecording(String tripId) => throw UnimplementedError();

  @override
  Future<List<TripPhoto>> getPhotos(String tripId, {String? markerId}) async => const [];

  @override
  Future<TripPhoto> uploadPhoto(String tripId, PickedPhoto photo, {String? markerId}) => throw UnimplementedError();

  @override
  Future<Uint8List> getPhotoBytes(String tripId, String photoId, {bool thumbnail = false}) =>
      throw UnimplementedError();

  @override
  Future<void> deletePhoto(String tripId, String photoId) => throw UnimplementedError();

  @override
  Future<List<TripMarker>> getMarkers(String tripId) async => const [];

  @override
  Future<TripMarker> createMarker(String tripId, MarkerDraft draft) => throw UnimplementedError();

  @override
  Future<TripMarker> updateMarker(String tripId, String markerId, MarkerDraft draft) =>
      throw UnimplementedError();

  @override
  Future<void> deleteMarker(String tripId, String markerId) => throw UnimplementedError();

  @override
  Future<UploadResult> uploadTrackPoints(String tripId, List<TrackPoint> points) =>
      throw UnimplementedError();
}

Widget _host(ApiClient api, {void Function(Trip, int)? onTripSelected, bool isDemo = false, int revision = 0}) =>
    MaterialApp(
      theme: AppTheme.dark(),
      home: Scaffold(
        body: TripsScreen(api: api, isDemo: isDemo, revision: revision, onTripSelected: onTripSelected ?? (_, _) {}),
      ),
    );

void main() {
  testWidgets('shows a card for every trip', (tester) async {
    await tester.pumpWidget(_host(FakeApiClient(delay: Duration.zero)));
    await tester.pumpAndSettle();

    expect(find.text('Carpathians hike'), findsOneWidget);
    expect(find.text('Lviv weekend'), findsOneWidget);
    expect(find.text('Odesa by the sea'), findsOneWidget);
    expect(find.text('12 Jul – 18 Jul 2026'), findsOneWidget);
    expect(find.text('By link'), findsOneWidget);
  });

  testWidgets('shows the demo badge only in demo mode', (tester) async {
    await tester.pumpWidget(_host(FakeApiClient(delay: Duration.zero), isDemo: true));
    await tester.pumpAndSettle();

    expect(find.text('Demo data'), findsOneWidget);
  });

  testWidgets('shows an empty state when there are no trips', (tester) async {
    await tester.pumpWidget(_host(FakeApiClient(trips: const [], delay: Duration.zero)));
    await tester.pumpAndSettle();

    expect(find.text('No trips yet'), findsOneWidget);
  });

  testWidgets('shows the error and loads again on Retry', (tester) async {
    final api = _FlakyApiClient(failures: 1, trips: FakeApiClient.demoTrips);

    await tester.pumpWidget(_host(api));
    await tester.pumpAndSettle();

    expect(find.text('Could not load trips'), findsOneWidget);
    expect(find.text('Cannot reach the server. Check the connection and try again.'), findsOneWidget);

    await tester.tap(find.text('Retry'));
    await tester.pumpAndSettle();

    expect(api.calls, 2);
    expect(find.text('Carpathians hike'), findsOneWidget);
  });

  testWidgets('a trip created from the list appears in it', (tester) async {
    tester.view.physicalSize = const Size(900, 2000);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);
    final api = FakeApiClient(delay: Duration.zero);
    await tester.pumpWidget(_host(api));
    await tester.pumpAndSettle();

    await tester.tap(find.byTooltip('New trip'));
    await tester.pumpAndSettle();
    await tester.enterText(find.byKey(const ValueKey('trip-title')), 'Autumn in Kyiv');
    // The real date picker: "OK" takes the day it opens on, today.
    for (final button in ['trip-start', 'trip-end']) {
      await tester.tap(find.byKey(ValueKey(button)));
      await tester.pumpAndSettle();
      await tester.tap(find.text('OK'));
      await tester.pumpAndSettle();
    }
    await tester.tap(find.text('Save'));
    await tester.pumpAndSettle();

    expect(find.text('Autumn in Kyiv'), findsOneWidget);
    expect(api.trips, hasLength(4));
  });

  testWidgets('cancelling the form of a new trip creates nothing', (tester) async {
    tester.view.physicalSize = const Size(900, 2000);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);
    final api = FakeApiClient(delay: Duration.zero);
    await tester.pumpWidget(_host(api));
    await tester.pumpAndSettle();

    await tester.tap(find.byTooltip('New trip'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Cancel'));
    await tester.pumpAndSettle();

    expect(find.byKey(const ValueKey('trip-title')), findsNothing);
    expect(api.trips, hasLength(3));
  });

  testWidgets('the list is loaded again when its revision changes', (tester) async {
    final api = FakeApiClient(delay: Duration.zero);
    await tester.pumpWidget(_host(api));
    await tester.pumpAndSettle();

    // As if the trip had been deleted on its own screen.
    api.trips.removeWhere((t) => t.id == FakeApiClient.lvivId);
    await tester.pumpWidget(_host(api, revision: 1));
    await tester.pumpAndSettle();

    expect(find.text('Lviv weekend'), findsNothing);
    expect(find.text('Carpathians hike'), findsOneWidget);
  });

  testWidgets('tapping a card selects that trip', (tester) async {
    Trip? selected;
    int? selectedIndex;
    await tester.pumpWidget(_host(
      FakeApiClient(delay: Duration.zero),
      onTripSelected: (trip, index) {
        selected = trip;
        selectedIndex = index;
      },
    ));
    await tester.pumpAndSettle();

    await tester.tap(find.text('Lviv weekend'));

    expect(selected?.title, 'Lviv weekend');
    expect(selectedIndex, 1);
  });
}
