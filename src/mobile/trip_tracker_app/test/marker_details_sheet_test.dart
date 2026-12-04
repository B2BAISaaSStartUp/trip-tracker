import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:trip_tracker_app/core/api/trip_marker.dart';
import 'package:trip_tracker_app/features/map/marker_details_sheet.dart';
import 'package:trip_tracker_app/theme/app_theme.dart';

final _marker = TripMarker(
  id: 'm-1',
  title: 'Hoverla summit',
  description: 'The highest point of Ukraine, 2061 m.',
  category: MarkerCategory.landmark,
  latitude: 48.16,
  longitude: 24.5,
  visitDate: DateTime(2026, 7, 13),
);

void _tallScreen(WidgetTester tester) {
  tester.view.physicalSize = const Size(900, 1600);
  tester.view.devicePixelRatio = 1;
  addTearDown(tester.view.reset);
}

/// A screen with one button that runs [onPressed] with a context under the app.
Future<void> _host(WidgetTester tester, void Function(BuildContext context) onPressed) async {
  _tallScreen(tester);
  await tester.pumpWidget(MaterialApp(
    theme: AppTheme.dark(),
    home: Builder(
      builder: (context) => Scaffold(
        body: Center(child: TextButton(onPressed: () => onPressed(context), child: const Text('Go'))),
      ),
    ),
  ));
  await tester.tap(find.text('Go'));
  await tester.pumpAndSettle();
}

void main() {
  group('MarkerDetailsSheet', () {
    Future<List<MarkerAction>> open(WidgetTester tester, TripMarker marker) async {
      _tallScreen(tester);
      final actions = <MarkerAction>[];
      await tester.pumpWidget(MaterialApp(
        theme: AppTheme.dark(),
        home: Scaffold(body: MarkerDetailsSheet(marker: marker, onAction: actions.add)),
      ));
      return actions;
    }

    testWidgets('shows the title, the category with the visit date, and the description', (tester) async {
      await open(tester, _marker);

      expect(find.text('Hoverla summit'), findsOneWidget);
      expect(find.text('Landmark · 2026-07-13'), findsOneWidget);
      expect(find.text('The highest point of Ukraine, 2061 m.'), findsOneWidget);
    });

    testWidgets('without a date or a description it shows just the category', (tester) async {
      await open(
        tester,
        const TripMarker(id: 'm-2', title: 'Coffee', category: MarkerCategory.food, latitude: 1, longitude: 2),
      );

      expect(find.text('Food'), findsOneWidget);
      expect(find.textContaining('·'), findsNothing);
    });

    testWidgets('Edit and Delete report what the user chose', (tester) async {
      final actions = await open(tester, _marker);

      await tester.tap(find.text('Edit'));
      await tester.tap(find.text('Delete'));

      expect(actions, [MarkerAction.edit, MarkerAction.delete]);
    });
  });

  group('showMarkerDetails', () {
    testWidgets('returns the action, and closes the sheet', (tester) async {
      MarkerAction? result;
      await _host(tester, (context) async => result = await showMarkerDetails(context, _marker));
      expect(find.text('Hoverla summit'), findsOneWidget);

      await tester.tap(find.text('Edit'));
      await tester.pumpAndSettle();

      expect(result, MarkerAction.edit);
      expect(find.text('Hoverla summit'), findsNothing);
    });

    testWidgets('returns null when it is dismissed', (tester) async {
      MarkerAction? result = MarkerAction.delete;
      await _host(tester, (context) async => result = await showMarkerDetails(context, _marker));

      await tester.tapAt(const Offset(10, 10)); // The barrier above the sheet.
      await tester.pumpAndSettle();

      expect(result, isNull);
    });
  });

  group('confirmMarkerDeletion', () {
    testWidgets('asks first, naming the marker, and says that photos stay', (tester) async {
      await _host(tester, (context) => confirmMarkerDeletion(context, _marker));

      expect(find.text('Delete marker?'), findsOneWidget);
      expect(find.textContaining('"Hoverla summit"'), findsOneWidget);
      expect(find.textContaining('Photos attached to it stay in the gallery'), findsOneWidget);
      expect(find.text('Cancel'), findsOneWidget);
      expect(find.text('Delete'), findsOneWidget);
    });

    testWidgets('Delete confirms', (tester) async {
      bool? result;
      await _host(tester, (context) async => result = await confirmMarkerDeletion(context, _marker));

      await tester.tap(find.text('Delete'));
      await tester.pumpAndSettle();

      expect(result, isTrue);
      expect(find.text('Delete marker?'), findsNothing);
    });

    testWidgets('Cancel does not confirm', (tester) async {
      bool? result;
      await _host(tester, (context) async => result = await confirmMarkerDeletion(context, _marker));

      await tester.tap(find.text('Cancel'));
      await tester.pumpAndSettle();

      expect(result, isFalse);
    });

    testWidgets('tapping outside the dialog does not confirm', (tester) async {
      bool? result;
      await _host(tester, (context) async => result = await confirmMarkerDeletion(context, _marker));

      await tester.tapAt(const Offset(5, 5));
      await tester.pumpAndSettle();

      expect(result, isFalse);
    });
  });
}
