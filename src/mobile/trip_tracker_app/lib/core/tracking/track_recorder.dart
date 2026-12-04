import 'dart:async';

import 'package:flutter/foundation.dart';
import 'package:uuid/uuid.dart';

import '../api/api_client.dart';
import '../api/api_exception.dart';
import '../location/location_service.dart';
import 'track_point.dart';
import 'track_point_buffer.dart';
import 'track_point_filter.dart';

/// What the recorder is doing.
enum RecorderStatus {
  /// Not recording.
  idle,

  /// Positions are coming in and the buffer is synced every [TrackRecorder.syncInterval].
  recording,

  /// Stop was pressed: the last points are being sent and the recording finished on the server.
  stopping,
}

/// The result of one sync: every batch that went through, and the error that stopped it, if any.
class SyncReport {
  const SyncReport({
    this.stored = 0,
    this.duplicates = 0,
    this.rejected = 0,
    this.error,
    this.finished = false,
  });

  final int stored;
  final int duplicates;
  final int rejected;

  /// Why the sync stopped early; the points that were not sent stay in the buffer.
  final String? error;

  /// Whether the server was told that the recording ended.
  final bool finished;

  bool get ok => error == null;

  SyncReport _plus({int stored = 0, int duplicates = 0, int rejected = 0}) => SyncReport(
        stored: this.stored + stored,
        duplicates: this.duplicates + duplicates,
        rejected: this.rejected + rejected,
      );

  SyncReport _with({String? error, bool? finished}) => SyncReport(
        stored: stored,
        duplicates: duplicates,
        rejected: rejected,
        error: error ?? this.error,
        finished: finished ?? this.finished,
      );

  /// One line for a toast.
  String get message {
    final parts = ['Sent $stored points'];
    if (duplicates > 0) {
      parts.add('$duplicates were already on the server');
    }
    if (rejected > 0) {
      parts.add('$rejected rejected as invalid');
    }
    if (error != null) {
      parts.add(error!);
    }
    return parts.join(', ');
  }
}

/// Records the route of one trip in the background (FR-11).
///
/// [start] listens to the position stream (on Android this runs a foreground service), keeps the positions that
/// pass [TrackPointFilter] (one every 50 m, GPS error up to 150 m) in the offline buffer and sends the buffer to
/// the server every [syncInterval]. [stop] sends what is left and, once the buffer of the trip is empty, tells
/// the server that the recording ended, so it simplifies the route. Without network the points stay in the buffer
/// and go with the next sync.
class TrackRecorder extends ChangeNotifier {
  TrackRecorder({
    required this.api,
    required this.location,
    required this.buffer,
    this.syncInterval = const Duration(minutes: 5),
    this.batchSize = 500,
    String Function()? newPointId,
  }) : _newPointId = newPointId ?? const Uuid().v4;

  final ApiClient api;
  final LocationService location;
  final TrackPointBuffer buffer;

  /// How often the buffer is synced while recording.
  final Duration syncInterval;

  /// Points per upload; the server accepts at most 500.
  final int batchSize;

  final String Function() _newPointId;

  StreamSubscription<GeoPosition>? _positions;
  Timer? _timer;
  TrackPointFilter _filter = TrackPointFilter();

  /// The points are written one at a time, in arrival order, and [stop] waits for the last one.
  Future<void> _writing = Future.value();

  /// A sync already running; the timer and the Sync button share it instead of uploading the same points twice.
  Future<SyncReport>? _syncing;

  RecorderStatus _status = RecorderStatus.idle;
  RecorderStatus get status => _status;
  bool get isRecording => _status == RecorderStatus.recording;

  String? _tripId;

  /// The trip being recorded, or that was recorded last.
  String? get tripId => _tripId;

  /// Points of this recording, as accepted, for drawing the line before the server has them.
  final List<GeoPosition> _track = [];
  List<GeoPosition> get track => List.unmodifiable(_track);

  int _skipped = 0;

  /// Positions of this recording that the filter dropped (too close or too inaccurate).
  int get skipped => _skipped;

  DateTime? _lastSyncAt;

  /// When a sync of this recording last went through completely.
  DateTime? get lastSyncAt => _lastSyncAt;

  String? _error;

