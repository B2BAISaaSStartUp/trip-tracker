import 'dart:typed_data';

import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:trip_tracker_app/core/api/trip_marker.dart';
import 'package:trip_tracker_app/core/photos/photo_limits.dart';
import 'package:trip_tracker_app/core/photos/photo_picker.dart';
import 'package:trip_tracker_app/core/photos/picked_photo.dart';
import 'package:trip_tracker_app/features/map/marker_form_sheet.dart';
import 'package:trip_tracker_app/theme/app_theme.dart';

class _FakePicker implements PhotoPicker {
  List<PickedPhoto> next = const [];

  @override
  Future<List<PickedPhoto>> pickFromGallery({required int limit}) async => next.take(limit).toList();

  @override
  Future<PickedPhoto?> takePhoto() async => next.isEmpty ? null : next.first;
}

PickedPhoto _photo(String name, {int size = 100}) =>
    PickedPhoto(name: name, sizeBytes: size, readBytes: () async => Uint8List(3));

void main() {
  late _FakePicker picker;
  late List<PickedPhoto>? returned;

  setUp(() {
    picker = _FakePicker();
    returned = null;
  });

  /// Opens the form the way the map does and keeps what it returns when it closes.
  Future<void> open(WidgetTester tester, {TripMarker? marker}) async {
    tester.view.physicalSize = const Size(900, 2200);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);

    await tester.pumpWidget(MaterialApp(
      theme: AppTheme.dark(),
      home: Scaffold(
        body: Builder(
          builder: (context) => TextButton(
            onPressed: () async => returned = await showMarkerForm(
              context,
              latitude: 50.45,
              longitude: 30.52,
              marker: marker,
              photoPicker: picker,
              onSave: (_) async {},
            ),
            child: const Text('open'),
          ),
        ),
      ),
    ));
    await tester.tap(find.text('open'));
    await tester.pumpAndSettle();
  }

  testWidgets('a new marker offers photos right in the form', (tester) async {
    await open(tester);

    expect(find.text('Photos (optional)'), findsOneWidget);
    expect(find.text('0 / 20'), findsOneWidget);
    expect(find.text('Gallery'), findsOneWidget);
    expect(find.text('Camera'), findsOneWidget);
  });

  testWidgets('the chosen photos are listed, can be removed, and come back with the saved marker', (tester) async {
    await open(tester);
    picker.next = [_photo('lake.jpg'), _photo('hut.png')];

    await tester.tap(find.text('Gallery'));
    await tester.pumpAndSettle();
    expect(find.text('lake.jpg'), findsOneWidget);
    expect(find.text('2 / 20'), findsOneWidget);

    tester.widget<InputChip>(find.widgetWithText(InputChip, 'hut.png')).onDeleted!();
    await tester.pumpAndSettle();
    expect(find.text('hut.png'), findsNothing);
    await tester.enterText(find.byKey(const ValueKey('marker-title')), 'Lake');
    await tester.tap(find.text('Save'));
    await tester.pumpAndSettle();

    expect(returned!.map((p) => p.name), ['lake.jpg']);
  });

  testWidgets('a photo over 15 MB is refused in the form', (tester) async {
    await open(tester);
    picker.next = [_photo('big.jpg', size: PhotoLimits.maxFileBytes + 1)];

    await tester.tap(find.text('Gallery'));
    await tester.pumpAndSettle();

    expect(find.textContaining('larger than 15 MB'), findsOneWidget);
    expect(find.text('0 / 20'), findsOneWidget);
  });

  testWidgets('a cancelled form returns no photos', (tester) async {
    await open(tester);
    picker.next = [_photo('lake.jpg')];
    await tester.tap(find.text('Gallery'));
    await tester.pumpAndSettle();

    await tester.tap(find.text('Cancel'));
    await tester.pumpAndSettle();

    expect(returned, isEmpty);
  });

  testWidgets('changing a marker does not show the photo section', (tester) async {
    await open(
      tester,
      marker: const TripMarker(id: 'm-1', title: 'Lake', category: MarkerCategory.nature, latitude: 50.45, longitude: 30.52),
    );

    expect(find.text('Photos (optional)'), findsNothing);
  });
}
