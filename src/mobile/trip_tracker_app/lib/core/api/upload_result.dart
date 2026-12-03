/// What the server did with an uploaded batch of route points. Mirrors `TrackUploadResultDto`.
///
/// Every point of the batch is counted once: `received == stored + duplicates + rejected.length`. The whole batch
/// can leave the buffer after this answer: rejected points would be rejected again on every retry.
class UploadResult {
  const UploadResult({
    required this.received,
    required this.stored,
    required this.duplicates,
    this.rejected = const [],
  });

  factory UploadResult.fromJson(Map<String, dynamic> json) => UploadResult(
        received: json['received'] as int,
        stored: json['stored'] as int,
        duplicates: json['duplicates'] as int,
        rejected: [
          for (final item in (json['rejected'] as List<dynamic>? ?? const []))
            RejectedPoint.fromJson(item as Map<String, dynamic>),
        ],
      );

  final int received;
  final int stored;

  /// Points the server already had: resending is safe, they are stored once.
  final int duplicates;

  /// Invalid points the server did not store, for example with coordinates out of range.
  final List<RejectedPoint> rejected;
}

/// A point of a batch the server rejected as invalid. Mirrors `RejectedTrackPointDto`.
class RejectedPoint {
  const RejectedPoint({required this.index, required this.clientPointId, required this.code, required this.message});

  factory RejectedPoint.fromJson(Map<String, dynamic> json) => RejectedPoint(
        index: json['index'] as int,
        clientPointId: json['clientPointId'] as String,
        code: json['code'] as String,
        message: json['message'] as String,
      );

  /// Position of the point in the batch, from 0.
  final int index;
  final String clientPointId;
  final String code;
  final String message;
}
