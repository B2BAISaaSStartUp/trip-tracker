/// One reading of the device position.
class GeoPosition {
  const GeoPosition({
    required this.latitude,
    required this.longitude,
    required this.timestamp,
    this.altitude,
    this.accuracy,
  });

  final double latitude;
  final double longitude;

  /// Meters above sea level, if the device reports it.
  final double? altitude;

  /// Horizontal accuracy in meters, if the device reports it.
  final double? accuracy;

  final DateTime timestamp;
}

/// The device position could not be read; [message] can be shown to the user.
class LocationUnavailableException implements Exception {
  const LocationUnavailableException(this.message);

  final String message;

  @override
  String toString() => 'LocationUnavailableException: $message';
}

/// Reads the device position. Asks for permission when needed.
abstract interface class LocationService {
  /// Throws [LocationUnavailableException] when location is off or permission is denied.
  Future<GeoPosition> getCurrentPosition();
}