  /// The last problem with location or sync, to show to the user; cleared by [start].
  String? get error => _error;

  /// Starts recording [tripId]. Does nothing while already recording or stopping.
  void start(String tripId) {
    if (_status != RecorderStatus.idle) {
      return;
    }

    _tripId = tripId;
    _filter = TrackPointFilter();
    _track.clear();
    _skipped = 0;
    _lastSyncAt = null;
    _error = null;
    _status = RecorderStatus.recording;

    _positions = location
        .watchPosition(distanceFilterMeters: TrackPointFilter.minDistanceMeters)
        .listen(_onPosition, onError: _onLocationError);
    _timer = Timer.periodic(syncInterval, (_) => sync(tripId));
    notifyListeners();
  }

  /// Stops recording, sends the rest of the buffer and finishes the recording on the server.
  Future<SyncReport> stop() async {
    final tripId = _tripId;
    if (_status != RecorderStatus.recording || tripId == null) {
      return const SyncReport();
    }

    _status = RecorderStatus.stopping;
    notifyListeners();
    await _endRecording();

    final report = await sync(tripId, finish: true);
    _status = RecorderStatus.idle;
    notifyListeners();
    return report;
  }

  /// Sends every buffered point of [tripId], [batchSize] at a time, and removes those the server answered for.
  /// With [finish], also tells the server the recording ended, but only when nothing is left in the buffer.
  /// Safe to repeat: the server stores each point once (NFR-08).
  Future<SyncReport> sync(String tripId, {bool finish = false}) async {
    final running = _syncing;
    if (running != null) {
      await running;
    }

    final next = _sync(tripId, finish: finish);
    _syncing = next;
    try {
      return await next;
    } finally {
      if (identical(_syncing, next)) {
        _syncing = null;
      }
    }
  }

  Future<SyncReport> _sync(String tripId, {required bool finish}) async {
    var report = const SyncReport();
    try {
      while (true) {
        final batch = await buffer.peekBatch(tripId, limit: batchSize);
        if (batch.isEmpty) {
          break;
        }

        final result = await api.uploadTrackPoints(tripId, batch);
        // Rejected points would be rejected again on every retry, so the whole batch leaves the buffer.
        await buffer.remove(batch.map((p) => p.clientPointId));
        report = report._plus(stored: result.stored, duplicates: result.duplicates, rejected: result.rejected.length);
      }

      if (finish) {
        await api.finishRecording(tripId);
        report = report._with(finished: true);
      }

      if (tripId == _tripId) {
        _lastSyncAt = DateTime.now();
      }
    } on ApiException catch (e) {
      report = report._with(error: e.message);
      if (tripId == _tripId) {
        _error = e.message;
      }
    }

    notifyListeners();
    return report;
  }

  void _onPosition(GeoPosition position) {
    final tripId = _tripId;
    if (tripId == null) {
      return;
    }

    if (_filter.check(position) != PointDecision.accepted) {
      _skipped++;
      notifyListeners();
      return;
    }

    final point = TrackPoint(
      clientPointId: _newPointId(),
      tripId: tripId,
      latitude: position.latitude,
      longitude: position.longitude,
      altitude: position.altitude,
      accuracy: position.accuracy,
      recordedAt: position.timestamp,
    );
    _track.add(position);
    notifyListeners();
    // Tell the listeners again once the point is in the buffer: a buffer count read right away would miss it.
    _writing = _writing.then((_) => buffer.add(point)).then((_) => notifyListeners());
  }

  void _onLocationError(Object error) {
    _error = error is LocationUnavailableException ? error.message : 'Location stopped: $error';
    // Without positions there is nothing to record; what was buffered stays for the next sync.
    _endRecording();
    _status = RecorderStatus.idle;
    notifyListeners();
  }

  Future<void> _endRecording() async {
    _timer?.cancel();
    _timer = null;
    await _positions?.cancel();
    _positions = null;
    await _writing;
  }

  bool _disposed = false;

  /// A sync may still be running when the screen that owns the recorder goes away; it then has no one to tell.
  @override
  void notifyListeners() {
    if (!_disposed) {
      super.notifyListeners();
    }
  }

  @override
  void dispose() {
    _disposed = true;
    _timer?.cancel();
    _positions?.cancel();
    super.dispose();
  }
}
