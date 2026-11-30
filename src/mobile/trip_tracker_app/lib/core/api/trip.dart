/// Who can see a trip. Mirrors `TripAccessLevel` in the server's SharedKernel.
enum TripAccessLevel {
  private('Private'),
  byLink('By link'),
  public('Public');

  const TripAccessLevel(this.label);

  /// Text shown to the user.
  final String label;

  /// Reads the value the API sends: a name (`"ByLink"`) or a number (`1`).
  static TripAccessLevel fromJson(Object? value) => switch (value) {
        'Private' || 0 => TripAccessLevel.private,
        'ByLink' || 1 => TripAccessLevel.byLink,
        'Public' || 2 => TripAccessLevel.public,
        _ => throw FormatException('Unknown trip access level: $value'),
      };
}

/// A trip as the app shows it. Mirrors the fields of `TripDto` it needs.
class Trip {
  const Trip({
    required this.id,
    required this.title,
    required this.startDate,
    required this.endDate,
    required this.accessLevel,
    this.description,
  });

  factory Trip.fromJson(Map<String, dynamic> json) => Trip(
        id: json['id'] as String,
        title: json['title'] as String,
        description: json['description'] as String?,
        startDate: DateTime.parse(json['startDate'] as String),
        endDate: DateTime.parse(json['endDate'] as String),
        accessLevel: TripAccessLevel.fromJson(json['accessLevel']),
      );

  final String id;
  final String title;
  final String? description;

  /// Calendar dates without a time (the server sends `"2026-07-12"`).
  final DateTime startDate;
  final DateTime endDate;

  final TripAccessLevel accessLevel;
}
