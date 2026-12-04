import 'package:flutter_test/flutter_test.dart';
import 'package:trip_tracker_app/core/location/geo_distance.dart';
import 'package:trip_tracker_app/core/location/location_service.dart';
import 'package:trip_tracker_app/core/tracking/track_point_filter.dart';

const _metersPerDegree = earthRadiusMeters * 3.141592653589793 / 180;

/// A position [north] meters north of a fixed start.
GeoPosition _at(double north, {double? accuracy = 5}) => GeoPosition(
      latitude: 50.45 + north / _metersPerDegree,
      longitude: 30.52,
      accuracy: accuracy,
      timestamp: DateTime.utc(2026, 7, 12, 9),
    );

void main() {
  test('the first position is accepted', () {
    expect(TrackPointFilter().check(_at(0)), PointDecision.accepted);
  });

  test('a position closer than 50 m to the last accepted one is skipped', () {
    final filter = TrackPointFilter()..check(_at(0));

    expect(filter.check(_at(30)), PointDecision.tooClose);
    expect(filter.check(_at(49)), PointDecision.tooClose);
  });

  test('a position 50 m or more away is accepted and becomes the new reference', () {
    final filter = TrackPointFilter()..check(_at(0));

    expect(filter.check(_at(60)), PointDecision.accepted);
    expect(filter.check(_at(90)), PointDecision.tooClose);
    expect(filter.check(_at(120)), PointDecision.accepted);
  });

  test('skipped positions do not move the reference, so slow walking still records a point every 50 m', () {
    final filter = TrackPointFilter()..check(_at(0));

    expect(filter.check(_at(20)), PointDecision.tooClose);
    expect(filter.check(_at(40)), PointDecision.tooClose);
    expect(filter.check(_at(55)), PointDecision.accepted);
  });

  test('a position with an error over 150 m is dropped, also as the first one', () {
    final filter = TrackPointFilter();

    expect(filter.check(_at(0, accuracy: 151)), PointDecision.inaccurate);
    expect(filter.check(_at(0, accuracy: 150)), PointDecision.accepted);
  });

  test('a position without a reported accuracy is accepted', () {
    expect(TrackPointFilter().check(_at(0, accuracy: null)), PointDecision.accepted);
  });

  test('distanceMeters gives about 1112 m for a hundredth of a degree of latitude', () {
    expect(distanceMeters(50, 30, 50.01, 30), closeTo(1111.95, 0.1));
  });
}
