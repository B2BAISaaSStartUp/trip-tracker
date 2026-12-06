import 'dart:typed_data';

import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:trip_tracker_app/core/api/fake_api_client.dart';
import 'package:trip_tracker_app/core/photos/photo_limits.dart';
import 'package:trip_tracker_app/core/photos/photo_picker.dart';
import 'package:trip_tracker_app/core/photos/picked_photo.dart';
import 'package:trip_tracker_app/features/photos/marker_photos_section.dart';
import 'package:trip_tracker_app/features/photos/photos_section.dart';
import 'package:trip_tracker_app/theme/app_theme.dart';

/// Gives back the photos the test set, as if the user chose them.
class _FakePicker implements PhotoPicker {
  List<PickedPhoto> next = const [];
  int? askedLimit;

  @override
  Future<List<PickedPhoto>> pickFromGallery({required int limit}) async {
    askedLimit = limit;
    return next;
  }

  @override
  Future<PickedPhoto?> takePhoto() async => next.isEmpty ? null : next.first;
}

// A real 1x1 PNG, so Image.memory can decode it.
final _png = Uint8List.fromList(const [
  0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52, 0x00, 0x00,
  0x00, 0x01, 0x00, 0x00, 0x00, 0x01, 0x08, 0x06, 0x00, 0x00, 0x00, 0x1F, 0x15, 0xC4, 0x89, 0x00, 0x00, 0x00,
  0x0D, 0x49, 0x44, 0x41, 0x54, 0x78, 0xDA, 0x63, 0x64, 0x60, 0xF8, 0x5F, 0x0F, 0x00, 0x02, 0x87, 0x01, 0x80,
  0xEB, 0x47, 0xBA, 0x92, 0x00, 0x00, 0x00, 0x00, 0x49, 0x45, 0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82,
]);

PickedPhoto _photo(String name, {int size = 100}) => PickedPhoto(name: name, sizeBytes: size, readBytes: () async => _png);

/// Lets the upload and the image loading run without waiting for every animation to end.
Future<void> _settle(WidgetTester tester) async {
  for (var i = 0; i < 10; i++) {
    await tester.pump(const Duration(milliseconds: 50));
  }
}

void main() {
  late FakeApiClient api;
  late _FakePicker picker;

  Widget host() => MaterialApp(
        theme: AppTheme.dark(),
        home: Scaffold(
          body: SingleChildScrollView(
            child: MarkerPhotosSection(api: api, picker: picker, tripId: FakeApiClient.carpathiansId, markerId: 'm-1'),
          ),
        ),
      );

  setUp(() {
    api = FakeApiClient(delay: Duration.zero);
    picker = _FakePicker();
  });

  testWidgets('a marker without photos says so and offers the gallery and the camera', (tester) async {
    await tester.pumpWidget(host());
    await tester.pumpAndSettle();

    expect(find.text('No photos yet.'), findsOneWidget);
    expect(find.text('0 / 20'), findsOneWidget);
    expect(find.text('Gallery'), findsOneWidget);
    expect(find.text('Camera'), findsOneWidget);
  });

  testWidgets('photos chosen in the gallery are uploaded and shown', (tester) async {
    await tester.pumpWidget(host());
    await tester.pumpAndSettle();
    picker.next = [_photo('a.jpg'), _photo('b.png')];

    await tester.tap(find.text('Gallery'));
    await _settle(tester);

    expect(picker.askedLimit, PhotoLimits.maxPerMarker);
    expect(find.text('2 / 20'), findsOneWidget);
    // Read straight from the fake: awaiting its delayed calls would wait for a clock that only pump moves.
    expect(api.photos[FakeApiClient.carpathiansId]!.where((p) => p.markerId == 'm-1'), hasLength(2));
  });

  testWidgets('photos can be added to the trip itself, without a marker and without the 20 limit', (tester) async {
    await tester.pumpWidget(MaterialApp(
      theme: AppTheme.dark(),
      home: Scaffold(
        body: SingleChildScrollView(
          child: PhotosSection(api: api, tripId: FakeApiClient.carpathiansId, picker: picker, grid: true),
        ),
      ),
    ));
    await tester.pumpAndSettle();
    picker.next = [_photo('view.jpg')];

    await tester.tap(find.text('Gallery'));
    await _settle(tester);

    final gallery = api.photos[FakeApiClient.carpathiansId]!;
    expect(gallery.single.markerId, isNull);
    expect(find.textContaining('/ 20'), findsNothing);
    expect(picker.askedLimit, PhotoLimits.maxPerMarker);
  });

  testWidgets('a photo over 15 MB is refused with a message and never uploaded', (tester) async {
    await tester.pumpWidget(host());
    await tester.pumpAndSettle();
    picker.next = [_photo('big.jpg', size: PhotoLimits.maxFileBytes + 1)];

    await tester.tap(find.text('Gallery'));
    await _settle(tester);

    expect(find.textContaining('larger than 15 MB'), findsOneWidget);
    expect(api.photoUploads, 0);
    expect(find.text('0 / 20'), findsOneWidget);
  });
}
