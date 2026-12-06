import 'dart:typed_data';

import 'package:material_ui/material_ui.dart';

import '../../core/api/api_client.dart';
import '../../core/api/trip_photo.dart';
import '../../theme/app_colors.dart';

/// Images already loaded, by photo and size, so scrolling back does not download them again.
final Map<String, Future<Uint8List>> _cache = {};

/// Loads the image of [photo] once per app run. A failed load is forgotten, so the next view tries again.
Future<Uint8List> loadPhotoImage(ApiClient api, TripPhoto photo, {required bool thumbnail}) {
  final key = '${photo.id}/${thumbnail && photo.hasThumbnail}';
  return _cache.putIfAbsent(key, () {
    final loading = api.getPhotoBytes(photo.tripId, photo.id, thumbnail: thumbnail && photo.hasThumbnail);
    loading.catchError((Object _) {
      _cache.remove(key);
      return Uint8List(0);
    });
    return loading;
  });
}

/// Drops [photo] from the image cache after it was deleted.
void forgetPhotoImage(TripPhoto photo) => _cache.removeWhere((key, _) => key.startsWith('${photo.id}/'));

/// A square preview of a photo, loaded through the API (with the user's token).
class PhotoThumbnail extends StatelessWidget {
  const PhotoThumbnail({super.key, required this.api, required this.photo, this.size = 88, this.onTap});

  final ApiClient api;
  final TripPhoto photo;
  final double size;
  final VoidCallback? onTap;

  @override
  Widget build(BuildContext context) {
    return Semantics(
      button: onTap != null,
      label: photo.fileName,
      child: GestureDetector(
        onTap: onTap,
        child: ClipRRect(
          borderRadius: BorderRadius.circular(14),
          child: SizedBox.square(
            dimension: size,
            child: FutureBuilder<Uint8List>(
              future: loadPhotoImage(api, photo, thumbnail: true),
              builder: (context, snapshot) {
                final bytes = snapshot.data;
                if (bytes != null && bytes.isNotEmpty) {
                  return Image.memory(bytes, fit: BoxFit.cover, gaplessPlayback: true);
                }

                // A still placeholder while loading: a spinner per photo would keep the gallery animating.
                return ColoredBox(
                  color: AppColors.glassDark,
                  child: Center(
                    child: Icon(
                      snapshot.hasError || (bytes != null && bytes.isEmpty)
                          ? Icons.broken_image_outlined
                          : Icons.image_outlined,
                      color: AppColors.textMuted,
                    ),
                  ),
                );
              },
            ),
          ),
        ),
      ),
    );
  }
}
