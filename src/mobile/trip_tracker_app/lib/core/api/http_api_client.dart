import 'dart:convert';

import 'package:http/http.dart' as http;

import '../auth/token_store.dart';
import '../tracking/track_point.dart';
import 'api_client.dart';
import 'api_exception.dart';
import 'route_point.dart';
import 'trip.dart';
import 'trip_marker.dart';
import 'upload_result.dart';

/// [ApiClient] over HTTP. Every response of the API is wrapped in an envelope:
/// `{ "result": ..., "errors": [ { "code", "message", ... } ], "isError": bool }`.
class HttpApiClient implements ApiClient {
  HttpApiClient({required this.baseUrl, required this.tokenStore, http.Client? httpClient})
      : _http = httpClient ?? http.Client();

  /// Largest page the API returns (`ListTripsQuery.MaxPageSize`).
  static const maxPageSize = 100;

  final String baseUrl;
  final TokenStore tokenStore;
  final http.Client _http;

  @override
  Future<List<Trip>> getMyTrips() async {
    final result = await _send('GET', '/api/trips', query: {
      'newestFirst': 'true',
      'page': '1',
      'pageSize': '$maxPageSize',
    });

    final page = result as Map<String, dynamic>;
    return (page['items'] as List<dynamic>)
        .map((item) => Trip.fromJson(item as Map<String, dynamic>))
        .toList();
  }

  @override
  Future<List<RoutePoint>> getRoute(String tripId) async {
    final result = await _send('GET', '/api/trips/$tripId/track');
    return (result as List<dynamic>)
        .map((item) => RoutePoint.fromJson(item as Map<String, dynamic>))
        .toList();
  }

  @override
  Future<List<TripMarker>> getMarkers(String tripId) async {
    final result = await _send('GET', '/api/trips/$tripId/markers');
    return (result as List<dynamic>)
        .map((item) => TripMarker.fromJson(item as Map<String, dynamic>))
        .toList();
  }

  @override
  Future<UploadResult> uploadTrackPoints(String tripId, List<TrackPoint> points) async {
    final result = await _send(
      'POST',
      '/api/trips/$tripId/track/points',
      body: {'points': points.map((p) => p.toJson()).toList()},
    );

    return UploadResult.fromJson(result as Map<String, dynamic>);
  }

  Future<Object?> _send(String method, String path, {Map<String, String>? query, Object? body}) async {
    final uri = Uri.parse(baseUrl).replace(path: path, queryParameters: query);
    final request = http.Request(method, uri)..headers['Accept'] = 'application/json';

    final token = await tokenStore.readAccessToken();
    if (token != null) {
      request.headers['Authorization'] = 'Bearer $token';
    }

    if (body != null) {
      request.headers['Content-Type'] = 'application/json';
      request.body = jsonEncode(body);
    }

    final http.Response response;
    try {
      response = await http.Response.fromStream(await _http.send(request));
    } on Exception {
      throw const ApiException('Cannot reach the server. Check the connection and try again.');
    }

    final envelope = _decode(response);
    final errors = envelope?['errors'] as List<dynamic>?;
    if (response.statusCode >= 400 || (errors != null && errors.isNotEmpty)) {
      final first = errors != null && errors.isNotEmpty ? errors.first as Map<String, dynamic> : null;
      throw ApiException(
        first?['message'] as String? ?? _messageFor(response.statusCode),
        statusCode: response.statusCode,
        code: first?['code'] as String?,
      );
    }

    return envelope?['result'];
  }

  static Map<String, dynamic>? _decode(http.Response response) {
    if (response.body.isEmpty) {
      return null;
    }

    try {
      return jsonDecode(utf8.decode(response.bodyBytes)) as Map<String, dynamic>?;
    } on FormatException {
      return null;
    }
  }

  static String _messageFor(int status) => switch (status) {
        401 => 'Please sign in again.',
        403 => 'You do not have access to this.',
        404 => 'Not found.',
        _ => 'The server could not complete the request ($status).',
      };
}
