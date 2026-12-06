import 'dart:convert';
import 'dart:typed_data';

import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:trip_tracker_app/core/api/api_exception.dart';
import 'package:trip_tracker_app/core/api/http_api_client.dart';
import 'package:trip_tracker_app/core/auth/memory_token_store.dart';
import 'package:trip_tracker_app/core/photos/picked_photo.dart';

http.Response _json(Object? body, [int status = 200]) =>
    http.Response(jsonEncode(body), status, headers: {'content-type': 'application/json'});

Map<String, Object?> _ok(Object? result) => {'result': result, 'errors': null, 'isError': false};

const _photo = {
  'id': 'p-1',
  'tripId': 'trip-1',
  'markerId': 'm-1',
  'fileName': 'lake.jpg',
  'contentType': 'image/jpeg',
  'sizeBytes': 2048,
  'width': 800,
  'height': 600,
  'latitude': null,
  'longitude': null,
  'takenAt': null,
  'hasThumbnail': true,
  'uploadedAt': '2026-07-13T07:00:00+00:00',
};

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

  test('getPhotos reads the photos of a marker', () async {
    final photos = await client(() => _json(_ok([_photo]))).getPhotos('trip-1', markerId: 'm-1');

    expect(sent.url.path, '/api/trips/trip-1/photos');
    expect(sent.url.queryParameters, {'markerId': 'm-1'});
    expect(sent.headers['Authorization'], 'Bearer jwt-123');
    final photo = photos.single;
    expect(photo.id, 'p-1');
    expect(photo.markerId, 'm-1');
    expect(photo.hasThumbnail, isTrue);
    expect(photo.uploadedAt, DateTime.utc(2026, 7, 13, 7));
  });

  test('getPhotos of the whole trip sends no marker', () async {
    await client(() => _json(_ok(<Object>[]))).getPhotos('trip-1');

    expect(sent.url.queryParameters, isEmpty);
  });

  test('uploadPhoto sends the file and the marker as multipart form data', () async {
    final picked = PickedPhoto(
      name: 'lake.jpg',
      sizeBytes: 3,
      readBytes: () async => Uint8List.fromList([0xFF, 0xD8, 0xFF]),
    );

    final stored = await client(() => _json(_ok(_photo), 201)).uploadPhoto('trip-1', picked, markerId: 'm-1');

    expect(sent.method, 'POST');
    expect(sent.url.path, '/api/trips/trip-1/photos');
    expect(sent.headers['content-type'], startsWith('multipart/form-data'));
    final body = latin1.decode(sent.bodyBytes);
    expect(body, contains('name="MarkerId"'));
    expect(body, contains('m-1'));
    expect(body, contains('name="File"; filename="lake.jpg"'));
    expect(stored.fileName, 'lake.jpg');
  });

  test('uploadPhoto reports the reason the server refused the photo', () async {
    final picked = PickedPhoto(name: 'a.jpg', sizeBytes: 3, readBytes: () async => Uint8List(3));

    expect(
      () => client(() => _json({
                'result': null,
                'errors': [
                  {'code': 'photo.marker.limit', 'message': 'A marker can have at most 20 photos'},
                ],
                'isError': true,
              }, 400)).uploadPhoto('trip-1', picked, markerId: 'm-1'),
      throwsA(isA<ApiException>().having((e) => e.code, 'code', 'photo.marker.limit')),
    );
  });

  test('getPhotoBytes downloads the thumbnail with the token', () async {
    final bytes = await client(() => http.Response.bytes([1, 2, 3], 200, headers: {'content-type': 'image/jpeg'}))
        .getPhotoBytes('trip-1', 'p-1', thumbnail: true);

    expect(sent.url.path, '/api/trips/trip-1/photos/p-1/thumbnail');
    expect(sent.headers['Authorization'], 'Bearer jwt-123');
    expect(bytes, [1, 2, 3]);
  });

  test('getPhotoBytes of a missing photo fails with the status', () async {
    expect(
      () => client(() => _json({'result': null, 'errors': null, 'isError': true}, 404)).getPhotoBytes('trip-1', 'p-9'),
      throwsA(isA<ApiException>().having((e) => e.statusCode, 'statusCode', 404)),
    );
  });

  test('deletePhoto sends DELETE', () async {
    await client(() => http.Response('', 204)).deletePhoto('trip-1', 'p-1');

    expect(sent.method, 'DELETE');
    expect(sent.url.path, '/api/trips/trip-1/photos/p-1');
  });
}
