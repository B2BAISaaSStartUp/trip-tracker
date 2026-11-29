/// What the server did with an uploaded batch of route points. Mirrors `TrackUploadResultDto`.
class UploadResult {
  const UploadResult({required this.received, required this.stored, required this.duplicates});

  factory UploadResult.fromJson(Map<String, dynamic> json) => UploadResult(
        received: json['received'] as int,
        stored: json['stored'] as int,
        duplicates: json['duplicates'] as int,
      );

  final int received;
  final int stored;

  /// Points the server already had: resending is safe, they are stored once.
  final int duplicates;
}
