import 'dart:convert';

import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:trip_tracker_app/core/api/api_exception.dart';
import 'package:trip_tracker_app/core/api/http_api_client.dart';
import 'package:trip_tracker_app/core/api/trip.dart';
import 'package:trip_tracker_app/core/auth/memory_token_store.dart';

http.Response _json(Object body, [int status = 200]) =>
    http.Response(jsonEncode(body), status, headers: {'content-type': 'application/json'});

Map<String, Object?> _ok(Object? result) => {'result': result, 'errors': null, 'isError': false};

Map<String, Object?> _failed(String code, String message) => {
      'result': null,
      'errors': [
        {'code': code, 'message': message, 'type': 'VALIDATION', 'invalidField': null},
      ],
      'isError': true,
    };

Map<String, Object?> _trip({String title = 'Alps', String accessLevel = 'Private'}) => {
      'id': 'trip-1',
      'ownerId': 'user-1',
      'title': title,
      'description': 'Hiking',
      'startDate': '2026-07-03',
      'endDate': '2026-07-09',
      'accessLevel': accessLevel,
      'shareToken': 'secret-token',
      'isHidden': false,
      'createdAt': '2026-06-01T10:00:00+00:00',
      'updatedAt': '2026-06-01T10:00:00+00:00',
    };

final _draft = TripDraft(
  title: 'Alps',
  description: 'Hiking',
  startDate: DateTime(2026, 7, 3),
  endDate: DateTime(2026, 7, 9),
);

void main() {
  late http.Request sent;

  HttpApiClient client(http.Response Function() respond) => HttpApiClient(
        baseUrl: 'http://10.0.2.2:5183',
        tokenStore: MemoryTokenStore('jwt-123'),
        httpClient: MockClient((request) async {
          sent = request;
          return respond();
        }),
      );

  test('createTrip posts the form and returns what the server stored', () async {
    final created = await client(() => _json(_ok(_trip()), 201)).createTrip(_draft);

    expect(sent.method, 'POST');
    expect(sent.url.path, '/api/trips');
    expect(sent.headers['Authorization'], 'Bearer jwt-123');
    expect(jsonDecode(sent.body), {
      'title': 'Alps',
      'description': 'Hiking',
      'startDate': '2026-07-03',
      'endDate': '2026-07-09',
    });
    expect(created.id, 'trip-1');
    expect(created.startDate, DateTime(2026, 7, 3));
    expect(created.accessLevel, TripAccessLevel.private);
    expect(created.shareToken, 'secret-token');
  });

  test('updateTrip puts every field to the trip', () async {
    final updated = await client(() => _json(_ok(_trip(title: 'High Alps')))).updateTrip('trip-1', _draft);

    expect(sent.method, 'PUT');
    expect(sent.url.path, '/api/trips/trip-1');
    expect(sent.headers['Authorization'], 'Bearer jwt-123');
    expect(jsonDecode(sent.body), containsPair('endDate', '2026-07-09'));
    expect(updated.title, 'High Alps');
  });

  test('updateTrip with no description sends a null one, which clears it', () async {
    final draft = TripDraft(title: 'Alps', startDate: DateTime(2026, 7, 3), endDate: DateTime(2026, 7, 3));

    await client(() => _json(_ok(_trip()))).updateTrip('trip-1', draft);

    final body = jsonDecode(sent.body) as Map<String, dynamic>;
    expect(body.containsKey('description'), isTrue);
    expect(body['description'], isNull);
  });

  test('deleteTrip sends DELETE for the trip', () async {
    await client(() => http.Response('', 204)).deleteTrip('trip-1');

    expect(sent.method, 'DELETE');
    expect(sent.url.path, '/api/trips/trip-1');
    expect(sent.headers['Authorization'], 'Bearer jwt-123');
  });

  test('changeTripAccess puts the name of the level the API knows', () async {
    const names = {
      TripAccessLevel.private: 'Private',
      TripAccessLevel.byLink: 'ByLink',
      TripAccessLevel.public: 'Public',
    };

    for (final entry in names.entries) {
      final changed = await client(() => _json(_ok(_trip(accessLevel: entry.value))))
          .changeTripAccess('trip-1', entry.key);

      expect(sent.method, 'PUT');
      expect(sent.url.path, '/api/trips/trip-1/access-level');
      expect(sent.headers['Authorization'], 'Bearer jwt-123');
      expect(jsonDecode(sent.body), {'accessLevel': entry.value});
      expect(changed.accessLevel, entry.key);
    }
  });

  test('a validation error of the server is thrown with its message and code', () async {
    final failing = client(
      () => _json(_failed('trip.dates.invalid', 'EndDate must not be earlier than StartDate'), 400),
    );

    await expectLater(
      failing.createTrip(_draft),
      throwsA(isA<ApiException>()
          .having((e) => e.message, 'message', 'EndDate must not be earlier than StartDate')
          .having((e) => e.code, 'code', 'trip.dates.invalid')
          .having((e) => e.statusCode, 'statusCode', 400)),
    );
  });

  test('deleting a trip that is gone throws the 404 of the server', () async {
    final failing = client(() => _json(_failed('trip.not.found', 'Trip was not found'), 404));

    await expectLater(
      failing.deleteTrip('trip-9'),
      throwsA(isA<ApiException>().having((e) => e.statusCode, 'statusCode', 404)),
    );
  });

  test('a refusal without a body gets a general message', () async {
    final failing = client(() => http.Response('', 403));

    await expectLater(
      failing.changeTripAccess('trip-1', TripAccessLevel.public),
      throwsA(isA<ApiException>().having((e) => e.message, 'message', 'You do not have access to this.')),
    );
  });
}
