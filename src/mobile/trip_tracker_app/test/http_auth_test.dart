import 'dart:convert';

import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:trip_tracker_app/core/api/api_exception.dart';
import 'package:trip_tracker_app/core/api/http_api_client.dart';
import 'package:trip_tracker_app/core/auth/memory_token_store.dart';

http.Response _json(Object body, [int status = 200]) =>
    http.Response(jsonEncode(body), status, headers: {'content-type': 'application/json'});

Map<String, Object?> _ok(Object? result) => {'result': result, 'errors': null, 'isError': false};

Map<String, Object?> _failure(String code, String message) => {
      'result': null,
      'errors': [
        {'code': code, 'message': message, 'type': 'Validation'},
      ],
      'isError': true,
    };

Map<String, Object?> _authResponse(String access, String refresh) => _ok({
      'accessToken': access,
      'refreshToken': refresh,
      'accessTokenExpiresAt': '2026-12-03T11:00:00+00:00',
      'user': {
        'id': '11111111-1111-1111-1111-111111111111',
        'email': 'ann@example.com',
        'displayName': 'Ann',
        'role': 'User',
        'isBlocked': false,
        'createdAt': '2026-12-01T10:00:00+00:00',
      },
    });

/// The API as the client sees it: a protected call that accepts only [goodAccessToken], and the auth calls.
class _Server {
  _Server({this.goodAccessToken = 'access-2'});

  final String goodAccessToken;
  final List<http.Request> requests = [];

  /// What `/api/auth/refresh` answers; null means a plain 401.
  http.Response Function()? onRefresh;

  /// What `/api/auth/login` answers.
  http.Response Function()? onLogin;

  int get refreshCalls => requests.where((r) => r.url.path == '/api/auth/refresh').length;

  Future<http.Response> handle(http.Request request) async {
    requests.add(request);

    switch (request.url.path) {
      case '/api/auth/refresh':
        // A pause, so that requests started together really overlap.
        await Future<void>.delayed(Duration.zero);
        return onRefresh?.call() ?? _json(_failure('auth.refresh.invalid', 'Please sign in again.'), 401);
      case '/api/auth/login':
      case '/api/auth/register':
        return onLogin?.call() ?? _json(_authResponse('access-1', 'refresh-1'));
      case '/api/auth/logout':
        return _json(_ok(null));
      default:
        final authorized = request.headers['Authorization'] == 'Bearer $goodAccessToken';
        return authorized ? _json(_ok(<Object?>[])) : _json(const <String, Object?>{}, 401);
    }
  }
}

HttpApiClient _client(_Server server, MemoryTokenStore tokens, {void Function()? onExpired}) => HttpApiClient(
      baseUrl: 'http://10.0.2.2:5183',
      tokenStore: tokens,
      onSessionExpired: onExpired,
      httpClient: MockClient(server.handle),
    );

