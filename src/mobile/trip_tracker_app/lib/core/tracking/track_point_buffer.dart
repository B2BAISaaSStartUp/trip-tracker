import 'track_point.dart';

/// Points recorded on the device and not yet confirmed by the server. They survive an app restart,
/// so a route recorded offline is not lost.
abstract interface class TrackPointBuffer {
  /// Adds a point. Adding a point whose `clientPointId` is already buffered does nothing.
  Future<void> add(TrackPoint point);

  /// The oldest points of [tripId], at most [limit], without removing them.
  /// Remove them with [remove] only after the server confirmed the upload.
  Future<List<TrackPoint>> peekBatch(String tripId, {int limit = 500});

  /// Removes points the server has confirmed.
  Future<void> remove(Iterable<String> clientPointIds);

  /// Number of buffered points of [tripId], or of all trips when it is null.
  Future<int> count({String? tripId});
}
