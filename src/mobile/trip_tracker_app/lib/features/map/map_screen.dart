import 'package:flutter_map/flutter_map.dart';
import 'package:latlong2/latlong.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/api/api_client.dart';
import '../../core/api/api_exception.dart';
import '../../core/api/route_point.dart';
import '../../core/api/route_summary.dart';
import '../../core/api/trip.dart';
import '../../core/api/trip_marker.dart';
import '../../core/location/location_service.dart';
import '../../core/photos/photo_picker.dart';
import '../../core/photos/photo_selection.dart';
import '../../core/photos/picked_photo.dart';
import '../../core/tracking/track_point_buffer.dart';
import '../../core/tracking/track_recorder.dart';
import '../../theme/app_colors.dart';
import '../../theme/app_layout.dart';
import '../../theme/glass.dart';
import '../common/trip_map_layers.dart';
import '../photos/marker_photos_section.dart';
import 'marker_details_sheet.dart';
import 'marker_form_sheet.dart';

/// OpenStreetMap with the active trip's simplified route, its markers and the user's position.
///
/// "Start recording" records the route in the background through [recorder], which syncs every 5 minutes;
/// "Stop recording" sends the rest and finishes the route on the server. "Sync" sends the buffer by hand.
class MapScreen extends StatefulWidget {
  const MapScreen({
    super.key,
    required this.api,
    required this.location,
    required this.buffer,
    required this.recorder,
    required this.photoPicker,
    required this.activeTrip,
    required this.onChooseTrip,
  });

  /// Chooses photos for a marker from the gallery or the camera.
  final PhotoPicker photoPicker;

  final ApiClient api;
  final LocationService location;
  final TrackPointBuffer buffer;

  /// Records the route; outlives this screen's rebuilds, so recording goes on while the user looks elsewhere.
  final TrackRecorder recorder;

  /// The trip shown and recorded, or null until the user picks one.
  final Trip? activeTrip;

  /// Opens the Trips tab to pick a trip.
  final VoidCallback onChooseTrip;

  @override
  State<MapScreen> createState() => _MapScreenState();
}

class _MapScreenState extends State<MapScreen> {
  static const _kyiv = LatLng(50.4501, 30.5234);

  final _map = MapController();
  bool _mapReady = false;

  List<RoutePoint> _route = const [];
  List<TripMarker> _markers = const [];
  RouteSummary _summary = RouteSummary.empty;
  LatLng? _me;
  int _buffered = 0;
  bool _busy = false;
  String? _shownError;

  TrackRecorder get _recorder => widget.recorder;

  /// Whether the active trip is the one being recorded (or stopped right now).
  bool get _recordingThisTrip =>
      _recorder.status != RecorderStatus.idle && _recorder.tripId != null && _recorder.tripId == widget.activeTrip?.id;

  @override
  void initState() {
    super.initState();
    _recorder.addListener(_onRecorderChanged);
    _loadTrip();
  }

  @override
  void didUpdateWidget(MapScreen oldWidget) {
    super.didUpdateWidget(oldWidget);
    if (oldWidget.recorder != widget.recorder) {
      oldWidget.recorder.removeListener(_onRecorderChanged);
      widget.recorder.addListener(_onRecorderChanged);
    }
    if (oldWidget.activeTrip?.id != widget.activeTrip?.id) {
      _loadTrip();
    }
  }

  @override
  void dispose() {
    _recorder.removeListener(_onRecorderChanged);
    super.dispose();
  }

  /// New point, sync or error of the recorder: follow the position, update the counters, show the error once.
  void _onRecorderChanged() {
    if (!mounted) {
      return;
    }

    final track = _recorder.track;
    setState(() {
      if (_recordingThisTrip && track.isNotEmpty) {
        _me = LatLng(track.last.latitude, track.last.longitude);
      }
    });
    _refreshCount();

    final error = _recorder.error;
    if (error != null && error != _shownError) {
      _shownError = error;
      _toast(error);
    }
  }

