import 'package:flutter_test/flutter_test.dart';
import 'package:trip_tracker_app/core/api/route_summary.dart';

RouteSummary _moving(Duration duration, {double km = 4.2}) =>
    RouteSummary(distanceKm: km, pointCount: 10, movingSeconds: duration.inSeconds);

void main() {
  test('the duration is the time on the move the server reports, not the span of the route', () {
    final summary = RouteSummary.fromJson({
      'distanceKm': 8.0,
      'pointCount': 300,
      'startedAt': '2026-07-12T09:00:00+00:00',
      'endedAt': '2026-07-13T11:00:00+00:00',
      'movingSeconds': 7200,
    });

    expect(summary.duration, const Duration(hours: 2));
    expect(summary.durationLabel, '2 h');
  });

  test('an older server without movingSeconds gives no duration rather than a wrong one', () {
    final summary = RouteSummary.fromJson({'distanceKm': 1.0, 'pointCount': 2, 'startedAt': null, 'endedAt': null});

    expect(summary.duration, Duration.zero);
  });

  test('the duration reads as days, hours and minutes', () {
    expect(_moving(const Duration(days: 2, hours: 1, minutes: 20)).durationLabel, '2 d 1 h');
    expect(_moving(const Duration(days: 1)).durationLabel, '1 d');
    expect(_moving(const Duration(hours: 1, minutes: 35)).durationLabel, '1 h 35 min');
    expect(_moving(const Duration(hours: 2)).durationLabel, '2 h');
    expect(_moving(const Duration(minutes: 12, seconds: 40)).durationLabel, '12 min');
    expect(_moving(const Duration(seconds: 30)).durationLabel, 'under 1 min');
  });

  test('an empty route lasts nothing', () {
    expect(RouteSummary.empty.duration, Duration.zero);
  });

  test('the length reads in meters below a kilometer and in kilometers above', () {
    expect(_moving(Duration.zero, km: 0.85).distanceLabel, '850 m');
    expect(_moving(Duration.zero, km: 4.215).distanceLabel, '4.2 km');
  });
}
