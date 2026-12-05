import 'dart:async';

import 'package:fake_async/fake_async.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:trip_tracker_app/core/api/api_exception.dart';
import 'package:trip_tracker_app/core/api/fake_api_client.dart';
import 'package:trip_tracker_app/core/api/upload_result.dart';
import 'package:trip_tracker_app/core/location/geo_distance.dart';
import 'package:trip_tracker_app/core/location/location_service.dart';
import 'package:trip_tracker_app/core/tracking/track_point.dart';
import 'package:trip_tracker_app/core/tracking/track_point_buffer.dart';
import 'package:trip_tracker_app/core/tracking/track_recorder.dart';

const _trip = 'trip-1';
const _metersPerDegree = earthRadiusMeters * 3.141592653589793 / 180;

/// Positions come from the test through [controller].
class _FakeLocation implements LocationService {
  final controller = StreamController<GeoPosition>();
  double? distanceFilter;

  @override
  Future<GeoPosition> getCurrentPosition() => throw UnimplementedError();

  @override
  Stream<GeoPosition> watchPosition({required double distanceFilterMeters}) {
    distanceFilter = distanceFilterMeters;
    return controller.stream;
  }
}

/// The buffer contract in memory: oldest first, one point per id.
class _MemoryBuffer implements TrackPointBuffer {
  final points = <TrackPoint>[];

  @override
  Future<void> add(TrackPoint point) async {
    if (!points.any((p) => p.clientPointId == point.clientPointId)) {
      points.add(point);
    }
  }

  @override
  Future<List<TrackPoint>> peekBatch(String tripId, {int limit = 500}) async =>
      (points.where((p) => p.tripId == tripId).toList()..sort((a, b) => a.recordedAt.compareTo(b.recordedAt)))
          .take(limit)
          .toList();

  @override
  Future<void> remove(Iterable<String> clientPointIds) async {
    final ids = clientPointIds.toSet();
    points.removeWhere((p) => ids.contains(p.clientPointId));
  }

  @override
  Future<int> count({String? tripId}) async => points.where((p) => tripId == null || p.tripId == tripId).length;
}

/// The server cannot be reached.
class _OfflineApi extends FakeApiClient {
  _OfflineApi() : super(delay: Duration.zero);

  @override
  Future<UploadResult> uploadTrackPoints(String tripId, List<TrackPoint> points) async =>
      throw const ApiException('Cannot reach the server. Check the connection and try again.');
}

/// The server rejects the point with id [rejectedId] and stores the rest.
class _RejectingApi extends FakeApiClient {
  _RejectingApi(this.rejectedId) : super(delay: Duration.zero);

  final String rejectedId;

  @override
  Future<UploadResult> uploadTrackPoints(String tripId, List<TrackPoint> points) async {
    final valid = [for (final p in points) if (p.clientPointId != rejectedId) p];
    final stored = await super.uploadTrackPoints(tripId, valid);
    final index = points.indexWhere((p) => p.clientPointId == rejectedId);
    return UploadResult(
      received: points.length,
      stored: stored.stored,
      duplicates: stored.duplicates,
      rejected: [
        if (index >= 0)
          RejectedPoint(
            index: index,
            clientPointId: rejectedId,
            code: 'tracking.point.time.in.future',
            message: 'RecordedAt must not be in the future',
          ),
      ],
    );
  }
}

/// The first upload reaches the server, but its answer is lost; later uploads work.
class _LostAnswerApi extends FakeApiClient {
  _LostAnswerApi() : super(delay: Duration.zero);

  bool _lost = false;

  @override
  Future<UploadResult> uploadTrackPoints(String tripId, List<TrackPoint> points) async {
    final result = await super.uploadTrackPoints(tripId, points);
    if (!_lost) {
      _lost = true;
      throw const ApiException('Cannot reach the server. Check the connection and try again.');
    }
    return result;
  }
}

/// A position [north] meters north of a fixed start, [second] seconds after 9:00.
GeoPosition _at(double north, {double accuracy = 5, int second = 0}) => GeoPosition(
      latitude: 50.45 + north / _metersPerDegree,
      longitude: 30.52,
      accuracy: accuracy,
      timestamp: DateTime.utc(2026, 7, 12, 9).add(Duration(seconds: second)),
    );

/// Lets the stream events, buffer writes and fake network calls run.
Future<void> _settle() async {
  for (var i = 0; i < 20; i++) {
    await Future<void>.delayed(Duration.zero);
  }
}

