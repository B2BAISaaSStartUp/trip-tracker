import '../location/geo_distance.dart';
import '../location/location_service.dart';

/// What [TrackPointFilter] decided about one position.
enum PointDecision {
  /// Becomes a route point.
  accepted,

  /// Closer than [TrackPointFilter.minDistanceMeters] to the last accepted point.
  tooClose,

  /// Less accurate than [TrackPointFilter.maxAccuracyMeters].
  inaccurate,
}

/// Decides which positions become route points: one point every 50 m at least, and none with a GPS error over
/// 150 m (laboratory work No. 2). Keeps the last accepted position, so use one filter per recording.
class TrackPointFilter {
  static const double minDistanceMeters = 50;
  static const double maxAccuracyMeters = 150;

  GeoPosition? _last;

  PointDecision check(GeoPosition position) {
    final accuracy = position.accuracy;
    if (accuracy != null && accuracy > maxAccuracyMeters) {
      return PointDecision.inaccurate;
    }

    final last = _last;
    if (last != null &&
        distanceMeters(last.latitude, last.longitude, position.latitude, position.longitude) < minDistanceMeters) {
      return PointDecision.tooClose;
    }

    _last = position;
    return PointDecision.accepted;
  }
}