  /// Loads the route, markers and buffer size of the active trip and frames them on the map.
  Future<void> _loadTrip() async {
    final trip = widget.activeTrip;
    if (trip == null) {
      // Called from initState and didUpdateWidget, which are always followed by build: no setState needed.
      _route = const [];
      _markers = const [];
      _buffered = 0;
      return;
    }

    try {
      final results = await Future.wait([
        widget.api.getRoute(trip.id, simplified: true),
        widget.api.getMarkers(trip.id),
        widget.api.getRouteSummary(trip.id),
      ]);
      final buffered = await widget.buffer.count(tripId: trip.id);
      if (!mounted || widget.activeTrip?.id != trip.id) {
        return;
      }

      setState(() {
        _route = results[0] as List<RoutePoint>;
        _markers = results[1] as List<TripMarker>;
        _summary = results[2] as RouteSummary;
        _buffered = buffered;
      });
      _frameTrip();
    } on ApiException catch (e) {
      _toast(e.message);
    }
  }

  void _frameTrip() {
    final fit = tripCameraFit(
      route: _route,
      markers: _markers,
      // Room for the panel at the top and the buttons at the bottom.
      padding: const EdgeInsets.fromLTRB(48, 140, 48, AppLayout.navBarSpace + 120),
    );
    if (fit != null && _mapReady) {
      _map.fitCamera(fit);
    }
  }

  Future<void> _refreshCount() async {
    final trip = widget.activeTrip;
    final count = trip == null ? 0 : await widget.buffer.count(tripId: trip.id);
    if (mounted) {
      setState(() => _buffered = count);
    }
  }

  /// Reads the position, shows it on the map and returns it; null if it could not be read.
  Future<GeoPosition?> _locate() async {
    setState(() => _busy = true);
    try {
      final position = await widget.location.getCurrentPosition();
      final point = LatLng(position.latitude, position.longitude);
      setState(() => _me = point);
      _map.move(point, 15);
      return position;
    } on LocationUnavailableException catch (e) {
      _toast(e.message);
      return null;
    } finally {
      if (mounted) {
        setState(() => _busy = false);
      }
    }
  }

  void _startRecording() {
    final trip = widget.activeTrip;
    if (trip == null) {
      return;
    }

    _shownError = null;
    _recorder.start(trip.id);
    _toast('Recording started. You can lock the phone; press Stop to finish.');
  }

  /// Sends the rest of the buffer, finishes the route on the server and shows the simplified result.
  Future<void> _stopRecording() async {
    final report = await _recorder.stop();
    await _loadTrip();
    if (!report.ok) {
      _toast('${report.error} The points stay on the phone: press Sync later.');
    } else if (report.finished) {
      _toast('Route saved · ${_summary.distanceLabel} · ${_summary.durationLabel}');
    }
  }

  /// Sends the buffered points of the active trip by hand. When the trip is not being recorded, also finishes
  /// the route, so points that waited for the network end up in the simplified route.
  Future<void> _sync() async {
    final trip = widget.activeTrip;
    if (trip == null) {
      return;
    }

    setState(() => _busy = true);
    try {
      final report = await _recorder.sync(trip.id, finish: !_recordingThisTrip);
      if (report.finished) {
        await _loadTrip();
      }
      _toast(report.message);
    } finally {
      if (mounted) {
        setState(() => _busy = false);
      }
    }
  }

  /// A tap on the map puts a new marker there: the form asks for the details.
  Future<void> _addMarkerAt(LatLng point) async {
    final trip = widget.activeTrip;
    if (trip == null) {
      _toast('Choose a trip to add markers');
      return;
    }

    TripMarker? created;
    final photos = await showMarkerForm(
      context,
      latitude: point.latitude,
      longitude: point.longitude,
      photoPicker: widget.photoPicker,
      onSave: (draft) async {
        created = await widget.api.createMarker(trip.id, draft);
        _changeMarkers(trip.id, (markers) => [...markers, created!]);
      },
    );

    final marker = created;
    if (marker != null && photos.isNotEmpty) {
      await _uploadNewMarkerPhotos(trip.id, marker, photos);
    }
  }

