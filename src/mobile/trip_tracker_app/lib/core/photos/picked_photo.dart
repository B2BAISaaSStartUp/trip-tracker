import 'dart:typed_data';

/// A photo chosen on the phone and not uploaded yet.
class PickedPhoto {
  const PickedPhoto({required this.name, required this.sizeBytes, required this.readBytes});

  /// File name with its extension, as the phone gave it.
  final String name;

  final int sizeBytes;

  /// Reads the file; called only when the photo is about to be uploaded.
  final Future<Uint8List> Function() readBytes;
}