void main() {
  group('login and register', () {
    test('login sends the credentials without a token, saves both tokens and returns the user', () async {
      final server = _Server();
      final tokens = MemoryTokenStore('stale-access', 'stale-refresh');

      final user = await _client(server, tokens).login(email: 'ann@example.com', password: 'Passw0rd1');

      final request = server.requests.single;
      expect(request.method, 'POST');
      expect(request.url.path, '/api/auth/login');
      expect(request.headers.containsKey('Authorization'), isFalse);
      expect(jsonDecode(request.body), {'email': 'ann@example.com', 'password': 'Passw0rd1'});
      expect(await tokens.readAccessToken(), 'access-1');
      expect(await tokens.readRefreshToken(), 'refresh-1');
      expect(user.displayName, 'Ann');
      expect(user.email, 'ann@example.com');
    });

    test('a wrong password throws the server message, saves nothing and does not try to refresh', () async {
      final server = _Server()
        ..onLogin = () => _json(_failure('auth.credentials.invalid', 'E-mail or password is incorrect'), 401);
      final tokens = MemoryTokenStore();
      var expired = false;

      await expectLater(
        _client(server, tokens, onExpired: () => expired = true).login(email: 'ann@example.com', password: 'wrong'),
        throwsA(isA<ApiException>()
            .having((e) => e.message, 'message', 'E-mail or password is incorrect')
            .having((e) => e.code, 'code', 'auth.credentials.invalid')
            .having((e) => e.statusCode, 'statusCode', 401)),
      );

      expect(server.requests, hasLength(1));
      expect(await tokens.readAccessToken(), isNull);
      expect(expired, isFalse);
    });

    test('register sends e-mail, password and name, and signs the new account in', () async {
      final server = _Server();
      final tokens = MemoryTokenStore();

      await _client(server, tokens).register(email: 'ann@example.com', password: 'PASSWORD1', displayName: 'Ann');

      final request = server.requests.single;
      expect(request.url.path, '/api/auth/register');
      expect(jsonDecode(request.body), {'email': 'ann@example.com', 'password': 'PASSWORD1', 'displayName': 'Ann'});
      expect(await tokens.readAccessToken(), 'access-1');
      expect(await tokens.readRefreshToken(), 'refresh-1');
    });

    test('register passes on the server message for a weak password', () async {
      final server = _Server()
        ..onLogin = () => _json(_failure('auth.password.weak', 'The password is too weak'), 400);

      await expectLater(
        _client(server, MemoryTokenStore()).register(email: 'a@example.com', password: 'weak', displayName: 'A'),
        throwsA(isA<ApiException>().having((e) => e.message, 'message', 'The password is too weak')),
      );
    });

    test('the network being down is reported as "cannot reach the server"', () async {
      final client = HttpApiClient(
        baseUrl: 'http://10.0.2.2:5183',
        tokenStore: MemoryTokenStore(),
        httpClient: MockClient((_) => throw http.ClientException('no route')),
      );

      await expectLater(
        client.login(email: 'a@example.com', password: 'Passw0rd1'),
        throwsA(isA<ApiException>().having((e) => e.message, 'message', contains('Cannot reach the server'))),
      );
    });
  });

  group('refreshing the tokens on 401', () {
    test('a 401 is repeated once with the new token, and the new pair is saved', () async {
      final server = _Server()..onRefresh = () => _json(_authResponse('access-2', 'refresh-2'));
      final tokens = MemoryTokenStore('access-1', 'refresh-1');

      final markers = await _client(server, tokens).getMarkers('trip-1');

      expect(markers, isEmpty);
      final paths = server.requests.map((r) => r.url.path).toList();
      expect(paths, ['/api/trips/trip-1/markers', '/api/auth/refresh', '/api/trips/trip-1/markers']);
      expect(server.requests[0].headers['Authorization'], 'Bearer access-1');
      expect(jsonDecode(server.requests[1].body), {'refreshToken': 'refresh-1'});
      expect(server.requests[1].headers.containsKey('Authorization'), isFalse);
      expect(server.requests[2].headers['Authorization'], 'Bearer access-2');
      expect(await tokens.readAccessToken(), 'access-2');
      expect(await tokens.readRefreshToken(), 'refresh-2');
    });

    test('when the server refuses the refresh token, the tokens are cleared and the session expires', () async {
      final server = _Server(); // refresh answers 401
      final tokens = MemoryTokenStore('access-1', 'refresh-1');
      var expired = 0;

      await expectLater(
        _client(server, tokens, onExpired: () => expired++).getMarkers('trip-1'),
        throwsA(isA<ApiException>().having((e) => e.statusCode, 'statusCode', 401)),
      );

      expect(expired, 1);
      expect(await tokens.readAccessToken(), isNull);
      expect(await tokens.readRefreshToken(), isNull);
      expect(server.requests.map((r) => r.url.path), ['/api/trips/trip-1/markers', '/api/auth/refresh']);
    });

    test('without a refresh token there is nothing to refresh: the session expires at once', () async {
      final server = _Server();
      var expired = 0;

      await expectLater(
        _client(server, MemoryTokenStore('access-1'), onExpired: () => expired++).getMarkers('trip-1'),
        throwsA(isA<ApiException>()),
      );

      expect(server.refreshCalls, 0);
      expect(expired, 1);
    });

    test('a second 401 after the refresh is final: one refresh, one repeat, no loop', () async {
      // The refresh succeeds but the new token is not accepted either.
      final server = _Server(goodAccessToken: 'never')..onRefresh = () => _json(_authResponse('access-2', 'refresh-2'));
      final tokens = MemoryTokenStore('access-1', 'refresh-1');

      await expectLater(_client(server, tokens).getMarkers('trip-1'), throwsA(isA<ApiException>()));

      expect(server.refreshCalls, 1);
      expect(server.requests.where((r) => r.url.path == '/api/trips/trip-1/markers'), hasLength(2));
    });

    test('requests that fail together share one refresh, because the refresh token is single-use', () async {
      final server = _Server()..onRefresh = () => _json(_authResponse('access-2', 'refresh-2'));
      final tokens = MemoryTokenStore('access-1', 'refresh-1');
      final client = _client(server, tokens);

      final results = await Future.wait([client.getMarkers('trip-1'), client.getMarkers('trip-2')]);

      expect(results, [isEmpty, isEmpty]);
      expect(server.refreshCalls, 1);
      expect(await tokens.readRefreshToken(), 'refresh-2');
    });

    test('a refresh that cannot reach the server keeps the tokens and does not end the session', () async {
      final tokens = MemoryTokenStore('access-1', 'refresh-1');
      var expired = false;
      final client = HttpApiClient(
        baseUrl: 'http://10.0.2.2:5183',
        tokenStore: tokens,
        onSessionExpired: () => expired = true,
        httpClient: MockClient((request) async {
          if (request.url.path == '/api/auth/refresh') {
            throw http.ClientException('no route');
          }

          return _json(const <String, Object?>{}, 401);
        }),
      );

      await expectLater(
        client.getMarkers('trip-1'),
        throwsA(isA<ApiException>().having((e) => e.message, 'message', contains('Cannot reach the server'))),
      );

      expect(expired, isFalse);
      expect(await tokens.readAccessToken(), 'access-1');
      expect(await tokens.readRefreshToken(), 'refresh-1');
    });

    test('a server error during the refresh keeps the tokens too', () async {
      final server = _Server()..onRefresh = () => _json(_failure('server.error', 'Oops'), 500);
      final tokens = MemoryTokenStore('access-1', 'refresh-1');
      var expired = false;

      await expectLater(
        _client(server, tokens, onExpired: () => expired = true).getMarkers('trip-1'),
        throwsA(isA<ApiException>()),
      );

      expect(expired, isFalse);
      expect(await tokens.readRefreshToken(), 'refresh-1');
    });
  });

  group('logout', () {
    test('sends the refresh token and forgets both tokens', () async {
      final server = _Server();
      final tokens = MemoryTokenStore('access-1', 'refresh-1');

      await _client(server, tokens).logout();

      final request = server.requests.single;
      expect(request.url.path, '/api/auth/logout');
      expect(jsonDecode(request.body), {'refreshToken': 'refresh-1'});
      expect(await tokens.readAccessToken(), isNull);
      expect(await tokens.readRefreshToken(), isNull);
    });

    test('signs out on the device even when the server cannot be reached', () async {
      final tokens = MemoryTokenStore('access-1', 'refresh-1');
      final client = HttpApiClient(
        baseUrl: 'http://10.0.2.2:5183',
        tokenStore: tokens,
        httpClient: MockClient((_) => throw http.ClientException('no route')),
      );

      await client.logout();

      expect(await tokens.readAccessToken(), isNull);
      expect(await tokens.readRefreshToken(), isNull);
    });

    test('without a refresh token it only clears the device', () async {
      final server = _Server();

      await _client(server, MemoryTokenStore('access-1')).logout();

      expect(server.requests, isEmpty);
    });
  });
}
