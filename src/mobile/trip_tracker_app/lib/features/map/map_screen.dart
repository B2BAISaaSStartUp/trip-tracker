import 'package:flutter_map/flutter_map.dart';
import 'package:latlong2/latlong.dart';
import 'package:material_ui/material_ui.dart';
import 'package:uuid/uuid.dart';

import '../../core/api/api_client.dart';
import '../../core/api/api_exception.dart';
import '../../core/api/route_point.dart';
import '../../core/api/trip.dart';
import '../../core/api/trip_marker.dart';
import '../../core/api/upload_result.dart';
import '../../core/location/location_service.dart';
import '../../core/tracking/track_point.dart';
import '../../core/tracking/track_point_buffer.dart';
import '../../theme/app_colors.dart';
import '../../theme/app_layout.dart';
import '../../theme/glass.dart';
import '../common/trip_map_layers.dart';
import 'marker_details_sheet.dart';
import 'marker_form_sheet.dart';

/// OpenStreetMap with the active trip's route and markers and the user's position.
///
/// "Record point" saves the current position to the offline buffer; "Sync" sends the buffer to the
/// server and removes the points it confirmed. Continuous recording comes in a later sprint.
class MapScreen extends StatefulWidget {
  const MapScreen({
    super.key,
    required this.api,
    required this.location,
    required this.buffer,
    required this.activeTrip,
    required this.onChooseTrip,
  });

  final ApiClient api;
  final LocationService location;
  final TrackPointBuffer buffer;

  /// The trip shown and recorded, or null until the user picks one.
  final Trip? activeTrip;

  /// Opens the Trips tab to pick a trip.
  final VoidCallback onChooseTrip;

  @override
  State<MapScreen> createState() => _MapScreenState();
}

class _MapScreenState extends State<MapScreen> {
  static const _kyiv = LatLng(50.4501, 30.5234);
  static const _uuid = Uuid();

  final _map = MapController();
  bool _mapReady = false;

  List<RoutePoint> _route = const [];
  List<TripMarker> _markers = const [];
  LatLng? _me;
  int _buffered = 0;
  bool _busy = false;

  @override
  void initState() {
    super.initState();
    _loadTrip();
  }

  @override
  void didUpdateWidget(MapScreen oldWidget) {
    super.didUpdateWidget(oldWidget);
    if (oldWidget.activeTrip?.id != widget.activeTrip?.id) {
      _loadTrip();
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
        widget.api.getRoute(trip.id),
        widget.api.getMarkers(trip.id),
      ]);
      final buffered = await widget.buffer.count(tripId: trip.id);
      if (!mounted || widget.activeTrip?.id != trip.id) {
        return;
      }

      setState(() {
        _route = results[0] as List<RoutePoint>;
        _markers = results[1] as List<TripMarker>;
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

  Future<void> _recordPoint() async {
    final trip = widget.activeTrip;
    if (trip == null) {
      return;
    }

    final position = await _locate();
    if (position == null) {
      return;
    }

    await widget.buffer.add(TrackPoint(
      clientPointId: _uuid.v4(),
      tripId: trip.id,
      latitude: position.latitude,
      longitude: position.longitude,
      altitude: position.altitude,
      accuracy: position.accuracy,
      recordedAt: position.timestamp,
    ));
    await _refreshCount();
    _toast('Point saved to the offline buffer');
  }

  /// Sends the buffered points of the active trip and removes those the server confirmed.
  /// Safe to repeat after a lost response: the server stores each point once (NFR-08).
  Future<void> _sync() async {
    final trip = widget.activeTrip;
    if (trip == null) {
      return;
    }

    setState(() => _busy = true);
    try {
      final batch = await widget.buffer.peekBatch(trip.id);
      if (batch.isEmpty) {
        _toast('Nothing to sync');
        return;
      }

      final result = await widget.api.uploadTrackPoints(trip.id, batch);
      await widget.buffer.remove(batch.map((p) => p.clientPointId));
      await _refreshCount();
      _toast(_syncMessage(result));
    } on ApiException catch (e) {
      // The points stay in the buffer and go with the next sync.
      _toast(e.message);
    } finally {
      if (mounted) {
        setState(() => _busy = false);
      }
    }
  }

  static String _syncMessage(UploadResult result) {
    final parts = ['Sent ${result.stored} points'];
    if (result.duplicates > 0) {
      parts.add('${result.duplicates} were already on the server');
    }
    if (result.rejected.isNotEmpty) {
      parts.add('${result.rejected.length} rejected as invalid');
    }
    return parts.join(', ');
  }

  /// A tap on the map puts a new marker there: the form asks for the details.
  Future<void> _addMarkerAt(LatLng point) async {
    final trip = widget.activeTrip;
    if (trip == null) {
      _toast('Choose a trip to add markers');
      return;
    }

    await showMarkerForm(
      context,
      latitude: point.latitude,
      longitude: point.longitude,
      onSave: (draft) async {
        final created = await widget.api.createMarker(trip.id, draft);
        _changeMarkers(trip.id, (markers) => [...markers, created]);
      },
    );
  }

  /// A tap on a marker shows it; from there it can be changed or deleted.
  Future<void> _openMarker(TripMarker marker) async {
    final trip = widget.activeTrip;
    if (trip == null) {
      return;
    }

    final action = await showMarkerDetails(context, marker);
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
                          trip == null
                              ? 'Choose a trip to see and record its route'
                              : '${_route.length} route points · ${_markers.length} markers · $_buffered to sync',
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
                  onPressed: trip == null || _busy ? null : _recordPoint,
                  icon: const Icon(Icons.fiber_manual_record, color: AppColors.pinkDeep),
                  label: const Text('Record point'),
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
