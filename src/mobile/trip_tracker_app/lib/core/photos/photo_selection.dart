import 'package:flutter/foundation.dart';

import '../api/api_client.dart';
import '../api/api_exception.dart';
import '../api/trip_photo.dart';
import 'photo_limits.dart';
import 'picked_photo.dart';

/// A chosen photo waiting to be uploaded, with the reason its last upload failed.
class PendingPhoto {
  PendingPhoto(this.file);

  final PickedPhoto file;
  bool uploading = false;
  String? error;
}

/// Photos chosen for one marker, or for the trip itself when [markerId] is null, and their upload (FR-16).
///
/// [add] checks every photo on the phone first: format, 15 MB and, for a marker, 20 photos per marker; a photo that
/// fails is not kept and never reaches the server. [upload] sends the rest one by one. A photo whose upload fails
/// stays in the selection with the reason, so the user can try again without choosing it anew.
class PhotoSelection extends ChangeNotifier {
  PhotoSelection({required this.api, required this.tripId, this.markerId});

  final ApiClient api;
  final String tripId;

  /// The marker the photos are pinned to; null for photos of the trip only.
  final String? markerId;

  final List<PendingPhoto> _pending = [];
  List<PendingPhoto> get pending => List.unmodifiable(_pending);

  bool _uploading = false;
  bool get isUploading => _uploading;

  /// How many more photos can be chosen when [attached] are already on the marker. A trip has no such limit, so
  /// for it this is only the size of one choice.
  int room(int attached) =>
      (markerId == null ? PhotoLimits.maxPerMarker : PhotoLimits.maxPerMarker - attached) - _pending.length;

  /// Keeps the photos that pass the checks and returns a message for each one that does not.
  List<String> add(List<PickedPhoto> files, {required int attached}) {
    final problems = <String>[];
    for (final file in files) {
      final problem = PhotoLimits.problemWith(file.name, file.sizeBytes);
      if (problem != null) {
        problems.add(problem);
      } else if (room(attached) <= 0) {
        problems.add('${file.name}: a marker can have at most ${PhotoLimits.maxPerMarker} photos');
      } else {
        _pending.add(PendingPhoto(file));
      }
    }

    notifyListeners();
    return problems;
  }

  /// Removes a chosen photo before it is uploaded.
  void discard(PendingPhoto photo) {
    if (!photo.uploading && _pending.remove(photo)) {
      notifyListeners();
    }
  }

  /// Uploads the chosen photos one by one and returns those the server stored. The failed ones stay chosen.
  Future<List<TripPhoto>> upload() async {
    if (_uploading) {
      return const [];
    }

    _uploading = true;
    final stored = <TripPhoto>[];
    for (final photo in List.of(_pending)) {
      photo
        ..uploading = true
        ..error = null;
      notifyListeners();
      try {
        stored.add(await api.uploadPhoto(tripId, photo.file, markerId: markerId));
        _pending.remove(photo);
      } on ApiException catch (e) {
        photo.error = e.message;
      } on Exception {
        // The file could not be read, for example because it was deleted on the phone meanwhile.
        photo.error = 'The photo could not be read on this phone';
      } finally {
        photo.uploading = false;
      }
    }

    _uploading = false;
    notifyListeners();
    return stored;
  }
}
