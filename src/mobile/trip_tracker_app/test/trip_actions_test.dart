import 'dart:async';

import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:trip_tracker_app/core/api/api_exception.dart';
import 'package:trip_tracker_app/core/api/fake_api_client.dart';
import 'package:trip_tracker_app/core/api/trip.dart';
import 'package:trip_tracker_app/core/config/app_config.dart';
import 'package:trip_tracker_app/core/tracking/track_point.dart';
import 'package:trip_tracker_app/core/tracking/track_point_buffer.dart';
import 'package:trip_tracker_app/features/trips/trip_details_screen.dart';
import 'package:trip_tracker_app/theme/app_theme.dart';

/// Remembers which changes were asked for, and fails them with [failure] when it is set.
class _RecordingApi extends FakeApiClient {
  _RecordingApi() : super(delay: Duration.zero);

  final List<String> deletions = [];
  final List<TripAccessLevel> levels = [];
  ApiException? failure;

  @override
  Future<void> deleteTrip(String tripId) async {
    deletions.add(tripId);
    final error = failure;
    if (error != null) {
      throw error;
    }

    await super.deleteTrip(tripId);
  }

  @override
  Future<Trip> changeTripAccess(String tripId, TripAccessLevel level) async {
    levels.add(level);
    final error = failure;
    if (error != null) {
      throw error;
    }

    return super.changeTripAccess(tripId, level);
  }
}

class _ListBuffer implements TrackPointBuffer {
  final List<TrackPoint> points = [];

  @override
  Future<void> add(TrackPoint point) async => points.add(point);

  @override
  Future<List<TrackPoint>> peekBatch(String tripId, {int limit = 500}) async =>
      points.where((p) => p.tripId == tripId).take(limit).toList();

  @override
  Future<void> remove(Iterable<String> clientPointIds) async {
    final ids = clientPointIds.toSet();
    points.removeWhere((p) => ids.contains(p.clientPointId));
  }

  @override
  Future<int> count({String? tripId}) async => points.where((p) => tripId == null || p.tripId == tripId).length;
}

TrackPoint _point(String id, String tripId) => TrackPoint(
      clientPointId: id,
      tripId: tripId,
      latitude: 49.84,
      longitude: 24.03,
      recordedAt: DateTime.utc(2026, 5, 3, 9),
    );

