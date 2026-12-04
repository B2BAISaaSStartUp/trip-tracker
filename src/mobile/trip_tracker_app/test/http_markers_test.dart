import 'dart:convert';

import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:trip_tracker_app/core/api/api_exception.dart';
import 'package:trip_tracker_app/core/api/http_api_client.dart';
import 'package:trip_tracker_app/core/api/trip_marker.dart';
import 'package:trip_tracker_app/core/auth/memory_token_store.dart';

http.Response _json(Object body, [int status = 200]) =>
    http.Response(jsonEncode(body), status, headers: {'content-type': 'application/json'});

Map<String, Object?> _marker({String title = 'Camp', String category = 'Lodging', String? visitDate}) => {
      'id': 'm-1',
      'tripId': 'trip-1',
      'title': title,
      'description': 'Near the lake',
      'category': category,
      'latitude': 48.1,
      'longitude': 24.5,
      'visitDate': visitDate,
      'createdAt': '2026-07-13T07:00:00+00:00',
      'updatedAt': '2026-07-13T07:00:00+00:00',
    };

final _draft = MarkerDraft(
  title: 'Camp',
  description: 'Near the lake',
  category: MarkerCategory.lodging,
  latitude: 48.1,
  longitude: 24.5,
  visitDate: DateTime(2026, 7, 3),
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

  test('createMarker posts the marker to the trip and returns what the server stored', () async {
    final created = await client(
      () => _json({'result': _marker(visitDate: '2026-07-03'), 'errors': null, 'isError': false}, 201),
    ).createMarker('trip-1', _draft);

    expect(sent.method, 'POST');
    expect(sent.url.path, '/api/trips/trip-1/markers');
    expect(sent.headers['Authorization'], 'Bearer jwt-123');
    expect(jsonDecode(sent.body), {
      'title': 'Camp',
      'description': 'Near the lake',
      'category': 'Lodging',
      'latitude': 48.1,
      'longitude': 24.5,
      'visitDate': '2026-07-03',
    });
    expect(created.id, 'm-1');
    expect(created.category, MarkerCategory.lodging);
    expect(created.visitDate, DateTime(2026, 7, 3));
  });

  test('updateMarker puts every field to the marker of the trip', () async {
    final updated = await client(
      () => _json({'result': _marker(title: 'New camp', category: 'Nature'), 'errors': null, 'isError': false}),
    ).updateMarker('trip-1', 'm-1', _draft);

    expect(sent.method, 'PUT');
    expect(sent.url.path, '/api/trips/trip-1/markers/m-1');
    expect(jsonDecode(sent.body), containsPair('category', 'Lodging'));
    expect(updated.title, 'New camp');
    expect(updated.category, MarkerCategory.nature);
  });

  test('updateMarker with no date sends a null date, which clears it', () async {
    const draft = MarkerDraft(title: 'Camp', category: MarkerCategory.other, latitude: 1, longitude: 2);

    await client(() => _json({'result': _marker(), 'errors': null, 'isError': false})).updateMarker('trip-1', 'm-1', draft);

    final body = jsonDecode(sent.body) as Map<String, dynamic>;
    expect(body.containsKey('visitDate'), isTrue);
    expect(body['visitDate'], isNull);
  });

  test('deleteMarker sends DELETE for the marker of the trip', () async {
    await client(() => http.Response('', 204)).deleteMarker('trip-1', 'm-1');

    expect(sent.method, 'DELETE');
    expect(sent.url.path, '/api/trips/trip-1/markers/m-1');
    expect(sent.headers['Authorization'], 'Bearer jwt-123');
  });

  test('an error of the server is thrown with its message', () async {
    final failing = client(() => _json({
          'result': null,
          'errors': [
            {'code': 'value.is.invalid', 'message': 'Title is required', 'type': 'Validation'},
          ],
          'isError': true,
        }, 400));

    await expectLater(
      failing.createMarker('trip-1', _draft),
      throwsA(isA<ApiException>()
          .having((e) => e.message, 'message', 'Title is required')
          .having((e) => e.statusCode, 'statusCode', 400)),
    );
  });

  test('deleting a marker that is gone throws the 404 of the server', () async {
    final failing = client(() => _json({
          'result': null,
          'errors': [
            {'code': 'marker.not.found', 'message': 'The marker was not found', 'type': 'NotFound'},
          ],
          'isError': true,
        }, 404));

    await expectLater(
      failing.deleteMarker('trip-1', 'm-9'),
      throwsA(isA<ApiException>().having((e) => e.statusCode, 'statusCode', 404)),
    );
  });
}
