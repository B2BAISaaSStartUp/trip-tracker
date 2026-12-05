import 'dart:async';

import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:trip_tracker_app/core/api/api_exception.dart';
import 'package:trip_tracker_app/core/api/trip.dart';
import 'package:trip_tracker_app/features/map/marker_form_sheet.dart' show DatePicker;
import 'package:trip_tracker_app/features/trips/trip_form_sheet.dart';
import 'package:trip_tracker_app/theme/app_theme.dart';

const _titleField = ValueKey('trip-title');
const _descriptionField = ValueKey('trip-description');
const _startButton = ValueKey('trip-start');
const _endButton = ValueKey('trip-end');

void _tallScreen(WidgetTester tester) {
  tester.view.physicalSize = const Size(900, 2000);
  tester.view.devicePixelRatio = 1;
  addTearDown(tester.view.reset);
}

/// A date picker that answers with [days] one after another.
DatePicker _pickInTurn(List<DateTime?> days) {
  final answers = List.of(days);
  return (_, _) async => answers.removeAt(0);
}

void main() {
  late List<TripDraft> saved;
  late Object? failure;
  Completer<void>? gate;

  setUp(() {
    saved = [];
    failure = null;
    gate = null;
  });

  Future<void> save(TripDraft draft) async {
    saved.add(draft);
    await gate?.future;
    final error = failure;
    if (error != null) {
      throw error;
    }
  }

  Future<void> open(WidgetTester tester, {Trip? trip, DatePicker? pickDate}) async {
    _tallScreen(tester);

    // Pushed as a route, so that the form can close itself after saving.
    final navigator = GlobalKey<NavigatorState>();
    await tester.pumpWidget(MaterialApp(navigatorKey: navigator, theme: AppTheme.dark(), home: const Scaffold()));
    unawaited(navigator.currentState!.push(MaterialPageRoute<void>(
      builder: (_) => Scaffold(body: TripFormSheet(trip: trip, onSave: save, pickDate: pickDate)),
    )));
    await tester.pumpAndSettle();
  }

  Future<void> chooseDates(WidgetTester tester) async {
    await tester.tap(find.byKey(_startButton));
    await tester.pump();
    await tester.tap(find.byKey(_endButton));
    await tester.pump();
  }

  Future<void> tapSave(WidgetTester tester) async {
    await tester.tap(find.text('Save'));
    await tester.pump();
  }

  group('a new trip', () {
    testWidgets('starts empty', (tester) async {
      await open(tester);

      expect(find.text('New trip'), findsOneWidget);
      expect(find.text('Start date'), findsOneWidget);
      expect(find.text('End date'), findsOneWidget);
    });

    testWidgets('an empty title is rejected, and nothing is saved', (tester) async {
      await open(tester, pickDate: _pickInTurn([DateTime(2026, 7, 12), DateTime(2026, 7, 18)]));
      await chooseDates(tester);

      await tapSave(tester);

      expect(find.text('Title is required'), findsOneWidget);
      expect(saved, isEmpty);
    });

    testWidgets('a title of only spaces counts as empty', (tester) async {
      await open(tester, pickDate: _pickInTurn([DateTime(2026, 7, 12), DateTime(2026, 7, 18)]));
      await tester.enterText(find.byKey(_titleField), '    ');
      await chooseDates(tester);

      await tapSave(tester);

      expect(find.text('Title is required'), findsOneWidget);
      expect(saved, isEmpty);
    });

    testWidgets('a title over 200 characters is refused', (tester) async {
      await open(tester, pickDate: _pickInTurn([DateTime(2026, 7, 12), DateTime(2026, 7, 18)]));
      await tester.enterText(find.byKey(_titleField), 'a' * 201);
      await chooseDates(tester);

      await tapSave(tester);

      expect(find.text('Title must be at most 200 characters'), findsOneWidget);
      expect(saved, isEmpty);
    });

    testWidgets('a description over 4000 characters is refused', (tester) async {
      await open(tester, pickDate: _pickInTurn([DateTime(2026, 7, 12), DateTime(2026, 7, 18)]));
      await tester.enterText(find.byKey(_titleField), 'Alps');
      await tester.enterText(find.byKey(_descriptionField), 'a' * 4001);
      await chooseDates(tester);

      await tapSave(tester);

      expect(find.text('Description must be at most 4000 characters'), findsOneWidget);
      expect(saved, isEmpty);
    });

    testWidgets('both dates are required', (tester) async {
      await open(tester);
      await tester.enterText(find.byKey(_titleField), 'Alps');

      await tapSave(tester);

      expect(find.text('Choose the start and end dates'), findsOneWidget);
      expect(saved, isEmpty);
    });

    testWidgets('an end before the start is rejected, and nothing is saved', (tester) async {
      await open(tester, pickDate: _pickInTurn([DateTime(2026, 7, 12), DateTime(2026, 7, 11)]));
      await tester.enterText(find.byKey(_titleField), 'Alps');
      await chooseDates(tester);

      await tapSave(tester);

      expect(find.text('End date must not be before the start date'), findsOneWidget);
      expect(saved, isEmpty);
    });

    testWidgets('the complaint about the dates goes away once they are right', (tester) async {
      await open(
        tester,
        pickDate: _pickInTurn([DateTime(2026, 7, 12), DateTime(2026, 7, 11), DateTime(2026, 7, 13)]),
      );
      await tester.enterText(find.byKey(_titleField), 'Alps');
      await chooseDates(tester);
      await tapSave(tester);

      await tester.tap(find.byKey(_endButton));
      await tester.pump();

      expect(find.text('End date must not be before the start date'), findsNothing);
    });

    testWidgets('a trip of one day is saved with the trimmed texts and only the day of each date', (tester) async {
      await open(tester, pickDate: _pickInTurn([DateTime(2026, 7, 12, 18, 30), DateTime(2026, 7, 12, 9)]));
      await tester.enterText(find.byKey(_titleField), '  Alps  ');
      await tester.enterText(find.byKey(_descriptionField), '  Hiking  ');
      await chooseDates(tester);
      expect(find.text('Start: 12 Jul 2026'), findsOneWidget);
      expect(find.text('End: 12 Jul 2026'), findsOneWidget);

      await tapSave(tester);

      final draft = saved.single;
      expect(draft.title, 'Alps');
      expect(draft.description, 'Hiking');
      expect(draft.startDate, DateTime(2026, 7, 12));
      expect(draft.endDate, DateTime(2026, 7, 12));
    });

    testWidgets('an empty description is saved as none', (tester) async {
      await open(tester, pickDate: _pickInTurn([DateTime(2026, 7, 12), DateTime(2026, 7, 18)]));
      await tester.enterText(find.byKey(_titleField), 'Alps');
      await chooseDates(tester);

      await tapSave(tester);

      expect(saved.single.description, isNull);
    });

    testWidgets('closing the picker without a choice changes nothing', (tester) async {
      await open(tester, pickDate: _pickInTurn([null]));

      await tester.tap(find.byKey(_startButton));
      await tester.pump();

      expect(find.text('Start date'), findsOneWidget);
    });
  });

  group('changing a trip', () {
    final trip = Trip(
      id: 'trip-1',
      title: 'Alps',
      description: 'Hiking',
      startDate: DateTime(2026, 7, 12),
      endDate: DateTime(2026, 7, 18),
      accessLevel: TripAccessLevel.private,
    );

    testWidgets('shows the values of the trip', (tester) async {
      await open(tester, trip: trip);

      expect(find.text('Edit trip'), findsOneWidget);
      expect(find.text('Alps'), findsOneWidget);
      expect(find.text('Hiking'), findsOneWidget);
      expect(find.text('Start: 12 Jul 2026'), findsOneWidget);
      expect(find.text('End: 18 Jul 2026'), findsOneWidget);
    });

    testWidgets('saves the new title and keeps the dates', (tester) async {
      await open(tester, trip: trip);
      await tester.enterText(find.byKey(_titleField), 'High Alps');

      await tapSave(tester);

      final draft = saved.single;
      expect(draft.title, 'High Alps');
      expect(draft.description, 'Hiking');
      expect(draft.startDate, DateTime(2026, 7, 12));
      expect(draft.endDate, DateTime(2026, 7, 18));
    });
  });

  group('saving', () {
    final trip = Trip(
      id: 'trip-1',
      title: 'Alps',
      startDate: DateTime(2026, 7, 12),
      endDate: DateTime(2026, 7, 18),
      accessLevel: TripAccessLevel.private,
    );

    testWidgets('a message of the server is shown and the form stays open', (tester) async {
      failure = const ApiException('EndDate must not be earlier than StartDate', statusCode: 400);
      await open(tester, trip: trip);

      await tester.tap(find.text('Save'));
      await tester.pumpAndSettle();

      expect(find.text('EndDate must not be earlier than StartDate'), findsOneWidget);
      expect(find.text('Edit trip'), findsOneWidget);
      expect(find.text('Save'), findsOneWidget); // Not stuck on a spinner.
    });

    testWidgets('an unexpected failure shows a general message, not its text', (tester) async {
      failure = const FormatException('bad answer');
      await open(tester, trip: trip);

      await tester.tap(find.text('Save'));
      await tester.pumpAndSettle();

      expect(find.text('Something went wrong. Try again.'), findsOneWidget);
      expect(find.textContaining('bad answer'), findsNothing);
    });

    testWidgets('while it is on its way there is a spinner and a second tap does nothing', (tester) async {
      gate = Completer<void>();
      await open(tester, trip: trip);

      await tapSave(tester);
      expect(find.byType(CircularProgressIndicator), findsOneWidget);

      await tester.tap(find.byType(FilledButton), warnIfMissed: false);
      await tester.pump();
      expect(saved, hasLength(1));

      gate!.complete();
      await tester.pumpAndSettle();
    });
  });

  group('as a sheet', () {
    Future<void> openSheet(WidgetTester tester) async {
      _tallScreen(tester);
      final trip = Trip(
        id: 'trip-1',
        title: 'Alps',
        startDate: DateTime(2026, 7, 12),
        endDate: DateTime(2026, 7, 18),
        accessLevel: TripAccessLevel.private,
      );
      await tester.pumpWidget(MaterialApp(
        theme: AppTheme.dark(),
        home: Builder(
          builder: (context) => Scaffold(
            body: Center(
              child: TextButton(
                onPressed: () => showTripForm(context, trip: trip, onSave: save),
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

      await tester.tap(find.text('Save'));
      await tester.pumpAndSettle();

      expect(saved, hasLength(1));
      expect(find.text('Edit trip'), findsNothing);
    });

    testWidgets('Cancel closes it without saving', (tester) async {
      await openSheet(tester);

      await tester.tap(find.text('Cancel'));
      await tester.pumpAndSettle();

      expect(find.text('Edit trip'), findsNothing);
      expect(saved, isEmpty);
    });
  });
}
