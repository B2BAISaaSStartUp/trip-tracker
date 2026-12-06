import 'picked_photo.dart';

/// Lets the user choose photos on the phone. Screens depend on this interface, so tests can pass a fake.
abstract interface class PhotoPicker {
  /// Photos chosen in the gallery, at most [limit]; empty when the user cancelled.
  Future<List<PickedPhoto>> pickFromGallery({required int limit});

  /// A photo taken with the camera now, or null when the user cancelled.
  Future<PickedPhoto?> takePhoto();
}
