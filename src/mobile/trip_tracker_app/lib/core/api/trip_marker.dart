/// What kind of place a marker points at. Mirrors `MarkerCategory` of the Markers module.
enum MarkerCategory {
  other,
  sight,
  food,
  accommodation,
  nature,
  transport;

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
  });

  factory TripMarker.fromJson(Map<String, dynamic> json) => TripMarker(
        id: json['id'] as String,
        title: json['title'] as String,
        description: json['description'] as String?,
        category: MarkerCategory.fromJson(json['category']),
        latitude: (json['latitude'] as num).toDouble(),
        longitude: (json['longitude'] as num).toDouble(),
      );

  final String id;
  final String title;
  final String? description;
  final MarkerCategory category;
  final double latitude;
  final double longitude;
}
