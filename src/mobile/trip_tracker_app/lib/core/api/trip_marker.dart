/// What kind of place a marker points at (FR-14). Mirrors `MarkerCategory` of the Markers module,
/// in the same order, so a number from the API maps to the same value.
enum MarkerCategory {
  other,
  lodging,
  food,
  landmark,
  nature;

  /// Reads the value the API sends: a name (`"Food"`) or a number (`2`).
  static MarkerCategory fromJson(Object? value) {
    if (value is int && value >= 0 && value < MarkerCategory.values.length) {
      return MarkerCategory.values[value];
    }

    if (value is String) {
      for (final category in MarkerCategory.values) {
        if (category.name.toLowerCase() == value.toLowerCase()) {
          return category;
        }
      }
    }

    return MarkerCategory.other;
  }
}

/// A place marked on a trip's map. Mirrors `MarkerDto` of the Markers module.
class TripMarker {
  const TripMarker({
    required this.id,
    required this.title,
    required this.category,
    required this.latitude,
    required this.longitude,
    this.description,
    this.visitDate,
  });

  factory TripMarker.fromJson(Map<String, dynamic> json) => TripMarker(
        id: json['id'] as String,
        title: json['title'] as String,
        description: json['description'] as String?,
        category: MarkerCategory.fromJson(json['category']),
        latitude: (json['latitude'] as num).toDouble(),
        longitude: (json['longitude'] as num).toDouble(),
        visitDate: _readDate(json['visitDate']),
      );

  /// The API sends the visit date as `yyyy-MM-dd` or null.
  static DateTime? _readDate(Object? value) => value is String ? DateTime.tryParse(value) : null;

  final String id;
  final String title;
  final String? description;
  final MarkerCategory category;
  final double latitude;
  final double longitude;

  /// Day the place was visited; only the date part is meaningful.
  final DateTime? visitDate;
}

/// What the user fills in to create a marker or change one. The same fields go to the API in both cases (the
/// server replaces every field when it changes a marker).
class MarkerDraft {
  const MarkerDraft({
    required this.title,
    required this.category,
    required this.latitude,
    required this.longitude,
    this.description,
    this.visitDate,
  });

  /// The API's limits (`CreateMarkerRequest`).
  static const titleMaxLength = 200;
  static const descriptionMaxLength = 2000;

  final String title;
  final String? description;
  final MarkerCategory category;
  final double latitude;
  final double longitude;
  final DateTime? visitDate;

  Map<String, Object?> toJson() => {
        'title': title,
        'description': description,
        'category': categoryName(category),
        'latitude': latitude,
        'longitude': longitude,
        // Sent even when empty: changing a marker replaces every field, so null clears the date.
        'visitDate': visitDate == null ? null : formatDate(visitDate!),
      };

  /// The name the API uses for a category in requests: `Lodging`, `Food`, `Landmark`, `Nature`, `Other`.
  static String categoryName(MarkerCategory category) =>
      category.name[0].toUpperCase() + category.name.substring(1);

  /// `2026-07-12`: the date as the API and the form show it.
  static String formatDate(DateTime date) =>
      '${date.year.toString().padLeft(4, '0')}-${date.month.toString().padLeft(2, '0')}-${date.day.toString().padLeft(2, '0')}';
}
