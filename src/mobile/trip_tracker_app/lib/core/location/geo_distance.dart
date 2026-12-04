import 'dart:math' as math;

/// Mean Earth radius; the server's Tracking module uses the same value.
const double earthRadiusMeters = 6371000;

/// Great-circle distance between two points in meters (haversine).
double distanceMeters(double lat1, double lon1, double lat2, double lon2) {
  double rad(double degrees) => degrees * math.pi / 180;

  final dLat = rad(lat2 - lat1);
  final dLon = rad(lon2 - lon1);
  final h = math.sin(dLat / 2) * math.sin(dLat / 2) +
      math.cos(rad(lat1)) * math.cos(rad(lat2)) * math.sin(dLon / 2) * math.sin(dLon / 2);
  return 2 * earthRadiusMeters * math.asin(math.sqrt(math.min(1, h)));
}
