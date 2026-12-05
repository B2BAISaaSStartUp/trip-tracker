import 'dart:convert';

import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:trip_tracker_app/core/api/api_exception.dart';
import 'package:trip_tracker_app/core/api/http_api_client.dart';
import 'package:trip_tracker_app/core/api/trip.dart';
import 'package:trip_tracker_app/core/api/trip_marker.dart';
import 'package:trip_tracker_app/core/auth/memory_token_store.dart';
import 'package:trip_tracker_app/core/tracking/track_point.dart';

http.Response _json(Object body, [int status = 200]) =>
    http.Response(jsonEncode(body), status, headers: {'content-type': 'application/json'});

Map<String, Object?> _ok(Object? result) => {'result': result, 'errors': null, 'isError': false};

const _tripJson = {
  'id': '3f2b8f0e-1c1a-4f4e-9d2a-7c1e5b6a0a01',
  'ownerId': '11111111-1111-1111-1111-111111111111',
  'title': 'Carpathians hike',
  'description': null,
  'startDate': '2026-07-12',
  'endDate': '2026-07-18',
  'accessLevel': 'ByLink',
  'shareToken': 'abc',
  'isHidden': false,
  'createdAt': '2026-06-01T10:00:00+00:00',
  'updatedAt': '2026-06-01T10:00:00+00:00',
};