void main() {
  late _FakeLocation location;
  late _MemoryBuffer buffer;
  late FakeApiClient api;
  var ids = 0;

  TrackRecorder recorder({FakeApiClient? using, int batchSize = 500}) => TrackRecorder(
        api: using ?? api,
        location: location,
        buffer: buffer,
        batchSize: batchSize,
        newPointId: () => 'p${ids++}',
      );

  setUp(() {
    location = _FakeLocation();
    buffer = _MemoryBuffer();
    api = FakeApiClient(delay: Duration.zero);
    ids = 0;
  });

  test('records one point per 50 m and drops inaccurate positions', () async {
    final r = recorder()..start(_trip);

    location.controller
      ..add(_at(0))
      ..add(_at(20, second: 10)) // too close
      ..add(_at(100, second: 20))
      ..add(_at(200, accuracy: 300, second: 30)) // GPS error over 150 m
      ..add(_at(200, second: 40));
    await _settle();

    expect(location.distanceFilter, 50);
    expect(r.status, RecorderStatus.recording);
    expect(await buffer.count(tripId: _trip), 3);
    expect(r.track, hasLength(3));
    expect(r.skipped, 2);
    r.dispose();
  });

  test('every accepted point is in the buffer before any network request', () async {
    final r = recorder()..start(_trip);
    location.controller
      ..add(_at(0))
      ..add(_at(100, second: 10));
    await _settle();

    expect(await buffer.count(tripId: _trip), 2);
    expect(api.uploaded, isEmpty);
    expect(api.finished, isEmpty);
    r.dispose();
  });

  test('a point the server rejects does not hold back the others', () async {
    final rejecting = _RejectingApi('p1');
    final r = recorder(using: rejecting)..start(_trip);
    location.controller
      ..add(_at(0))
      ..add(_at(100, second: 10))
      ..add(_at(200, second: 20));
    await _settle();

    final report = await r.stop();

    expect(report.ok, isTrue);
    expect(report.stored, 2);
    expect(report.rejected, 1);
    expect(rejecting.uploaded.keys, unorderedEquals(['p0', 'p2']));
    expect(rejecting.finished, [_trip]);
    expect(await buffer.count(), 0);
  });

  test('resending after a lost answer does not store a point twice', () async {
    final lost = _LostAnswerApi();
    final r = recorder(using: lost)..start(_trip);
    location.controller
      ..add(_at(0))
      ..add(_at(100, second: 10));
    await _settle();

    final firstTry = await r.stop();
    final retry = await r.sync(_trip, finish: true);

    expect(firstTry.ok, isFalse);
    expect(retry.stored, 0);
    expect(retry.duplicates, 2);
    expect(retry.finished, isTrue);
    expect(lost.uploaded, hasLength(2));
    expect(lost.routes[_trip], hasLength(2));
    expect(await buffer.count(), 0);
  });

  test('stop sends every buffered point in batches and finishes the route', () async {
    final r = recorder(batchSize: 2)..start(_trip);
    for (var i = 0; i < 5; i++) {
      location.controller.add(_at(i * 100.0, second: i));
    }
    await _settle();

    final report = await r.stop();

    expect(report.ok, isTrue);
    expect(report.stored, 5);
    expect(report.finished, isTrue);
    expect(api.uploaded, hasLength(5));
    expect(api.finished, [_trip]);
    expect(await buffer.count(), 0);
    expect(r.status, RecorderStatus.idle);
    expect(location.controller.hasListener, isFalse);
  });

  test('stop without a network keeps the points on the phone and does not finish', () async {
    final offline = _OfflineApi();
    final r = recorder(using: offline)..start(_trip);
    location.controller
      ..add(_at(0))
      ..add(_at(100, second: 10));
    await _settle();

    final report = await r.stop();

    expect(report.ok, isFalse);
    expect(report.finished, isFalse);
    expect(offline.finished, isEmpty);
    expect(await buffer.count(tripId: _trip), 2);
    expect(r.error, contains('Cannot reach the server'));
    expect(r.status, RecorderStatus.idle);
  });

  test('a later manual sync sends what waited for the network and finishes then', () async {
    final r = recorder()..start(_trip);
    location.controller.add(_at(0));
    await _settle();
    await buffer.add(TrackPoint(
      clientPointId: 'waited',
      tripId: _trip,
      latitude: 50.46,
      longitude: 30.52,
      recordedAt: DateTime.utc(2026, 7, 12, 8),
    ));
    await r.stop();
    api.finished.clear();

    await buffer.add(TrackPoint(
      clientPointId: 'late',
      tripId: _trip,
      latitude: 50.47,
      longitude: 30.52,
      recordedAt: DateTime.utc(2026, 7, 12, 10),
    ));
    final report = await r.sync(_trip, finish: true);

    expect(report.stored, 1);
    expect(api.finished, [_trip]);
    expect(await buffer.count(), 0);
  });

  test('while recording, the buffer is synced every 5 minutes without finishing the route', () {
    fakeAsync((async) {
      final r = recorder()..start(_trip);
      location.controller
        ..add(_at(0))
        ..add(_at(100, second: 10));
      async.flushMicrotasks();

      async.elapse(const Duration(minutes: 4));
      expect(api.uploaded, isEmpty);

      async.elapse(const Duration(minutes: 1));
      expect(api.uploaded, hasLength(2));
      expect(api.finished, isEmpty);
      expect(r.lastSyncAt, isNotNull);

      location.controller.add(_at(200, second: 400));
      async.elapse(const Duration(minutes: 5));
      expect(api.uploaded, hasLength(3));

      r.dispose();
    });
  });

  test('a location error ends the recording and keeps what was buffered', () async {
    final r = recorder()..start(_trip);
    location.controller.add(_at(0));
    await _settle();

    location.controller.addError(const LocationUnavailableException('Location permission was denied.'));
    await _settle();

    expect(r.status, RecorderStatus.idle);
    expect(r.error, 'Location permission was denied.');
    expect(await buffer.count(tripId: _trip), 1);
  });

  test('start while recording does nothing', () async {
    final r = recorder()..start(_trip);

    r.start('another-trip');

    expect(r.tripId, _trip);
    r.dispose();
  });
}
