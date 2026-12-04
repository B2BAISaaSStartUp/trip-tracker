/// Statistics of a trip's recorded route. Mirrors `TrackSummaryDto` of the Tracking module.
class RouteSummary {
  const RouteSummary({required this.distanceKm, required this.pointCount, this.startedAt, this.endedAt});

  factory RouteSummary.fromJson(Map<String, dynamic> json) => RouteSummary(
        distanceKm: (json['distanceKm'] as num).toDouble(),
        pointCount: json['pointCount'] as int,
        startedAt: _date(json['startedAt']),
        endedAt: _date(json['endedAt']),
      );

  static DateTime? _date(Object? value) => value is String ? DateTime.parse(value) : null;

  static const empty = RouteSummary(distanceKm: 0, pointCount: 0);

  /// Length through every stored point.
  final double distanceKm;
  final int pointCount;

  /// When the first and the last points were recorded; null for an empty route.
  final DateTime? startedAt;
  final DateTime? endedAt;

  /// "4.2 km", or "850 m" below one kilometer.
  String get distanceLabel =>
      distanceKm < 1 ? '${(distanceKm * 1000).round()} m' : '${distanceKm.toStringAsFixed(1)} km';
}