  /// Uploads the photos chosen in the form of a new marker. Those that fail can be added again in its details.
  Future<void> _uploadNewMarkerPhotos(String tripId, TripMarker marker, List<PickedPhoto> photos) async {
    _toast('Uploading ${photos.length} ${photos.length == 1 ? 'photo' : 'photos'}…');
    final selection = PhotoSelection(api: widget.api, tripId: tripId, markerId: marker.id)
      ..add(photos, attached: 0);
    final stored = await selection.upload();
    final failed = selection.pending.length;
    selection.dispose();
    _toast(failed == 0
        ? 'Marker saved with ${stored.length} ${stored.length == 1 ? 'photo' : 'photos'}'
        : '$failed of ${photos.length} photos were not uploaded. Open the marker to add them again.');
  }

  /// A tap on a marker shows it; from there it can be changed or deleted.
  Future<void> _openMarker(TripMarker marker) async {
    final trip = widget.activeTrip;
    if (trip == null) {
      return;
    }

    final action = await showMarkerDetails(
      context,
      marker,
      photos: MarkerPhotosSection(
        api: widget.api,
        picker: widget.photoPicker,
        tripId: trip.id,
        markerId: marker.id,
      ),
    );
    if (!mounted || action == null) {
      return;
    }

    switch (action) {
      case MarkerAction.edit:
        await showMarkerForm(
          context,
          marker: marker,
          latitude: marker.latitude,
          longitude: marker.longitude,
          onSave: (draft) async {
            final updated = await widget.api.updateMarker(trip.id, marker.id, draft);
            _changeMarkers(trip.id, (markers) => [for (final m in markers) m.id == marker.id ? updated : m]);
          },
        );
      case MarkerAction.delete:
        await _deleteMarker(trip, marker);
    }
  }

  Future<void> _deleteMarker(Trip trip, TripMarker marker) async {
    if (!await confirmMarkerDeletion(context, marker)) {
      return;
    }

    try {
      await widget.api.deleteMarker(trip.id, marker.id);
      _changeMarkers(trip.id, (markers) => [for (final m in markers) if (m.id != marker.id) m]);
      _toast('Marker deleted');
    } on ApiException catch (e) {
      _toast(e.message);
    }
  }

  /// Applies [change] to the shown markers, unless the user has switched to another trip meanwhile.
  void _changeMarkers(String tripId, List<TripMarker> Function(List<TripMarker> markers) change) {
    if (mounted && widget.activeTrip?.id == tripId) {
      setState(() => _markers = change(_markers));
    }
  }

  void _toast(String message) {
    if (mounted) {
      ScaffoldMessenger.of(context)
        ..hideCurrentSnackBar()
        ..showSnackBar(SnackBar(content: Text(message)));
    }
  }

  /// The second line of the top panel.
  String _statusLine(Trip? trip) {
    if (trip == null) {
      return 'Choose a trip to see and record its route';
    }

    if (_recordingThisTrip) {
      final synced = _recorder.lastSyncAt;
      final syncPart = synced == null
          ? '$_buffered to sync'
          : 'synced ${synced.hour.toString().padLeft(2, '0')}:${synced.minute.toString().padLeft(2, '0')}';
      return 'Recording · ${_recorder.track.length} points · $syncPart';
    }

    final route = _summary.pointCount == 0
        ? 'No route yet'
        : '${_summary.distanceLabel} · ${_summary.durationLabel}';
    return '$route · ${_markers.length} markers · $_buffered to sync';
  }

  /// Start for the active trip, Stop for the recording in progress (whichever trip it is), nothing while busy.
  VoidCallback? _recordButtonAction(Trip? trip) => switch (_recorder.status) {
        RecorderStatus.recording => _stopRecording,
        RecorderStatus.stopping => null,
        RecorderStatus.idle => trip == null || _busy ? null : _startRecording,
      };

