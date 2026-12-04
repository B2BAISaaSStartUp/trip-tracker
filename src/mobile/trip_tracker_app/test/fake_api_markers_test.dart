import 'package:flutter_test/flutter_test.dart';
import 'package:trip_tracker_app/core/api/api_exception.dart';
import 'package:trip_tracker_app/core/api/fake_api_client.dart';
import 'package:trip_tracker_app/core/api/trip_marker.dart';

void main() {
  const draft = MarkerDraft(
    title: 'Picnic',
    description: 'Lunch by the river',
    category: MarkerCategory.food,
    latitude: 48.2,
    longitude: 24.6,
  );

  FakeApiClient demo() => FakeApiClient(delay: Duration.zero);

  test('demo markers use only the current categories', () async {
    final all = [
      ...await demo().getMarkers(FakeApiClient.carpathiansId),
      ...await demo().getMarkers(FakeApiClient.lvivId),
    ];

    expect(all.map((m) => m.category).toSet(), everyElement(isIn(MarkerCategory.values)));
    expect(all, isNotEmpty);
  });

  test('createMarker adds a marker that getMarkers then returns', () async {
    final api = demo();
    final before = (await api.getMarkers(FakeApiClient.lvivId)).length;

    final created = await api.createMarker(FakeApiClient.lvivId, draft);

    final after = await api.getMarkers(FakeApiClient.lvivId);
    expect(after, hasLength(before + 1));
    expect(after.last.id, created.id);
    expect(created.title, 'Picnic');
    expect(created.category, MarkerCategory.food);
  });

  test('updateMarker replaces the marker in place', () async {
    final api = demo();
    final original = (await api.getMarkers(FakeApiClient.lvivId)).first;

    final updated = await api.updateMarker(FakeApiClient.lvivId, original.id, draft);

    final list = await api.getMarkers(FakeApiClient.lvivId);
    expect(updated.id, original.id);
    expect(list.first.title, 'Picnic');
  });

  test('deleteMarker removes the marker', () async {
    final api = demo();
    final victim = (await api.getMarkers(FakeApiClient.lvivId)).first;

    await api.deleteMarker(FakeApiClient.lvivId, victim.id);

    expect((await api.getMarkers(FakeApiClient.lvivId)).map((m) => m.id), isNot(contains(victim.id)));
  });

  test('changing or deleting an unknown marker is a 404', () async {
    final api = demo();

    await expectLater(
      api.updateMarker(FakeApiClient.lvivId, 'nope', draft),
      throwsA(isA<ApiException>().having((e) => e.statusCode, 'statusCode', 404)),
    );
    await expectLater(
      api.deleteMarker(FakeApiClient.lvivId, 'nope'),
      throwsA(isA<ApiException>().having((e) => e.statusCode, 'statusCode', 404)),
    );
  });

  test('edits made by one client do not leak into another: the demo lists are copied', () async {
    final first = demo();
    await first.createMarker(FakeApiClient.lvivId, draft);

    final second = demo();

    expect(
      (await second.getMarkers(FakeApiClient.lvivId)).map((m) => m.title),
      isNot(contains('Picnic')),
    );
  });
}
