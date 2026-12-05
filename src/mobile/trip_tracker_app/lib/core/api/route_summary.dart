/// Statistics of a trip's recorded route. Mirrors `TrackSummaryDto` of the Tracking module.
class RouteSummary {
  const RouteSummary({
    required this.distanceKm,
    required this.pointCount,
    this.startedAt,
    this.endedAt,
    this.movingSeconds = 0,
  });

  factory RouteSummary.fromJson(Map<String, dynamic> json) => RouteSummary(
        distanceKm: (json['distanceKm'] as num).toDouble(),
        pointCount: json['pointCount'] as int,
        startedAt: _date(json['startedAt']),
        endedAt: _date(json['endedAt']),
        movingSeconds: (json['movingSeconds'] as num?)?.toInt() ?? 0,
      );

  static DateTime? _date(Object? value) => value is String ? DateTime.parse(value) : null;

  static const empty = RouteSummary(distanceKm: 0, pointCount: 0);

  /// A gap between points up to this long always counts as moving (same rule as the server).
  static const maxGapWithoutPause = Duration(minutes: 10);

  /// A longer gap still counts as moving at this average speed or faster, for example in a metro without GPS.
  static const minMovingSpeedKmh = 1.0;

  /// Length through every stored point.
  final double distanceKm;
  final int pointCount;

  /// When the first and the last points were recorded; null for an empty route.
  final DateTime? startedAt;
  final DateTime? endedAt;

  /// Time on the move, without pauses such as the night between two recordings.
  final int movingSeconds;

  /// "4.2 km", or "850 m" below one kilometer.
  String get distanceLabel =>
      distanceKm < 1 ? '${(distanceKm * 1000).round()} m' : '${distanceKm.toStringAsFixed(1)} km';

  /// Time on the move.
  Duration get duration => Duration(seconds: movingSeconds);

  /// "2 d 3 h", "1 h 35 min", "12 min", or "under 1 min".
  String get durationLabel {
    final total = duration.inMinutes;
    if (total < 1) {
      return 'under 1 min';
    }

    final days = total ~/ (24 * 60);
    final hours = total % (24 * 60) ~/ 60;
    final minutes = total % 60;
    if (days > 0) {
      return hours == 0 ? '$days d' : '$days d $hours h';
    }

    if (hours == 0) {
      return '$minutes min';
    }

    return minutes == 0 ? '$hours h' : '$hours h $minutes min';
  }
}
