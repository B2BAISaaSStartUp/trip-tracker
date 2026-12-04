import 'package:flutter_test/flutter_test.dart';
import 'package:trip_tracker_app/core/api/trip_marker.dart';

void main() {
  group('MarkerCategory', () {
    test('has exactly the five categories of the API, and no Transport', () {
      expect(
        MarkerCategory.values.map((c) => c.name),
        ['other', 'lodging', 'food', 'landmark', 'nature'],
      );
    });
  });

  group('MarkerDraft.toJson', () {
    test('uses the names of the API and sends the date as a day', () {
      final draft = MarkerDraft(
        title: 'Camp',
        description: 'Near the lake',
        category: MarkerCategory.lodging,
        latitude: 48.1,
        longitude: 24.5,
        visitDate: DateTime(2026, 7, 3),
      );

      expect(draft.toJson(), {
        'title': 'Camp',
        'description': 'Near the lake',
        'category': 'Lodging',
        'latitude': 48.1,
        'longitude': 24.5,
        'visitDate': '2026-07-03',
      });
    });

    test('names every category the way the API does, and each name reads back as the same category', () {
      expect(
        MarkerCategory.values.map(MarkerDraft.categoryName),
        ['Other', 'Lodging', 'Food', 'Landmark', 'Nature'],
      );
      for (final category in MarkerCategory.values) {
        expect(MarkerCategory.fromJson(MarkerDraft.categoryName(category)), category);
      }
    });

    test('sends null for what is empty: changing a marker replaces every field', () {
      const draft = MarkerDraft(title: 'Camp', category: MarkerCategory.other, latitude: 1, longitude: 2);

      expect(draft.toJson()['description'], isNull);
      expect(draft.toJson().containsKey('visitDate'), isTrue);
      expect(draft.toJson()['visitDate'], isNull);
    });

    test('pads the month and the day', () {
      expect(MarkerDraft.formatDate(DateTime(2026, 1, 5)), '2026-01-05');
    });
  });
}
