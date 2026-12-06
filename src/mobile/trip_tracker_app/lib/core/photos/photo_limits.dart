/// Limits of FR-16, the same as the server's `PhotoLimits`. Checked on the phone first, so a photo the server
/// would refuse is not uploaded at all.
abstract final class PhotoLimits {
  /// Largest photo, 15 MB.
  static const maxFileBytes = 15 * 1024 * 1024;

  /// Most photos pinned to one marker.
  static const maxPerMarker = 20;

  /// Formats the server accepts: JPEG, PNG and HEIC (HEIF).
  static const extensions = {'jpg', 'jpeg', 'png', 'heic', 'heif'};

  /// Why [name] of [sizeBytes] cannot be uploaded, or null when it can.
  static String? problemWith(String name, int sizeBytes) {
    final dot = name.lastIndexOf('.');
    final extension = dot < 0 ? '' : name.substring(dot + 1).toLowerCase();
    if (!extensions.contains(extension)) {
      return '$name: only JPEG, PNG or HEIC photos can be added';
    }

    if (sizeBytes > maxFileBytes) {
      return '$name: the photo is larger than 15 MB';
    }

    return null;
  }
}
