/// The API could not be reached or answered with an error.
class ApiException implements Exception {
  const ApiException(this.message, {this.statusCode, this.code});

  /// Text that can be shown to the user.
  final String message;

  /// HTTP status, if the server answered.
  final int? statusCode;

  /// Error code from the response envelope, for example `trip.not.found`.
  final String? code;

  @override
  String toString() => 'ApiException($statusCode, $code): $message';
}
