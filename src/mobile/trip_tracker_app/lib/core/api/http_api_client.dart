import 'dart:convert';
import 'dart:typed_data';

import 'package:http/http.dart' as http;

import '../auth/auth_api.dart';
import '../auth/auth_user.dart';
import '../auth/token_store.dart';
import '../photos/picked_photo.dart';
import '../tracking/track_point.dart';
import 'api_client.dart';
import 'api_exception.dart';
import 'route_point.dart';
import 'route_summary.dart';
import 'trip.dart';
import 'trip_marker.dart';
import 'trip_photo.dart';
import 'upload_result.dart';

/// What happened to a try to get a new pair of tokens.
enum _RefreshOutcome {
  /// New tokens are saved.
  refreshed,

  /// The server refused the refresh token (or there is none): the session is over.
  rejected,

  /// The server could not be reached or failed: the tokens may still be good, so they are kept.
  unreachable,
}

/// A `multipart/form-data` body: plain fields and one file. Built anew for every attempt, as a sent body is used up.
class _Form {
  const _Form({required this.fields, required this.fileField, required this.fileName, required this.bytes});

  final Map<String, String> fields;
  final String fileField;
  final String fileName;
  final Uint8List bytes;
}

/// One HTTP exchange, with the access token that was sent (null when none).
class _Attempt {
  const _Attempt(this.response, this.sentToken);

  final http.Response response;
  final String? sentToken;
}

/// [ApiClient] and [AuthApi] over HTTP. Every response of the API is wrapped in an envelope:
/// `{ "result": ..., "errors": [ { "code", "message", ... } ], "isError": bool }`.
///
/// A request that gets 401 is repeated once with a new token pair taken with the refresh token. The refresh token
/// is single-use, so requests that fail together share one refresh. When the server refuses the refresh token,
/// the tokens are cleared and [onSessionExpired] is called.
class HttpApiClient implements ApiClient, AuthApi {
  HttpApiClient({
    required this.baseUrl,
    required this.tokenStore,
    http.Client? httpClient,
    this.onSessionExpired,
  }) : _http = httpClient ?? http.Client();

  /// Largest page the API returns (`ListTripsQuery.MaxPageSize`).
  static const maxPageSize = 100;

  final String baseUrl;
  final TokenStore tokenStore;
  final http.Client _http;

  /// Called after the tokens were cleared because the server no longer accepts the session.
  final void Function()? onSessionExpired;

  Future<_RefreshOutcome>? _refreshing;

  @override
  Future<TripMarker> createMarker(String tripId, MarkerDraft draft) async {
    final result = await _send('POST', '/api/trips/$tripId/markers', body: draft.toJson());
    return TripMarker.fromJson(result as Map<String, dynamic>);
  }

  @override
  Future<TripMarker> updateMarker(String tripId, String markerId, MarkerDraft draft) async {
    final result = await _send('PUT', '/api/trips/$tripId/markers/$markerId', body: draft.toJson());
    return TripMarker.fromJson(result as Map<String, dynamic>);
  }

  @override
  Future<void> deleteMarker(String tripId, String markerId) async {
    await _send('DELETE', '/api/trips/$tripId/markers/$markerId');
  }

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
  Future<Trip> createTrip(TripDraft draft) async {
    final result = await _send('POST', '/api/trips', body: draft.toJson());
    return Trip.fromJson(result as Map<String, dynamic>);
  }

  @override
  Future<Trip> updateTrip(String tripId, TripDraft draft) async {
    final result = await _send('PUT', '/api/trips/$tripId', body: draft.toJson());
    return Trip.fromJson(result as Map<String, dynamic>);
  }

  @override
  Future<void> deleteTrip(String tripId) async {
    await _send('DELETE', '/api/trips/$tripId');
  }

  @override
  Future<Trip> changeTripAccess(String tripId, TripAccessLevel level) async {
    final result = await _send('PUT', '/api/trips/$tripId/access-level', body: {'accessLevel': level.apiName});
    return Trip.fromJson(result as Map<String, dynamic>);
  }

