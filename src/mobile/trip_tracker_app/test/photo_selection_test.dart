import 'dart:typed_data';

import 'package:flutter_test/flutter_test.dart';
import 'package:trip_tracker_app/core/api/api_exception.dart';
import 'package:trip_tracker_app/core/api/fake_api_client.dart';
import 'package:trip_tracker_app/core/api/trip_marker.dart';
import 'package:trip_tracker_app/core/api/trip_photo.dart';
import 'package:trip_tracker_app/core/photos/photo_limits.dart';
import 'package:trip_tracker_app/core/photos/photo_selection.dart';
import 'package:trip_tracker_app/core/photos/picked_photo.dart';

const _trip = FakeApiClient.carpathiansId;
const _marker = 'm-1';

PickedPhoto _photo(String name, {int size = 1000}) =>
    PickedPhoto(name: name, sizeBytes: size, readBytes: () async => Uint8List.fromList([1, 2, 3]));

/// Fails the first [failures] uploads, as when the network drops.
class _FlakyUploads extends FakeApiClient {
  _FlakyUploads(this.failures) : super(delay: Duration.zero);

  int failures;

  @override
  Future<TripPhoto> uploadPhoto(String tripId, PickedPhoto photo, {String? markerId}) {
    if (failures > 0) {
      failures--;
      photoUploads++;
      throw const ApiException('Cannot reach the server. Check the connection and try again.');
    }
    return super.uploadPhoto(tripId, photo, markerId: markerId);
  }
}

void main() {
  late FakeApiClient api;
  late PhotoSelection selection;

  setUp(() {
    api = FakeApiClient(delay: Duration.zero);
    selection = PhotoSelection(api: api, tripId: _trip, markerId: _marker);
  });

  // TT-32: a photo over 15 MB is refused on the phone, before any request.
  test('a photo over 15 MB is refused before it is uploaded', () async {
    final problems = selection.add([_photo('big.jpg', size: PhotoLimits.maxFileBytes + 1)], attached: 0);
    await selection.upload();

    expect(problems.single, contains('larger than 15 MB'));
    expect(selection.pending, isEmpty);
    expect(api.photoUploads, 0);
  });

  test('a photo of exactly 15 MB is accepted', () {
    final problems = selection.add([_photo('edge.jpg', size: PhotoLimits.maxFileBytes)], attached: 0);

    expect(problems, isEmpty);
    expect(selection.pending, hasLength(1));
  });

  test('only JPEG, PNG and HEIC are accepted', () {
    final problems = selection.add(
      [_photo('a.JPG'), _photo('b.png'), _photo('c.heic'), _photo('d.gif'), _photo('no-extension')],
      attached: 0,
    );

    expect(selection.pending.map((p) => p.file.name), ['a.JPG', 'b.png', 'c.heic']);
    expect(problems, hasLength(2));
  });

  // FR-16: at most 20 photos per marker, counting those already on it.
  test('the 21st photo of a marker is refused', () {
    final problems = selection.add([_photo('19.jpg'), _photo('20.jpg'), _photo('21.jpg')], attached: 18);

    expect(selection.pending.map((p) => p.file.name), ['19.jpg', '20.jpg']);
    expect(problems.single, contains('at most 20 photos'));
    expect(selection.room(18), 0);
  });

  test('upload sends the chosen photos and clears them', () async {
    selection.add([_photo('a.jpg'), _photo('b.png')], attached: 0);

    final stored = await selection.upload();

    expect(stored.map((p) => p.fileName), ['a.jpg', 'b.png']);
    expect(stored.every((p) => p.markerId == _marker), isTrue);
    expect(selection.pending, isEmpty);
    expect(await api.getPhotos(_trip, markerId: _marker), hasLength(2));
  });

  // TT-32: a failed upload keeps the choice, so the user can retry without choosing the photo again.
  test('a failed upload keeps the photo chosen with the reason, and a retry uploads it', () async {
    final flaky = _FlakyUploads(1);
    final retrying = PhotoSelection(api: flaky, tripId: _trip, markerId: _marker)
      ..add([_photo('a.jpg'), _photo('b.jpg')], attached: 0);

    final first = await retrying.upload();

    expect(first.map((p) => p.fileName), ['b.jpg']);
    expect(retrying.pending.single.file.name, 'a.jpg');
    expect(retrying.pending.single.error, contains('Cannot reach the server'));

    final second = await retrying.upload();

    expect(second.map((p) => p.fileName), ['a.jpg']);
    expect(retrying.pending, isEmpty);
    expect(await flaky.getPhotos(_trip, markerId: _marker), hasLength(2));
  });

  test('photos of the trip itself have no limit of 20', () {
    final forTrip = PhotoSelection(api: api, tripId: _trip);

    final problems = forTrip.add([_photo('a.jpg'), _photo('b.jpg')], attached: 150);

    expect(problems, isEmpty);
    expect(forTrip.pending, hasLength(2));
  });

  test('a chosen photo can be discarded before the upload', () {
    selection.add([_photo('a.jpg')], attached: 0);

    selection.discard(selection.pending.single);

    expect(selection.pending, isEmpty);
  });

  test('the demo keeps the photos of a deleted marker in the gallery', () async {
    final markers = await api.getMarkers(_trip);
    final marker = markers.first;
    final selectionOnMarker = PhotoSelection(api: api, tripId: _trip, markerId: marker.id)
      ..add([_photo('a.jpg')], attached: 0);
    await selectionOnMarker.upload();

    await api.deleteMarker(_trip, marker.id);

    final gallery = await api.getPhotos(_trip);
    expect(gallery.single.markerId, isNull);
    expect(gallery.single.fileName, 'a.jpg');
    expect(markers, isA<List<TripMarker>>());
  });
}