void main() {
  late _RecordingApi api;
  late _ListBuffer buffer;
  late List<Trip> changed;
  late List<String> deleted;

  setUp(() {
    api = _RecordingApi();
    buffer = _ListBuffer();
    changed = [];
    deleted = [];
  });

  Future<void> open(
    WidgetTester tester, {
    String tripId = FakeApiClient.lvivId,
    bool Function()? isRecording,
  }) async {
    tester.view.physicalSize = const Size(900, 2000);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);

    // Pushed over a home screen, as in the app, so that the screen can close itself.
    final navigator = GlobalKey<NavigatorState>();
    await tester.pumpWidget(MaterialApp(
      navigatorKey: navigator,
      theme: AppTheme.dark(),
      home: const Scaffold(body: Text('Home')),
    ));
    unawaited(navigator.currentState!.push(MaterialPageRoute<void>(
      builder: (_) => TripDetailsScreen(
        trip: FakeApiClient.demoTrips.firstWhere((t) => t.id == tripId),
        api: api,
        buffer: buffer,
        onRecordOnMap: () {},
        // The preview loads map tiles from the internet, which tests do not have.
        showMapPreview: false,
        webBaseUrl: 'https://web.example/',
        onTripChanged: changed.add,
        onTripDeleted: deleted.add,
        isRecording: isRecording,
      ),
    )));
    await tester.pumpAndSettle();
  }

  Future<void> tapAndSettle(WidgetTester tester, Finder finder) async {
    await tester.tap(finder);
    await tester.pumpAndSettle();
  }

  bool selected(WidgetTester tester, TripAccessLevel level) =>
      tester.widget<ChoiceChip>(find.byKey(ValueKey('access-${level.name}'))).selected;

  group('deleting a trip', () {
    testWidgets('asks first, naming the trip', (tester) async {
      await open(tester);

      await tapAndSettle(tester, find.byTooltip('Delete trip'));

      expect(find.text('Delete trip?'), findsOneWidget);
      expect(find.textContaining('"Lviv weekend"'), findsOneWidget);
      expect(api.deletions, isEmpty);
    });

    testWidgets('cancelling the confirmation does not delete', (tester) async {
      await open(tester);
      await tapAndSettle(tester, find.byTooltip('Delete trip'));

      await tapAndSettle(tester, find.text('Cancel'));

      expect(api.deletions, isEmpty);
      expect(deleted, isEmpty);
      expect(find.text('Delete trip?'), findsNothing);
      expect(find.text('Lviv weekend'), findsOneWidget);
    });

    testWidgets('closing the confirmation by tapping outside does not delete', (tester) async {
      await open(tester);
      await tapAndSettle(tester, find.byTooltip('Delete trip'));

      await tester.tapAt(const Offset(5, 5));
      await tester.pumpAndSettle();

      expect(api.deletions, isEmpty);
      expect(deleted, isEmpty);
    });

    testWidgets('confirming deletes the trip, drops its unsent points and closes the screen', (tester) async {
      buffer.points.addAll([_point('p-1', FakeApiClient.lvivId), _point('p-2', FakeApiClient.odesaId)]);
      await open(tester);
      await tapAndSettle(tester, find.byTooltip('Delete trip'));

      await tapAndSettle(tester, find.text('Delete'));

      expect(api.deletions, [FakeApiClient.lvivId]);
      expect(deleted, [FakeApiClient.lvivId]);
      expect(buffer.points.map((p) => p.clientPointId), ['p-2']);
      expect(find.text('Home'), findsOneWidget);
      expect(find.text('Trip deleted'), findsOneWidget);
    });

    testWidgets('a refusal of the server is shown and the screen stays', (tester) async {
      api.failure = const ApiException('Trip was not found', statusCode: 404, code: 'trip.not.found');
      await open(tester);
      await tapAndSettle(tester, find.byTooltip('Delete trip'));

      await tapAndSettle(tester, find.text('Delete'));

      expect(find.text('Trip was not found'), findsOneWidget);
      expect(find.text('Lviv weekend'), findsOneWidget);
      expect(deleted, isEmpty);
    });

    testWidgets('the trip being recorded cannot be deleted', (tester) async {
      await open(tester, isRecording: () => true);

      await tapAndSettle(tester, find.byTooltip('Delete trip'));

      expect(find.text('Delete trip?'), findsNothing);
      expect(find.text('Stop the recording of this trip before deleting it.'), findsOneWidget);
      expect(api.deletions, isEmpty);
    });
  });

  group('editing a trip', () {
    testWidgets('saving the form changes what the screen shows and reports the trip', (tester) async {
      await open(tester);
      await tapAndSettle(tester, find.byTooltip('Edit trip'));
      expect(find.text('Edit trip'), findsOneWidget);
      await tester.enterText(find.byKey(const ValueKey('trip-title')), 'Lviv again');

      await tapAndSettle(tester, find.text('Save'));

      expect(find.text('Lviv again'), findsOneWidget);
      expect(find.text('Lviv weekend'), findsNothing);
      expect(changed.single.title, 'Lviv again');
    });
  });

  group('who can see the trip', () {
    testWidgets('choosing a level changes it through the API and reports the trip', (tester) async {
      await open(tester, tripId: FakeApiClient.odesaId);
      expect(selected(tester, TripAccessLevel.private), isTrue);

      await tapAndSettle(tester, find.byKey(const ValueKey('access-public')));

      expect(api.levels, [TripAccessLevel.public]);
      expect(changed.single.accessLevel, TripAccessLevel.public);
      expect(selected(tester, TripAccessLevel.public), isTrue);
    });

    testWidgets('choosing the current level asks nothing of the API', (tester) async {
      await open(tester, tripId: FakeApiClient.odesaId);

      await tapAndSettle(tester, find.byKey(const ValueKey('access-private')));

      expect(api.levels, isEmpty);
    });

    testWidgets('a refusal of the server is shown and the level stays', (tester) async {
      api.failure = const ApiException('You do not have permission to modify this trip', statusCode: 403);
      await open(tester, tripId: FakeApiClient.odesaId);

      await tapAndSettle(tester, find.byKey(const ValueKey('access-public')));

      expect(find.text('You do not have permission to modify this trip'), findsOneWidget);
      expect(selected(tester, TripAccessLevel.private), isTrue);
      expect(changed, isEmpty);
    });

    testWidgets('Copy link is offered only for a trip shared by link', (tester) async {
      await open(tester, tripId: FakeApiClient.odesaId);
      expect(find.text('Copy link'), findsNothing);

      await tapAndSettle(tester, find.byKey(const ValueKey('access-byLink')));
      expect(find.text('Copy link'), findsOneWidget);

      await tapAndSettle(tester, find.byKey(const ValueKey('access-public')));
      expect(find.text('Copy link'), findsNothing);
    });

    testWidgets('Copy link puts the guest page of the web client on the clipboard', (tester) async {
      String? copied;
      tester.binding.defaultBinaryMessenger.setMockMethodCallHandler(SystemChannels.platform, (call) async {
        if (call.method == 'Clipboard.setData') {
          copied = (call.arguments as Map<Object?, Object?>)['text'] as String?;
        }

        return null;
      });
      addTearDown(
        () => tester.binding.defaultBinaryMessenger.setMockMethodCallHandler(SystemChannels.platform, null),
      );
      await open(tester);

      await tapAndSettle(tester, find.text('Copy link'));

      expect(copied, 'https://web.example/shared/demo-lviv');
      expect(find.text('Link copied'), findsOneWidget);
    });
  });

  test('a trip link is the same with and without a slash after the web address', () {
    expect(AppConfig.sharedTripLink('http://localhost:5200', 'abc'), 'http://localhost:5200/shared/abc');
    expect(AppConfig.sharedTripLink('http://localhost:5200/', 'abc'), 'http://localhost:5200/shared/abc');
  });
}