  @override
  Future<List<RoutePoint>> getRoute(String tripId, {bool simplified = false}) async {
    final result = await _send(
      'GET',
      '/api/trips/$tripId/track',
      query: simplified ? const {'simplified': 'true'} : null,
    );
    return (result as List<dynamic>)
        .map((item) => RoutePoint.fromJson(item as Map<String, dynamic>))
        .toList();
  }

  @override
  Future<RouteSummary> getRouteSummary(String tripId) async {
    final result = await _send('GET', '/api/trips/$tripId/track/summary');
    return RouteSummary.fromJson(result as Map<String, dynamic>);
  }

  @override
  Future<void> finishRecording(String tripId) async {
    await _send('POST', '/api/trips/$tripId/track/finish');
  }

  @override
  Future<List<TripMarker>> getMarkers(String tripId) async {
    final result = await _send('GET', '/api/trips/$tripId/markers');
    return (result as List<dynamic>)
        .map((item) => TripMarker.fromJson(item as Map<String, dynamic>))
        .toList();
  }

  @override
  Future<List<TripPhoto>> getPhotos(String tripId, {String? markerId}) async {
    final result = await _send(
      'GET',
      '/api/trips/$tripId/photos',
      query: markerId == null ? null : {'markerId': markerId},
    );
    return (result as List<dynamic>).map((item) => TripPhoto.fromJson(item as Map<String, dynamic>)).toList();
  }

  @override
  Future<TripPhoto> uploadPhoto(String tripId, PickedPhoto photo, {String? markerId}) async {
    final form = _Form(
      fields: {'MarkerId': ?markerId},
      fileField: 'File',
      fileName: photo.name,
      bytes: await photo.readBytes(),
    );
    final result = await _send('POST', '/api/trips/$tripId/photos', form: form);
    return TripPhoto.fromJson(result as Map<String, dynamic>);
  }

  @override
  Future<Uint8List> getPhotoBytes(String tripId, String photoId, {bool thumbnail = false}) async {
    final response = await _exchange('GET', '/api/trips/$tripId/photos/$photoId/${thumbnail ? 'thumbnail' : 'file'}');
    if (response.statusCode != 200) {
      _unwrap(response);
      throw ApiException(_messageFor(response.statusCode), statusCode: response.statusCode);
    }
    return response.bodyBytes;
  }

