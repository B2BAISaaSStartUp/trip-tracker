import 'package:flutter_test/flutter_test.dart';
import 'package:sqflite_common_ffi/sqflite_ffi.dart';
import 'package:trip_tracker_app/core/tracking/sqlite_track_point_buffer.dart';
import 'package:trip_tracker_app/core/tracking/track_point.dart';

TrackPoint _point(String id, {String trip = 'trip-1', int minute = 0}) => TrackPoint(
      clientPointId: id,
      tripId: trip,
      latitude: 50.45,
      longitude: 30.52,
      altitude: 180,
      recordedAt: DateTime.utc(2026, 7, 12, 9, minute),
    );

void main() {
  late SqliteTrackPointBuffer buffer;

  setUpAll(sqfliteFfiInit);

  setUp(() async {
    // A fresh in-memory database for every test: runs on any computer, no emulator needed.
    buffer = await SqliteTrackPointBuffer.open(factory: databaseFactoryFfiNoIsolate, path: inMemoryDatabasePath);
  });

  tearDown(() => buffer.close());

  test('keeps added points and returns the oldest first', () async {
    await buffer.add(_point('b', minute: 5));
    await buffer.add(_point('a', minute: 1));

    final batch = await buffer.peekBatch('trip-1');

    expect(batch.map((p) => p.clientPointId), ['a', 'b']);
    expect(batch.first.altitude, 180);
    expect(batch.first.recordedAt, DateTime.utc(2026, 7, 12, 9, 1));
  });

  test('adding the same point twice keeps one copy', () async {
    await buffer.add(_point('a'));
    await buffer.add(_point('a'));

    expect(await buffer.count(), 1);
  });

  test('peekBatch does not remove points; remove does', () async {
    await buffer.add(_point('a', minute: 1));
    await buffer.add(_point('b', minute: 2));
    await buffer.add(_point('c', minute: 3));

    final batch = await buffer.peekBatch('trip-1', limit: 2);
    expect(await buffer.count(), 3);

    await buffer.remove(batch.map((p) => p.clientPointId));

    expect(await buffer.count(), 1);
    expect((await buffer.peekBatch('trip-1')).single.clientPointId, 'c');
  });

  test('counts and batches are per trip', () async {
    await buffer.add(_point('a', trip: 'trip-1'));
    await buffer.add(_point('b', trip: 'trip-2'));

    expect(await buffer.count(tripId: 'trip-1'), 1);
    expect(await buffer.count(), 2);
    expect((await buffer.peekBatch('trip-2')).single.clientPointId, 'b');
  });
}
