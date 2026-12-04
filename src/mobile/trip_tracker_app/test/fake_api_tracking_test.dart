import 'package:flutter_test/flutter_test.dart';
import 'package:trip_tracker_app/core/api/fake_api_client.dart';
import 'package:trip_tracker_app/core/tracking/track_point.dart';

TrackPoint _point(String id, double latitude, int minute) => TrackPoint(
      clientPointId: id,
      tripId: FakeApiClient.odesaId,
      latitude: latitude,
      longitude: 30.73,
      recordedAt: DateTime.utc(2026, 8, 1, 10, minute),
    );

void main() {
  test('in the demo, uploaded points show up in the route and its summary', () async {
    final api = FakeApiClient(delay: Duration.zero);

    await api.uploadTrackPoints(FakeApiClient.odesaId, [_point('b', 46.49, 10), _point('a', 46.48, 0)]);
    await api.uploadTrackPoints(FakeApiClient.odesaId, [_point('a', 46.48, 0)]);

    final route = await api.getRoute(FakeApiClient.odesaId, simplified: true);
    final summary = await api.getRouteSummary(FakeApiClient.odesaId);
    expect(route.map((p) => p.latitude), [46.48, 46.49]);
    expect(summary.pointCount, 2);
    expect(summary.distanceKm, closeTo(1.112, 0.001));
    expect(summary.startedAt, DateTime.utc(2026, 8, 1, 10));
  });

  test('the demo route lists are not shared between clients', () async {
    final first = FakeApiClient(delay: Duration.zero);
    await first.uploadTrackPoints(FakeApiClient.odesaId, [_point('a', 46.48, 0)]);

    final second = FakeApiClient(delay: Duration.zero);

    expect(await second.getRoute(FakeApiClient.odesaId), isEmpty);
  });

  test('finishRecording is remembered', () async {
    final api = FakeApiClient(delay: Duration.zero);

    await api.finishRecording(FakeApiClient.lvivId);

    expect(api.finished, [FakeApiClient.lvivId]);
  });
}