  @override
  Future<void> deletePhoto(String tripId, String photoId) async {
    await _send('DELETE', '/api/trips/$tripId/photos/$photoId');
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

  @override
  Future<AuthUser> login({required String email, required String password}) async {
    final result = await _send(
      'POST',
      '/api/auth/login',
      body: {'email': email, 'password': password},
      authenticated: false,
    );

    return _startSession(result);
  }

  @override
  Future<AuthUser> register({
    required String email,
    required String password,
    required String displayName,
  }) async {
    final result = await _send(
      'POST',
      '/api/auth/register',
      body: {'email': email, 'password': password, 'displayName': displayName},
      authenticated: false,
    );

    return _startSession(result);
  }

  @override
  Future<void> logout() async {
    final refreshToken = await tokenStore.readRefreshToken();
    try {
      if (refreshToken != null) {
        await _send('POST', '/api/auth/logout', body: {'refreshToken': refreshToken}, authenticated: false);
      }
    } on ApiException {
      // The server could not revoke the token (no network, or it was already invalid). The device forgets it anyway.
    } finally {
      await tokenStore.clear();
    }
  }

  /// Saves the tokens of an `AuthResponse` and returns its user.
  Future<AuthUser> _startSession(Object? result) async {
    final auth = result as Map<String, dynamic>;
    await tokenStore.saveTokens(
      accessToken: auth['accessToken'] as String,
      refreshToken: auth['refreshToken'] as String,
    );

    return AuthUser.fromJson(auth['user'] as Map<String, dynamic>);
  }

  /// Sends the request. [authenticated] requests carry the access token and, on 401, are repeated once after a
  /// refresh. The sign-in, sign-up, refresh and sign-out calls are not authenticated: a 401 there is the answer.
  Future<Object?> _send(
    String method,
    String path, {
    Map<String, String>? query,
    Object? body,
    _Form? form,
    bool authenticated = true,
  }) async =>
      _unwrap(await _exchange(method, path, query: query, body: body, form: form, authenticated: authenticated));

  /// [_send] without reading the envelope: the raw response, for the calls that return a file.
  Future<http.Response> _exchange(
    String method,
    String path, {
    Map<String, String>? query,
    Object? body,
    _Form? form,
    bool authenticated = true,
  }) async {
    var attempt = await _attempt(method, path, query, body, authenticated, form: form);

    if (authenticated && attempt.response.statusCode == 401) {
      // Another request may have refreshed the tokens while this one was on its way.
      if (!await _tokensChangedSince(attempt.sentToken)) {
        switch (await _refreshOnce()) {
          case _RefreshOutcome.refreshed:
            break;
          case _RefreshOutcome.rejected:
            return attempt.response;
          case _RefreshOutcome.unreachable:
            throw const ApiException(_unreachableMessage);
        }
      }

      // The only repeat: a second 401 is final.
      attempt = await _attempt(method, path, query, body, authenticated, form: form);
    }

    return attempt.response;
  }

  Future<_Attempt> _attempt(
    String method,
    String path,
    Map<String, String>? query,
    Object? body,
    bool authenticated, {
    _Form? form,
  }) async {
    final uri = Uri.parse(baseUrl).replace(path: path, queryParameters: query);
    final http.BaseRequest request;
    if (form != null) {
      request = http.MultipartRequest(method, uri)
        ..fields.addAll(form.fields)
        ..files.add(http.MultipartFile.fromBytes(form.fileField, form.bytes, filename: form.fileName));
    } else {
      request = http.Request(method, uri);
      if (body != null) {
        request.headers['Content-Type'] = 'application/json';
        (request as http.Request).body = jsonEncode(body);
      }
    }
    request.headers['Accept'] = 'application/json';

    final token = authenticated ? await tokenStore.readAccessToken() : null;
    if (token != null) {
      request.headers['Authorization'] = 'Bearer $token';
    }

    try {
      final response = await http.Response.fromStream(await _http.send(request));
      return _Attempt(response, token);
    } on Exception {
      throw const ApiException(_unreachableMessage);
    }
  }

  Future<bool> _tokensChangedSince(String? sentToken) async {
    final current = await tokenStore.readAccessToken();
    return current != null && current != sentToken;
  }

  /// Runs one refresh at a time: requests that get 401 together wait for the same answer.
  Future<_RefreshOutcome> _refreshOnce() {
    return _refreshing ??= _refresh().whenComplete(() => _refreshing = null);
  }

  Future<_RefreshOutcome> _refresh() async {
    final refreshToken = await tokenStore.readRefreshToken();
    if (refreshToken == null) {
      await _endSession();
      return _RefreshOutcome.rejected;
    }

    final _Attempt attempt;
    try {
      attempt = await _attempt('POST', '/api/auth/refresh', null, {'refreshToken': refreshToken}, false);
    } on ApiException {
      return _RefreshOutcome.unreachable;
    }

    final response = attempt.response;
    if (response.statusCode >= 500) {
      return _RefreshOutcome.unreachable;
    }

    final envelope = _decode(response);
    final result = envelope?['result'];
    final hasErrors = (envelope?['errors'] as List<dynamic>?)?.isNotEmpty ?? false;
    if (response.statusCode < 400 && !hasErrors && result is Map<String, dynamic>) {
      await _startSession(result);
      return _RefreshOutcome.refreshed;
    }

    await _endSession();
    return _RefreshOutcome.rejected;
  }

  Future<void> _endSession() async {
    await tokenStore.clear();
    onSessionExpired?.call();
  }

  static Object? _unwrap(http.Response response) {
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

  static const _unreachableMessage = 'Cannot reach the server. Check the connection and try again.';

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
