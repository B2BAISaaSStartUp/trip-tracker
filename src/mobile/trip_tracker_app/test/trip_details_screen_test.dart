import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:trip_tracker_app/core/api/fake_api_client.dart';
import 'package:trip_tracker_app/core/api/trip.dart';
import 'package:trip_tracker_app/core/tracking/track_point.dart';
import 'package:trip_tracker_app/core/tracking/track_point_buffer.dart';
import 'package:trip_tracker_app/features/trips/trip_details_screen.dart';
import 'package:trip_tracker_app/theme/app_theme.dart';

/// Reports a fixed number of buffered points.
class _CountingBuffer implements TrackPointBuffer {
  _CountingBuffer(this.points);

  final int points;

  @override
  Future<int> count({String? tripId}) async => points;

  @override
  Future<void> add(TrackPoint point) async {}

  @override
  Future<List<TrackPoint>> peekBatch(String tripId, {int limit = 500}) async => const [];

  @override
  Future<void> remove(Iterable<String> clientPointIds) async {}
}

Trip _demoTrip(String id) => FakeApiClient.demoTrips.firstWhere((t) => t.id == id);

Widget _host(Trip trip, {int buffered = 0, VoidCallback? onRecordOnMap}) => MaterialApp(
      theme: AppTheme.dark(),
      home: TripDetailsScreen(
        trip: trip,
        api: FakeApiClient(delay: Duration.zero),
        buffer: _CountingBuffer(buffered),
        onRecordOnMap: onRecordOnMap ?? () {},
        // The preview loads map tiles from the internet, which tests do not have.
        showMapPreview: false,
      ),
    );

void main() {
  testWidgets('shows the trip, its length, points to sync and markers', (tester) async {
    await tester.pumpWidget(_host(_demoTrip(FakeApiClient.carpathiansId), buffered: 4));
    await tester.pumpAndSettle();

    expect(find.text('Carpathians hike'), findsOneWidget);
    expect(find.text('12 July 2026 – 18 July 2026'), findsOneWidget);
    expect(find.text('7 days'), findsOneWidget);
    expect(find.text('Public'), findsOneWidget);
    expect(find.text('4 to sync'), findsOneWidget);

    await tester.scrollUntilVisible(find.text('Nesamovyte lake'), 200);
    expect(find.text('Hoverla summit'), findsOneWidget);
    expect(find.text('Nesamovyte lake'), findsOneWidget);
  });

  testWidgets('shows the length of the recorded route', (tester) async {
    await tester.pumpWidget(_host(_demoTrip(FakeApiClient.carpathiansId)));
    await tester.pumpAndSettle();

    expect(find.textContaining(RegExp(r'^\d+\.\d km$')), findsOneWidget);
  });

  testWidgets('shows how long the route was recorded', (tester) async {
    await tester.pumpWidget(_host(_demoTrip(FakeApiClient.carpathiansId)));
    await tester.pumpAndSettle();

    expect(find.textContaining(RegExp(r'^(\d+ d( \d+ h)?|\d+ h( \d+ min)?|\d+ min)$')), findsOneWidget);
  });

  testWidgets('a trip without a route shows no length', (tester) async {
    await tester.pumpWidget(_host(_demoTrip(FakeApiClient.odesaId)));
    await tester.pumpAndSettle();

    expect(find.textContaining(' km'), findsNothing);
  });

  testWidgets('a trip without a route says so and marks planned features', (tester) async {
    await tester.pumpWidget(_host(_demoTrip(FakeApiClient.odesaId)));
    await tester.pumpAndSettle();

    expect(find.textContaining('No route recorded yet'), findsOneWidget);
    expect(find.text('Markers'), findsNothing);

    await tester.scrollUntilVisible(find.text('Share link'), 200);
    expect(find.text('Coming soon'), findsNWidgets(2));
  });

  testWidgets('Record on map hands the trip over to the map', (tester) async {
    var opened = false;
    await tester.pumpWidget(_host(_demoTrip(FakeApiClient.lvivId), onRecordOnMap: () => opened = true));
    await tester.pumpAndSettle();

    // Scrolls until the button is on screen; it is built earlier, below the 800x600 test window.
    await tester.ensureVisible(find.text('Record on map'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Record on map'));

    expect(opened, isTrue);
  });
}