  @override
  Widget build(BuildContext context) {
    final trip = widget.activeTrip;
    final text = Theme.of(context).textTheme;

    return Stack(
      children: [
        FlutterMap(
          mapController: _map,
          options: MapOptions(
            initialCenter: _kyiv,
            initialZoom: 12,
            onTap: (_, point) => _addMarkerAt(point),
            onMapReady: () {
              _mapReady = true;
              _frameTrip();
            },
          ),
          children: [
            TileLayer(
              urlTemplate: 'https://tile.openstreetmap.org/{z}/{x}/{y}.png',
              userAgentPackageName: 'com.triptracker.trip_tracker_app',
            ),
            ...tripMapLayers(route: _route, markers: _markers, onMarkerTap: _openMarker),
            // The line of the recording in progress, before the server has its points.
            if (_recordingThisTrip && _recorder.track.length > 1)
              PolylineLayer(
                polylines: [
                  Polyline(
                    points: [for (final p in _recorder.track) LatLng(p.latitude, p.longitude)],
                    strokeWidth: 5,
                    color: AppColors.periwinkle,
                    borderStrokeWidth: 2,
                    borderColor: Colors.white,
                  ),
                ],
              ),
            if (_me != null)
              MarkerLayer(
                markers: [Marker(point: _me!, width: 28, height: 28, child: const _MeDot())],
              ),
          ],
        ),
        SafeArea(
          child: Padding(
            padding: const EdgeInsets.fromLTRB(16, 12, 16, 0),
            child: GlassPanel(
              color: AppColors.glassDark,
              child: Row(
                children: [
                  const CircleAvatar(
                    backgroundColor: AppColors.pink,
                    child: Icon(Icons.route, color: AppColors.background),
                  ),
                  const SizedBox(width: 12),
                  Expanded(
                    child: Column(
                      // Only as tall as the two lines of text; the default would fill the whole screen.
                      mainAxisSize: MainAxisSize.min,
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(
                          trip?.title ?? 'No trip selected',
                          style: text.titleMedium,
                          maxLines: 1,
                          overflow: TextOverflow.ellipsis,
                        ),
                        Text(
                          _statusLine(trip),
                          style: text.bodySmall?.copyWith(color: AppColors.textSecondary),
                        ),
                      ],
                    ),
                  ),
                  if (trip == null)
                    TextButton(onPressed: widget.onChooseTrip, child: const Text('Choose')),
                ],
              ),
            ),
          ),
        ),
        Positioned(
          right: 16,
          // Above the Record point button and the attribution line under it.
          bottom: AppLayout.navBarSpace + 120,
          child: Column(
            children: [
              GlassIconButton(
                icon: Icons.cloud_upload_outlined,
                tooltip: 'Sync buffered points',
                color: AppColors.glassDark,
                onPressed: trip == null || _busy || _buffered == 0 ? null : _sync,
              ),
              const SizedBox(height: 12),
              GlassIconButton(
                icon: Icons.my_location,
                tooltip: 'My location',
                color: AppColors.glassDark,
                onPressed: _busy ? null : _locate,
              ),
            ],
          ),
        ),
        Positioned(
          left: 16,
          right: 16,
          bottom: AppLayout.navBarSpace + 16,
          child: Column(
            children: [
              SizedBox(
                width: double.infinity,
                height: 56,
                child: FilledButton.icon(
                  style: FilledButton.styleFrom(
                    backgroundColor: AppColors.textPrimary,
                    foregroundColor: AppColors.background,
                    disabledBackgroundColor: AppColors.glassDark,
                    shape: const StadiumBorder(),
                    textStyle: const TextStyle(fontWeight: FontWeight.w600),
                  ),
                  onPressed: _recordButtonAction(trip),
                  icon: Icon(
                    _recorder.isRecording ? Icons.stop_rounded : Icons.fiber_manual_record,
                    color: AppColors.pinkDeep,
                  ),
                  label: Text(switch (_recorder.status) {
                    RecorderStatus.idle => 'Start recording',
                    RecorderStatus.recording => 'Stop recording',
                    RecorderStatus.stopping => 'Saving the route…',
                  }),
                ),
              ),
              const SizedBox(height: 6),
              GlassPanel(
                color: AppColors.glassDark,
                radius: 12,
                padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 3),
                child: Text(
                  '© OpenStreetMap contributors',
                  style: text.labelSmall?.copyWith(color: AppColors.textSecondary),
                ),
              ),
            ],
          ),
        ),
      ],
    );
  }
}

class _MeDot extends StatelessWidget {
  const _MeDot();

  @override
  Widget build(BuildContext context) {
    return DecoratedBox(
      decoration: BoxDecoration(
        shape: BoxShape.circle,
        color: AppColors.periwinkle,
        border: Border.all(color: Colors.white, width: 3),
        boxShadow: [BoxShadow(color: AppColors.periwinkle.withValues(alpha: 0.6), blurRadius: 16)],
      ),
    );
  }
}