void main() {
  test('getMyTrips reads the page inside the envelope and sends the token', () async {
    late http.Request sent;
    final client = HttpApiClient(
      baseUrl: 'http://10.0.2.2:5183',
      tokenStore: MemoryTokenStore('jwt-123'),
      httpClient: MockClient((request) async {
        sent = request;
        return _json(_ok({
          'items': [_tripJson],
          'totalCount': 1,
          'pageSize': 100,
          'page': 1,
          'hasNextPage': false,
          'hasPreviousPage': false,
        }));
      }),
    );

    final trips = await client.getMyTrips();

    expect(sent.method, 'GET');
    expect(sent.url.path, '/api/trips');
    expect(sent.url.queryParameters['newestFirst'], 'true');
    expect(sent.headers['Authorization'], 'Bearer jwt-123');
    expect(trips, hasLength(1));
    expect(trips.single.title, 'Carpathians hike');
    expect(trips.single.startDate, DateTime(2026, 7, 12));
    expect(trips.single.accessLevel, TripAccessLevel.byLink);
  });

  test('an error envelope becomes an ApiException with the server message', () async {
    final client = HttpApiClient(
      baseUrl: 'http://10.0.2.2:5183',
      tokenStore: MemoryTokenStore(),
      httpClient: MockClient((_) async => _json({
            'result': null,
            'errors': [
              {'code': 'trip.not.found', 'message': 'Trip was not found', 'type': 'NOT_FOUND', 'invalidField': null},
            ],
            'isError': true,
          }, 404)),
    );

    await expectLater(
      client.getMyTrips(),
      throwsA(isA<ApiException>()
          .having((e) => e.message, 'message', 'Trip was not found')
          .having((e) => e.code, 'code', 'trip.not.found')
          .having((e) => e.statusCode, 'statusCode', 404)),
    );
  });

  test('without a token no Authorization header is sent', () async {
    late http.Request sent;
    final client = HttpApiClient(
      baseUrl: 'http://10.0.2.2:5183',
      tokenStore: MemoryTokenStore(),
      httpClient: MockClient((request) async {
        sent = request;
        return _json({}, 401);
      }),
    );

    await expectLater(client.getMyTrips(), throwsA(isA<ApiException>()));
    expect(sent.headers.containsKey('Authorization'), isFalse);
  });

  test('getRoute and getMarkers read the Tracking and Markers endpoints', () async {
    final paths = <String>[];
    final client = HttpApiClient(
      baseUrl: 'http://10.0.2.2:5183',
      tokenStore: MemoryTokenStore(),
      httpClient: MockClient((request) async {
        paths.add(request.url.path);
        return request.url.path.endsWith('/track')
            ? _json(_ok([
                {
                  'clientPointId': 'p-1',
                  'latitude': 48.16,
                  'longitude': 24.5,
                  'altitude': null,
                  'accuracy': 5,
                  'recordedAt': '2026-07-13T07:00:00+00:00',
                },
              ]))
            : _json(_ok([
                {
                  'id': 'm-1',
                  'tripId': 'trip-1',
                  'title': 'Hoverla summit',
                  'description': null,
                  'category': 'Landmark',
                  'latitude': 48.16,
                  'longitude': 24.5,
                  'visitDate': '2026-07-13',
                  'createdAt': '2026-07-13T07:00:00+00:00',
                  'updatedAt': '2026-07-13T07:00:00+00:00',
                },
              ]));
      }),
    );

    final route = await client.getRoute('trip-1');
    final markers = await client.getMarkers('trip-1');

    expect(paths, ['/api/trips/trip-1/track', '/api/trips/trip-1/markers']);
    expect(route.single.latitude, 48.16);
    expect(route.single.recordedAt, DateTime.utc(2026, 7, 13, 7));
    expect(markers.single.title, 'Hoverla summit');
    expect(markers.single.category, MarkerCategory.landmark);
    expect(markers.single.visitDate, DateTime(2026, 7, 13));
  });

  test('uploadTrackPoints posts the batch in the Tracking module format', () async {
    late http.Request sent;
    final client = HttpApiClient(
      baseUrl: 'http://10.0.2.2:5183',
      tokenStore: MemoryTokenStore('jwt-123'),
      httpClient: MockClient((request) async {
        sent = request;
        return _json(_ok({'received': 1, 'stored': 1, 'duplicates': 0, 'rejected': <Object>[]}));
      }),
    );

    final result = await client.uploadTrackPoints('trip-1', [
      TrackPoint(
        clientPointId: 'point-1',
        tripId: 'trip-1',
        latitude: 50.45,
        longitude: 30.52,
        recordedAt: DateTime.utc(2026, 7, 12, 9),
        accuracy: 5,
      ),
    ]);

    expect(sent.method, 'POST');
    expect(sent.url.path, '/api/trips/trip-1/track/points');
    final body = jsonDecode(sent.body) as Map<String, dynamic>;
    final point = (body['points'] as List<dynamic>).single as Map<String, dynamic>;
    expect(point['clientPointId'], 'point-1');
    expect(point['latitude'], 50.45);
    expect(point['recordedAt'], '2026-07-12T09:00:00.000Z');
    expect(result.stored, 1);
    expect(result.rejected, isEmpty);
  });

  test('getRoute asks for the simplified route only when told to', () async {
    final queries = <Map<String, String>>[];
    final client = HttpApiClient(
      baseUrl: 'http://10.0.2.2:5183',
      tokenStore: MemoryTokenStore('jwt-123'),
      httpClient: MockClient((request) async {
        queries.add(request.url.queryParameters);
        return _json(_ok(<Object>[]));
      }),
    );

    await client.getRoute('trip-1');
    await client.getRoute('trip-1', simplified: true);

    expect(queries, [<String, String>{}, {'simplified': 'true'}]);
  });

  test('getRouteSummary reads the length, count and times', () async {
    late http.Request sent;
    final client = HttpApiClient(
      baseUrl: 'http://10.0.2.2:5183',
      tokenStore: MemoryTokenStore('jwt-123'),
      httpClient: MockClient((request) async {
        sent = request;
        return _json(_ok({
          'distanceKm': 4.215,
          'pointCount': 87,
          'startedAt': '2026-07-12T09:00:00+00:00',
          'endedAt': '2026-07-12T11:30:00+00:00',
          'movingSeconds': 8100,
        }));
      }),
    );

    final summary = await client.getRouteSummary('trip-1');

    expect(sent.url.path, '/api/trips/trip-1/track/summary');
    expect(summary.distanceKm, 4.215);
    expect(summary.pointCount, 87);
    expect(summary.startedAt, DateTime.utc(2026, 7, 12, 9));
    expect(summary.endedAt, DateTime.utc(2026, 7, 12, 11, 30));
    expect(summary.distanceLabel, '4.2 km');
    expect(summary.durationLabel, '2 h 15 min');
  });

  test('getRouteSummary of an empty route has no times', () async {
    final client = HttpApiClient(
      baseUrl: 'http://10.0.2.2:5183',
      tokenStore: MemoryTokenStore('jwt-123'),
      httpClient: MockClient((request) async =>
          _json(_ok({'distanceKm': 0, 'pointCount': 0, 'startedAt': null, 'endedAt': null}))),
    );

    final summary = await client.getRouteSummary('trip-1');

    expect(summary.pointCount, 0);
    expect(summary.startedAt, isNull);
  });

  test('finishRecording posts to track/finish', () async {
    late http.Request sent;
    final client = HttpApiClient(
      baseUrl: 'http://10.0.2.2:5183',
      tokenStore: MemoryTokenStore('jwt-123'),
      httpClient: MockClient((request) async {
        sent = request;
        return _json(_ok(null));
      }),
    );

    await client.finishRecording('trip-1');

    expect(sent.method, 'POST');
    expect(sent.url.path, '/api/trips/trip-1/track/finish');
  });

  test('uploadTrackPoints reads the points the server rejected', () async {
    final client = HttpApiClient(
      baseUrl: 'http://10.0.2.2:5183',
      tokenStore: MemoryTokenStore('jwt-123'),
      httpClient: MockClient((request) async => _json(_ok({
            'received': 2,
            'stored': 1,
            'duplicates': 0,
            'rejected': [
              {
                'index': 1,
                'clientPointId': 'point-2',
                'code': 'tracking.point.latitude.invalid',
                'message': 'Latitude must be between -90 and 90',
              },
            ],
          }))),
    );

    final result = await client.uploadTrackPoints('trip-1', [
      TrackPoint(
        clientPointId: 'point-1',
        tripId: 'trip-1',
        latitude: 50.45,
        longitude: 30.52,
        recordedAt: DateTime.utc(2026, 7, 12, 9),
      ),
      TrackPoint(
        clientPointId: 'point-2',
        tripId: 'trip-1',
        latitude: 91,
        longitude: 30.52,
        recordedAt: DateTime.utc(2026, 7, 12, 9, 1),
      ),
    ]);

    expect(result.stored, 1);
    final rejected = result.rejected.single;
    expect(rejected.index, 1);
    expect(rejected.clientPointId, 'point-2');
    expect(rejected.code, 'tracking.point.latitude.invalid');
  });
}
