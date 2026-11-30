import 'package:path/path.dart' as p;
import 'package:sqflite/sqflite.dart';

import 'track_point.dart';
import 'track_point_buffer.dart';

/// [TrackPointBuffer] in a local SQLite database.
class SqliteTrackPointBuffer implements TrackPointBuffer {
  SqliteTrackPointBuffer._(this._db);

  static const _table = 'track_points';

  final Database _db;

  /// Opens (and on first use creates) the buffer. Tests pass an FFI [factory] and an in-memory [path].
  static Future<SqliteTrackPointBuffer> open({DatabaseFactory? factory, String? path}) async {
    final dbFactory = factory ?? databaseFactory;
    final dbPath = path ?? p.join(await dbFactory.getDatabasesPath(), 'track_buffer.db');

    final db = await dbFactory.openDatabase(
      dbPath,
      options: OpenDatabaseOptions(
        version: 1,
        onCreate: (db, version) async {
          await db.execute('''
            CREATE TABLE $_table (
              client_point_id TEXT PRIMARY KEY,
              trip_id TEXT NOT NULL,
              latitude REAL NOT NULL,
              longitude REAL NOT NULL,
              altitude REAL,
              accuracy REAL,
              recorded_at TEXT NOT NULL
            )''');
          await db.execute('CREATE INDEX ix_${_table}_trip ON $_table (trip_id, recorded_at)');
        },
      ),
    );

    return SqliteTrackPointBuffer._(db);
  }

  @override
  Future<void> add(TrackPoint point) => _db.insert(
        _table,
        {
          'client_point_id': point.clientPointId,
          'trip_id': point.tripId,
          'latitude': point.latitude,
          'longitude': point.longitude,
          'altitude': point.altitude,
          'accuracy': point.accuracy,
          'recorded_at': point.recordedAt.toUtc().toIso8601String(),
        },
        conflictAlgorithm: ConflictAlgorithm.ignore,
      );

  @override
  Future<List<TrackPoint>> peekBatch(String tripId, {int limit = 500}) async {
    final rows = await _db.query(
      _table,
      where: 'trip_id = ?',
      whereArgs: [tripId],
      orderBy: 'recorded_at, client_point_id',
      limit: limit,
    );

    return rows
        .map((row) => TrackPoint(
              clientPointId: row['client_point_id']! as String,
              tripId: row['trip_id']! as String,
              latitude: (row['latitude']! as num).toDouble(),
              longitude: (row['longitude']! as num).toDouble(),
              altitude: (row['altitude'] as num?)?.toDouble(),
              accuracy: (row['accuracy'] as num?)?.toDouble(),
              recordedAt: DateTime.parse(row['recorded_at']! as String),
            ))
        .toList();
  }

  @override
  Future<void> remove(Iterable<String> clientPointIds) async {
    final ids = clientPointIds.toList();
    if (ids.isEmpty) {
      return;
    }

    final placeholders = List.filled(ids.length, '?').join(', ');
    await _db.delete(_table, where: 'client_point_id IN ($placeholders)', whereArgs: ids);
  }

  @override
  Future<int> count({String? tripId}) async {
    final rows = tripId == null
        ? await _db.rawQuery('SELECT COUNT(*) AS n FROM $_table')
        : await _db.rawQuery('SELECT COUNT(*) AS n FROM $_table WHERE trip_id = ?', [tripId]);

    return rows.first['n']! as int;
  }

  Future<void> close() => _db.close();
}
