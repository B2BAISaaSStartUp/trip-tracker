/// One point of a trip's recorded route, as the map draws it. Mirrors `TrackPointDto` of the Tracking module.
class RoutePoint {
  const RoutePoint({required this.latitude, required this.longitude, required this.recordedAt});

  factory RoutePoint.fromJson(Map<String, dynamic> json) => RoutePoint(
        latitude: (json['latitude'] as num).toDouble(),
        longitude: (json['longitude'] as num).toDouble(),
        recordedAt: DateTime.parse(json['recordedAt'] as String),
      );

  final double latitude;
  final double longitude;
  final DateTime recordedAt;
}
