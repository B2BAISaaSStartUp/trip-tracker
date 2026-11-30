/// One GPS point waiting in the local buffer to be sent to the server.
/// Mirrors `TrackPointRequest` of the Tracking module.
class TrackPoint {
  const TrackPoint({
    required this.clientPointId,
    required this.tripId,
    required this.latitude,
    required this.longitude,
    required this.recordedAt,
    this.altitude,
    this.accuracy,
  });

  /// Id given on the device when the point is recorded. The server stores a point once per id,
  /// so a batch can be resent after a lost response (NFR-08).
  final String clientPointId;

  final String tripId;
  final double latitude;
  final double longitude;
  final double? altitude;
  final double? accuracy;
  final DateTime recordedAt;

  /// Body of one point in `POST /api/trips/{tripId}/track/points`.
  Map<String, Object?> toJson() => {
        'clientPointId': clientPointId,
        'latitude': latitude,
        'longitude': longitude,
        'altitude': altitude,
        'accuracy': accuracy,
        'recordedAt': recordedAt.toUtc().toIso8601String(),
      };
}
