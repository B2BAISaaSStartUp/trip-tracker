import 'package:image_picker/image_picker.dart';

import 'photo_picker.dart';
import 'picked_photo.dart';

/// [PhotoPicker] on top of the `image_picker` plugin. On Android 13 and newer the gallery opens in the system photo
/// picker, which needs no storage permission.
class ImagePickerPhotoPicker implements PhotoPicker {
  ImagePickerPhotoPicker({ImagePicker? picker}) : _picker = picker ?? ImagePicker();

  final ImagePicker _picker;

  @override
  Future<List<PickedPhoto>> pickFromGallery({required int limit}) async {
    if (limit <= 0) {
      return const [];
    }

    // The plugin accepts a limit of 2 or more for several photos.
    final files = limit == 1
        ? [?await _picker.pickImage(source: ImageSource.gallery)]
        : await _picker.pickMultiImage(limit: limit);
    return [for (final file in files) await _toPicked(file)];
  }

  @override
  Future<PickedPhoto?> takePhoto() async {
    final file = await _picker.pickImage(source: ImageSource.camera);
    return file == null ? null : _toPicked(file);
  }

  static Future<PickedPhoto> _toPicked(XFile file) async =>
      PickedPhoto(name: file.name, sizeBytes: await file.length(), readBytes: file.readAsBytes);
}
