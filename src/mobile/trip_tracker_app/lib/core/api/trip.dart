import 'trip_marker.dart';

/// Who can see a trip. Mirrors `TripAccessLevel` in the server's SharedKernel.
enum TripAccessLevel {
  private('Private', 'Private'),
  byLink('By link', 'ByLink'),
  public('Public', 'Public');

  const TripAccessLevel(this.label, this.apiName);

  /// Text shown to the user.
  final String label;

  /// The name the API uses in requests.
  final String apiName;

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
    this.shareToken,
  });

  factory Trip.fromJson(Map<String, dynamic> json) => Trip(
        id: json['id'] as String,
        title: json['title'] as String,
        description: json['description'] as String?,
        startDate: DateTime.parse(json['startDate'] as String),
        endDate: DateTime.parse(json['endDate'] as String),
        accessLevel: TripAccessLevel.fromJson(json['accessLevel']),
        shareToken: json['shareToken'] as String?,
      );

  final String id;
  final String title;
  final String? description;

  /// Calendar dates without a time (the server sends `"2026-07-12"`).
  final DateTime startDate;
  final DateTime endDate;

  final TripAccessLevel accessLevel;

  /// The secret of the trip's guest link. The API sends it to the owner only.
  final String? shareToken;
}

/// What the user fills in to create a trip or change one. The same fields go to the API in both cases (the server
/// replaces every field when it changes a trip).
class TripDraft {
  const TripDraft({
    required this.title,
    required this.startDate,
    required this.endDate,
    this.description,
  });

  /// The API's limits (`TripTitle.MaxLength` and `Trip.DescriptionMaxLength` of the Trips module).
  static const titleMaxLength = 200;
  static const descriptionMaxLength = 4000;

  final String title;
  final String? description;

  /// Calendar dates; only the date part is sent.
  final DateTime startDate;
  final DateTime endDate;

  Map<String, Object?> toJson() => {
        'title': title,
        // Sent even when empty: changing a trip replaces every field, so null clears the description.
        'description': description,
        'startDate': MarkerDraft.formatDate(startDate),
        'endDate': MarkerDraft.formatDate(endDate),
      };
}
