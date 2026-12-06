/// A photo of a trip, attached to one of its markers or only in the gallery. Mirrors `PhotoDto` of the Photos module.
class TripPhoto {
  const TripPhoto({
    required this.id,
    required this.tripId,
    required this.fileName,
    required this.sizeBytes,
    required this.uploadedAt,
    this.markerId,
    this.width,
    this.height,
    this.hasThumbnail = false,
  });

  factory TripPhoto.fromJson(Map<String, dynamic> json) => TripPhoto(
        id: json['id'] as String,
        tripId: json['tripId'] as String,
        markerId: json['markerId'] as String?,
        fileName: json['fileName'] as String,
        sizeBytes: (json['sizeBytes'] as num).toInt(),
        width: (json['width'] as num?)?.toInt(),
        height: (json['height'] as num?)?.toInt(),
        hasThumbnail: json['hasThumbnail'] as bool? ?? false,
        uploadedAt: DateTime.parse(json['uploadedAt'] as String),
      );

  final String id;
  final String tripId;

  /// The marker the photo is pinned to; null for a photo that is only in the trip gallery.
  final String? markerId;

  final String fileName;
  final int sizeBytes;
  final int? width;
  final int? height;

  /// Whether the server made a small copy; without it the original is shown.
  final bool hasThumbnail;

  final DateTime uploadedAt;
}
