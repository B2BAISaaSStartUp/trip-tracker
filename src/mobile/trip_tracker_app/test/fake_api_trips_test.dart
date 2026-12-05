import 'package:flutter_test/flutter_test.dart';
import 'package:trip_tracker_app/core/api/api_exception.dart';
import 'package:trip_tracker_app/core/api/fake_api_client.dart';
import 'package:trip_tracker_app/core/api/trip.dart';

final _draft = TripDraft(title: 'Alps', startDate: DateTime(2026, 6, 1), endDate: DateTime(2026, 6, 5));

void main() {
  late FakeApiClient api;

  setUp(() => api = FakeApiClient(delay: Duration.zero));

  Future<Trip> trip(String id) async => (await api.getMyTrips()).firstWhere((t) => t.id == id);

  test('a created trip is private, has a share token and is listed by its start date', () async {
    final created = await api.createTrip(_draft);

    final titles = (await api.getMyTrips()).map((t) => t.title).toList();
    expect(created.accessLevel, TripAccessLevel.private);
    expect(created.shareToken, isNotEmpty);
    expect(titles, ['Carpathians hike', 'Alps', 'Lviv weekend', 'Odesa by the sea']);
  });

  test('updating a trip replaces its fields and keeps its access level and token', () async {
    await api.updateTrip(FakeApiClient.lvivId, _draft);

    final changed = await trip(FakeApiClient.lvivId);
    expect(changed.title, 'Alps');
    expect(changed.description, isNull);
    expect(changed.startDate, DateTime(2026, 6, 1));
    expect(changed.accessLevel, TripAccessLevel.byLink);
    expect(changed.shareToken, 'demo-lviv');
  });

  test('deleting a trip removes it with its route and markers', () async {
    await api.deleteTrip(FakeApiClient.carpathiansId);

    expect((await api.getMyTrips()).map((t) => t.id), isNot(contains(FakeApiClient.carpathiansId)));
    expect(await api.getRoute(FakeApiClient.carpathiansId), isEmpty);
    expect(await api.getMarkers(FakeApiClient.carpathiansId), isEmpty);
  });

  test('changing the access level keeps the share token', () async {
    await api.changeTripAccess(FakeApiClient.odesaId, TripAccessLevel.byLink);

    final changed = await trip(FakeApiClient.odesaId);
    expect(changed.accessLevel, TripAccessLevel.byLink);
    expect(changed.shareToken, 'demo-odesa');
  });

  test('changes of one client leave the demo data of the others alone', () async {
    await api.createTrip(_draft);
    await api.deleteTrip(FakeApiClient.lvivId);

    final other = FakeApiClient(delay: Duration.zero);
    expect(await other.getMyTrips(), hasLength(3));
    expect(await other.getRoute(FakeApiClient.lvivId), isNotEmpty);
  });

  test('a trip that does not exist is reported like the server does', () async {
    final notFound = throwsA(isA<ApiException>().having((e) => e.code, 'code', 'trip.not.found'));

    await expectLater(api.updateTrip('missing', _draft), notFound);
    await expectLater(api.deleteTrip('missing'), notFound);
    await expectLater(api.changeTripAccess('missing', TripAccessLevel.public), notFound);
  });
}
