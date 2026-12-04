import 'dart:async';

import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:trip_tracker_app/core/api/api_exception.dart';
import 'package:trip_tracker_app/core/api/trip_marker.dart';
import 'package:trip_tracker_app/features/common/marker_style.dart';
import 'package:trip_tracker_app/features/map/marker_form_sheet.dart';
import 'package:trip_tracker_app/theme/app_theme.dart';

const _titleField = ValueKey('marker-title');
const _descriptionField = ValueKey('marker-description');
const _dateButton = ValueKey('marker-date');

void _tallScreen(WidgetTester tester) {
  tester.view.physicalSize = const Size(900, 2000);
  tester.view.devicePixelRatio = 1;
  addTearDown(tester.view.reset);
}

void main() {
  late List<MarkerDraft> saved;
  late Object? failure;
  Completer<void>? gate;

  setUp(() {
    saved = [];
    failure = null;
    gate = null;
  });

  Future<void> save(MarkerDraft draft) async {
    saved.add(draft);
    await gate?.future;
    final error = failure;
    if (error != null) {
      throw error;
    }
  }

  Future<void> open(
    WidgetTester tester, {
    TripMarker? marker,
    DatePicker? pickDate,
    double latitude = 48.1234567,
    double longitude = 24.7654321,
  }) async {
    _tallScreen(tester);

    // Pushed as a route, so that the form can close itself after saving, as it does over the map.
    final navigator = GlobalKey<NavigatorState>();
    await tester.pumpWidget(MaterialApp(navigatorKey: navigator, theme: AppTheme.dark(), home: const Scaffold()));
    unawaited(navigator.currentState!.push(MaterialPageRoute<void>(
      builder: (_) => Scaffold(
        body: MarkerFormSheet(
          latitude: latitude,
          longitude: longitude,
          marker: marker,
          onSave: save,
          pickDate: pickDate,
        ),
      ),
    )));
    await tester.pumpAndSettle();
  }

  bool selected(WidgetTester tester, MarkerCategory category) =>
      tester.widget<ChoiceChip>(find.byKey(ValueKey('category-${category.name}'))).selected;

  group('a new marker', () {
    testWidgets('shows where it will be placed', (tester) async {
      await open(tester);

      expect(find.text('New marker'), findsOneWidget);
      expect(find.text('48.12346, 24.76543'), findsOneWidget);
    });

    testWidgets('the title is required, and nothing is saved without it', (tester) async {
      await open(tester);

      await tester.tap(find.text('Save'));
      await tester.pump();

      expect(find.text('Title is required'), findsOneWidget);
      expect(saved, isEmpty);
    });

    testWidgets('a title of only spaces counts as empty', (tester) async {
      await open(tester);
      await tester.enterText(find.byKey(_titleField), '    ');

      await tester.tap(find.text('Save'));
      await tester.pump();

      expect(find.text('Title is required'), findsOneWidget);
      expect(saved, isEmpty);
    });

    testWidgets('a title over 200 characters is refused', (tester) async {
      await open(tester);
      await tester.enterText(find.byKey(_titleField), 'a' * 201);

      await tester.tap(find.text('Save'));
      await tester.pump();

      expect(find.text('Title must be at most 200 characters'), findsOneWidget);
      expect(saved, isEmpty);
    });

    testWidgets('a description over 2000 characters is refused', (tester) async {
      await open(tester);
      await tester.enterText(find.byKey(_titleField), 'Camp');
      await tester.enterText(find.byKey(_descriptionField), 'a' * 2001);

      await tester.tap(find.text('Save'));
      await tester.pump();

      expect(find.text('Description must be at most 2000 characters'), findsOneWidget);
      expect(saved, isEmpty);
    });

    testWidgets('offers the five categories, and no Transport', (tester) async {
      await open(tester);

      expect(find.byType(ChoiceChip), findsNWidgets(5));
      for (final category in MarkerCategory.values) {
        expect(find.widgetWithText(ChoiceChip, category.label), findsOneWidget, reason: category.name);
      }

      for (final gone in ['Transport', 'Sight', 'Accommodation']) {
        expect(find.text(gone), findsNothing, reason: gone);
      }
    });

    testWidgets('starts on Other, and one category is chosen at a time', (tester) async {
      await open(tester);
      expect(selected(tester, MarkerCategory.other), isTrue);

      await tester.tap(find.byKey(const ValueKey('category-nature')));
      await tester.pump();

      expect(selected(tester, MarkerCategory.nature), isTrue);
      expect(selected(tester, MarkerCategory.other), isFalse);
    });

    testWidgets('saves the trimmed title, the chosen category and the tapped position', (tester) async {
      await open(tester, latitude: 48.1, longitude: 24.5);
      await tester.enterText(find.byKey(_titleField), '  Camp  ');
      await tester.tap(find.byKey(const ValueKey('category-lodging')));

      await tester.tap(find.text('Save'));
      await tester.pumpAndSettle();

      final draft = saved.single;
      expect(draft.title, 'Camp');
      expect(draft.category, MarkerCategory.lodging);
      expect(draft.latitude, 48.1);
      expect(draft.longitude, 24.5);
      expect(draft.description, isNull);
      expect(draft.visitDate, isNull);
    });

    testWidgets('saves the description when there is one', (tester) async {
      await open(tester);
      await tester.enterText(find.byKey(_titleField), 'Camp');
      await tester.enterText(find.byKey(_descriptionField), '  By the lake  ');

      await tester.tap(find.text('Save'));
      await tester.pumpAndSettle();

      expect(saved.single.description, 'By the lake');
    });
  });

  group('the visit date', () {
    testWidgets('is optional and starts empty', (tester) async {
      await open(tester);

      expect(find.text('Visit date (optional)'), findsOneWidget);
      expect(find.byTooltip('Clear the date'), findsNothing);
    });

    testWidgets('shows the chosen day, keeps only the day, and saves it', (tester) async {
      await open(tester, pickDate: (_, _) async => DateTime(2026, 7, 12, 15, 30));
      await tester.enterText(find.byKey(_titleField), 'Camp');

      await tester.tap(find.byKey(_dateButton));
      await tester.pump();
      expect(find.text('2026-07-12'), findsOneWidget);

      await tester.tap(find.text('Save'));
      await tester.pumpAndSettle();

      expect(saved.single.visitDate, DateTime(2026, 7, 12));
    });

    testWidgets('closing the picker without a choice changes nothing', (tester) async {
      await open(tester, pickDate: (_, _) async => null);

      await tester.tap(find.byKey(_dateButton));
      await tester.pump();

      expect(find.text('Visit date (optional)'), findsOneWidget);
    });

    testWidgets('clearing the date removes it from what is saved', (tester) async {
      await open(tester, pickDate: (_, _) async => DateTime(2026, 7, 12));
      await tester.enterText(find.byKey(_titleField), 'Camp');
      await tester.tap(find.byKey(_dateButton));
      await tester.pump();
      expect(find.text('2026-07-12'), findsOneWidget);

      await tester.tap(find.byTooltip('Clear the date'));
      await tester.pump();
      expect(find.text('Visit date (optional)'), findsOneWidget);

      await tester.tap(find.text('Save'));
      await tester.pump();

      expect(saved.single.visitDate, isNull);
    });
  });

  group('changing a marker', () {
    final marker = TripMarker(
      id: 'm-1',
      title: 'Hoverla summit',
      description: 'The highest point',
      category: MarkerCategory.nature,
      latitude: 48.16,
      longitude: 24.5,
      visitDate: DateTime(2026, 7, 13),
    );

    testWidgets('shows the values of the marker', (tester) async {
      await open(tester, marker: marker, latitude: marker.latitude, longitude: marker.longitude);

      expect(find.text('Edit marker'), findsOneWidget);
      expect(find.text('Hoverla summit'), findsOneWidget);
      expect(find.text('The highest point'), findsOneWidget);
      expect(find.text('2026-07-13'), findsOneWidget);
      expect(selected(tester, MarkerCategory.nature), isTrue);
    });

    testWidgets('saves the changes at the marker\'s own position', (tester) async {
      await open(tester, marker: marker, latitude: marker.latitude, longitude: marker.longitude);
      await tester.enterText(find.byKey(_titleField), 'Hoverla');

      await tester.tap(find.text('Save'));
      await tester.pump();

      final draft = saved.single;
      expect(draft.title, 'Hoverla');
      expect(draft.category, MarkerCategory.nature);
      expect(draft.latitude, 48.16);
      expect(draft.longitude, 24.5);
      expect(draft.visitDate, DateTime(2026, 7, 13));
    });
  });

  group('saving', () {
    testWidgets('a message of the server is shown and the form stays open', (tester) async {
      failure = const ApiException('The trip is read-only', statusCode: 403);
      await open(tester);
      await tester.enterText(find.byKey(_titleField), 'Camp');

      await tester.tap(find.text('Save'));
      await tester.pumpAndSettle();

      expect(find.text('The trip is read-only'), findsOneWidget);
      expect(find.text('New marker'), findsOneWidget);
      expect(find.text('Save'), findsOneWidget); // Not stuck on a spinner.
    });

    testWidgets('an unexpected failure shows a general message', (tester) async {
      failure = const FormatException('bad answer');
      await open(tester);
      await tester.enterText(find.byKey(_titleField), 'Camp');

      await tester.tap(find.text('Save'));
      await tester.pumpAndSettle();

      expect(find.text('Something went wrong. Try again.'), findsOneWidget);
    });

    testWidgets('while it is on its way there is a spinner and a second tap does nothing', (tester) async {
      gate = Completer<void>();
      await open(tester);
      await tester.enterText(find.byKey(_titleField), 'Camp');

      await tester.tap(find.text('Save'));
      await tester.pump();
      expect(find.byType(CircularProgressIndicator), findsOneWidget);

      await tester.tap(find.byType(FilledButton), warnIfMissed: false);
      await tester.pump();
      expect(saved, hasLength(1));

      gate!.complete();
      await tester.pumpAndSettle();
    });
  });

  group('as a sheet over the map', () {
    Future<void> openSheet(WidgetTester tester) async {
      _tallScreen(tester);
      await tester.pumpWidget(MaterialApp(
        theme: AppTheme.dark(),
        home: Builder(
          builder: (context) => Scaffold(
            body: Center(
              child: TextButton(
                onPressed: () => showMarkerForm(context, latitude: 1, longitude: 2, onSave: save),
                child: const Text('Open'),
              ),
            ),
          ),
        ),
      ));
      await tester.tap(find.text('Open'));
      await tester.pumpAndSettle();
    }

    testWidgets('closes after a successful save', (tester) async {
      await openSheet(tester);
      expect(find.text('New marker'), findsOneWidget);
      await tester.enterText(find.byKey(_titleField), 'Camp');

      await tester.tap(find.text('Save'));
      await tester.pumpAndSettle();

      expect(saved, hasLength(1));
      expect(find.text('New marker'), findsNothing);
    });

    testWidgets('stays open when saving fails', (tester) async {
      failure = const ApiException('Nope');
      await openSheet(tester);
      await tester.enterText(find.byKey(_titleField), 'Camp');

      await tester.tap(find.text('Save'));
      await tester.pumpAndSettle();

      expect(find.text('New marker'), findsOneWidget);
    });

    testWidgets('Cancel closes it without saving', (tester) async {
      await openSheet(tester);

      await tester.tap(find.text('Cancel'));
      await tester.pumpAndSettle();

      expect(find.text('New marker'), findsNothing);
      expect(saved, isEmpty);
    });
  });
}
