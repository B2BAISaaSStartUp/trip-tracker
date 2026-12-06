import 'package:flutter/services.dart';
import 'package:flutter_map/flutter_map.dart';
import 'package:intl/intl.dart';
import 'package:latlong2/latlong.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/api/api_client.dart';
import '../../core/api/api_exception.dart';
import '../../core/api/route_point.dart';
import '../../core/api/route_summary.dart';
import '../../core/api/trip.dart';
import '../../core/api/trip_marker.dart';
import '../../core/config/app_config.dart';
import '../../core/photos/photo_picker.dart';
import '../../core/tracking/track_point_buffer.dart';
import '../../theme/app_colors.dart';
import '../../theme/glass.dart';
import '../../theme/night_backdrop.dart';
import '../common/marker_style.dart';
import '../common/trip_map_layers.dart';
import '../photos/trip_gallery.dart';
import 'trip_form_sheet.dart';

/// Asks "Delete this trip?" and returns true only when the user confirms.
Future<bool> confirmTripDeletion(BuildContext context, Trip trip) async {
  final confirmed = await showDialog<bool>(
    context: context,
    builder: (dialogContext) => AlertDialog(
      title: const Text('Delete trip?'),
      content: Text('"${trip.title}" will be deleted with its route, markers and photos. This cannot be undone.'),
      actions: [
        TextButton(
          onPressed: () => Navigator.of(dialogContext).pop(false),
          child: const Text('Cancel'),
        ),
        FilledButton(
          onPressed: () => Navigator.of(dialogContext).pop(true),
          child: const Text('Delete'),
        ),
      ],
    ),
  );

  return confirmed ?? false;
}

/// One trip: dates, who can see it (and the link for guests), a preview of the route, its markers, and what is
/// planned next. The trip can be changed and deleted from here.
class TripDetailsScreen extends StatefulWidget {
  const TripDetailsScreen({
    super.key,
    required this.trip,
    required this.api,
    required this.buffer,
    required this.onRecordOnMap,
    this.index = 0,
    this.showMapPreview = true,
    this.webBaseUrl = AppConfig.defaultWebBaseUrl,
    this.onTripChanged,
    this.onTripDeleted,
    this.isRecording,
    this.photoPicker,
  });

  /// Adds photos to the trip itself, without a marker. The gallery is only shown without it.
  final PhotoPicker? photoPicker;

  final Trip trip;
  final ApiClient api;
  final TrackPointBuffer buffer;

  /// Makes this the active trip and opens the map.
  final VoidCallback onRecordOnMap;

  /// Position of the trip's card in the list; keeps the same pink or periwinkle color.
  final int index;

  /// Tests turn the preview off: it loads map tiles from the internet.
  final bool showMapPreview;

  /// Address of the web client, for the link that "Copy link" puts on the clipboard.
  final String webBaseUrl;

  /// Called with the trip as the API stored it, after it was changed here.
  final ValueChanged<Trip>? onTripChanged;

  /// Called with the trip's id after it was deleted here; the screen then closes itself.
  final ValueChanged<String>? onTripDeleted;

  /// Whether this trip's route is being recorded right now; such a trip cannot be deleted. No when null.
  final bool Function()? isRecording;

  @override
  State<TripDetailsScreen> createState() => _TripDetailsScreenState();
}

class _TripDetailsScreenState extends State<TripDetailsScreen> {
  static const _ink = Color(0xFF1B1222);
  static final _date = DateFormat('d MMMM yyyy');

  late final Future<int> _buffered = widget.buffer.count(tripId: widget.trip.id);
  late final Future<(List<RoutePoint>, List<TripMarker>)> _content = _load();

  /// Null when the summary could not be loaded: the pill is then left out, the rest of the screen still works.
  late final Future<RouteSummary?> _summary =
      widget.api.getRouteSummary(widget.trip.id).then<RouteSummary?>((s) => s, onError: (_) => null);

  Future<(List<RoutePoint>, List<TripMarker>)> _load() async {
    final route = await widget.api.getRoute(widget.trip.id, simplified: true);
    final markers = await widget.api.getMarkers(widget.trip.id);
    return (route, markers);
  }

  /// The trip as shown: replaced by the API's answer after every change.
  late Trip _trip = widget.trip;

  /// While a change or the deletion is on its way, nothing that would start another one can be pressed.
  bool _busy = false;

  // Counted in UTC: a local day is 23 or 25 hours long when the clocks change.
  int get _days =>
      DateTime.utc(_trip.endDate.year, _trip.endDate.month, _trip.endDate.day)
          .difference(DateTime.utc(_trip.startDate.year, _trip.startDate.month, _trip.startDate.day))
          .inDays +
      1;

  /// Shows the trip as the API stored it and tells the owner of the screen.
  void _apply(Trip changed) {
    widget.onTripChanged?.call(changed);
    if (mounted) {
      setState(() => _trip = changed);
    }
  }

  Future<void> _edit() => showTripForm(
        context,
        trip: _trip,
        onSave: (draft) async => _apply(await widget.api.updateTrip(_trip.id, draft)),
      );

  Future<void> _changeAccess(TripAccessLevel level) async {
    if (_busy || level == _trip.accessLevel) {
      return;
    }

    await _run(() async => _apply(await widget.api.changeTripAccess(_trip.id, level)));
  }

  Future<void> _delete() async {
    if (_busy) {
      return;
    }

    if (widget.isRecording?.call() ?? false) {
      _toast('Stop the recording of this trip before deleting it.');
      return;
    }

    if (!await confirmTripDeletion(context, _trip) || !mounted) {
      return;
    }

    // Taken now: once the screen is closed its context cannot be used.
    final navigator = Navigator.of(context);
    final messenger = ScaffoldMessenger.of(context);
    final route = ModalRoute.of(context);
    final tripId = _trip.id;

    await _run(() async {
      await widget.api.deleteTrip(tripId);
      widget.onTripDeleted?.call(tripId);
      await _discardBuffered(tripId);
      // The user may have left the screen meanwhile: then there is nothing to close.
      if (mounted && (route?.isCurrent ?? false)) {
        navigator.pop();
        messenger.showSnackBar(const SnackBar(content: Text('Trip deleted')));
      }
    });
  }

  /// Points of a deleted trip that were never sent have nowhere to go.
  Future<void> _discardBuffered(String tripId) async {
    try {
      var batch = await widget.buffer.peekBatch(tripId);
      while (batch.isNotEmpty) {
        await widget.buffer.remove(batch.map((p) => p.clientPointId));
        batch = await widget.buffer.peekBatch(tripId);
      }
    } on Exception {
      // The trip is deleted all the same; points left on the phone are never shown or sent.
    }
  }

  /// Runs one change at a time and shows what the API answered when it fails.
  Future<void> _run(Future<void> Function() change) async {
    setState(() => _busy = true);
    try {
      await change();
    } on ApiException catch (e) {
      _toast(e.message);
    } on Exception {
      _toast('Something went wrong. Try again.');
    } finally {
      if (mounted) {
        setState(() => _busy = false);
      }
    }
  }

  Future<void> _copyLink(String shareToken) async {
    await Clipboard.setData(ClipboardData(text: AppConfig.sharedTripLink(widget.webBaseUrl, shareToken)));
    _toast('Link copied');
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
    final trip = _trip;
    final shareToken = trip.shareToken;
    final text = Theme.of(context).textTheme;
    final gradient = widget.index.isEven ? AppColors.pinkGradient : AppColors.periwinkleGradient;

    return Scaffold(
      body: NightBackdrop(
        child: ListView(
          padding: EdgeInsets.zero,
          children: [
            // Colored header, like the course card of the style reference.
            Container(
              decoration: BoxDecoration(
                gradient: gradient,
                borderRadius: const BorderRadius.vertical(bottom: Radius.circular(36)),
              ),
              child: SafeArea(
                bottom: false,
                child: Padding(
                  padding: const EdgeInsets.fromLTRB(20, 12, 20, 28),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Row(
                        children: [
                          GlassIconButton(
                            icon: Icons.arrow_back,
                            tooltip: 'Back',
                            color: AppColors.glassDark,
                            onPressed: () => Navigator.of(context).pop(),
                          ),
                          const Spacer(),
                          GlassIconButton(
                            icon: Icons.edit_outlined,
                            tooltip: 'Edit trip',
                            color: AppColors.glassDark,
                            onPressed: _busy ? null : _edit,
                          ),
                          const SizedBox(width: 8),
                          GlassIconButton(
                            icon: Icons.delete_outline,
                            tooltip: 'Delete trip',
                            color: AppColors.glassDark,
                            onPressed: _busy ? null : _delete,
                          ),
                        ],
                      ),
                      const SizedBox(height: 48),
                      Text(trip.title, style: text.displaySmall?.copyWith(color: _ink)),
                      const SizedBox(height: 8),
                      Text(
                        '${_date.format(trip.startDate)} – ${_date.format(trip.endDate)}',
                        style: text.bodyLarge?.copyWith(color: _ink.withValues(alpha: 0.7)),
                      ),
                    ],
                  ),
                ),
              ),
            ),
            Padding(
              padding: const EdgeInsets.fromLTRB(20, 20, 20, 32),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  Wrap(
                    spacing: 8,
                    runSpacing: 8,
                    children: [
                      _Pill(
                        icon: Icons.calendar_month_outlined,
                        label: _days == 1 ? '1 day' : '$_days days',
                        color: AppColors.butter,
                      ),
                      FutureBuilder<RouteSummary?>(
                        future: _summary,
                        builder: (context, snapshot) {
                          final summary = snapshot.data;
                          if (summary == null || summary.pointCount == 0) {
                            return const SizedBox.shrink();
                          }

                          return _Pill(icon: Icons.straighten, label: summary.distanceLabel, color: AppColors.mint);
                        },
                      ),
                      FutureBuilder<RouteSummary?>(
                        future: _summary,
                        builder: (context, snapshot) {
                          final summary = snapshot.data;
                          if (summary == null || summary.movingSeconds == 0) {
                            return const SizedBox.shrink();
                          }

                          return _Pill(icon: Icons.timer_outlined, label: summary.durationLabel, color: AppColors.lilac);
                        },
                      ),
                      FutureBuilder<int>(
                        future: _buffered,
                        builder: (context, snapshot) => _Pill(
                          icon: Icons.cloud_upload_outlined,
                          label: '${snapshot.data ?? 0} to sync',
                          color: AppColors.periwinkle,
                        ),
                      ),
                    ],
                  ),
                  const SizedBox(height: 24),
                  Text('Who can see it', style: text.titleLarge),
                  const SizedBox(height: 8),
                  GlassPanel(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        // Wraps onto a second line on a narrow phone.
                        Wrap(
                          spacing: 8,
                          runSpacing: 8,
                          children: [
                            for (final level in TripAccessLevel.values)
                              ChoiceChip(
                                key: ValueKey('access-${level.name}'),
                                avatar: Icon(_accessIcon(level), size: 18),
                                label: Text(level.label),
                                selected: trip.accessLevel == level,
                                onSelected: _busy ? null : (_) => _changeAccess(level),
                              ),
                          ],
                        ),
                        const SizedBox(height: 8),
                        Text(
                          _accessHint(trip.accessLevel),
                          style: text.bodySmall?.copyWith(color: AppColors.textSecondary),
                        ),
                        if (trip.accessLevel == TripAccessLevel.byLink && shareToken != null) ...[
                          const SizedBox(height: 8),
                          OutlinedButton.icon(
                            onPressed: () => _copyLink(shareToken),
                            icon: const Icon(Icons.copy),
                            label: const Text('Copy link'),
                          ),
                        ],
                      ],
                    ),
                  ),
                  const SizedBox(height: 24),
                  Text('About', style: text.titleLarge),
                  const SizedBox(height: 8),
                  GlassPanel(
                    child: Text(
                      trip.description ?? 'No description yet.',
                      style: text.bodyLarge?.copyWith(
                        color: trip.description == null ? AppColors.textMuted : AppColors.textSecondary,
                      ),
                    ),
                  ),
                  const SizedBox(height: 24),
                  FutureBuilder<(List<RoutePoint>, List<TripMarker>)>(
                    future: _content,
                    builder: (context, snapshot) {
                      if (snapshot.connectionState != ConnectionState.done) {
                        return const Padding(
                          padding: EdgeInsets.all(24),
                          child: Center(child: CircularProgressIndicator()),
                        );
                      }

                      if (snapshot.hasError) {
                        return GlassPanel(
                          child: Text(
                            'Could not load the route and markers.',
                            style: text.bodyMedium?.copyWith(color: AppColors.textSecondary),
                          ),
                        );
                      }

                      final (route, markers) = snapshot.requireData;
                      return _RouteAndMarkers(route: route, markers: markers, showMap: widget.showMapPreview);
                    },
                  ),
                  const SizedBox(height: 24),
                  Text('Photos', style: text.titleLarge),
                  const SizedBox(height: 8),
                  TripGallery(api: widget.api, tripId: widget.trip.id, picker: widget.photoPicker),
                  const SizedBox(height: 32),
                  SizedBox(
                    height: 56,
                    child: FilledButton.icon(
                      style: FilledButton.styleFrom(
                        backgroundColor: AppColors.textPrimary,
                        foregroundColor: AppColors.background,
                        shape: const StadiumBorder(),
                        textStyle: const TextStyle(fontWeight: FontWeight.w600),
                      ),
                      onPressed: _busy ? null : widget.onRecordOnMap,
                      icon: const Icon(Icons.map_outlined),
                      label: const Text('Record on map'),
                    ),
                  ),
                ],
              ),
            ),
          ],
        ),
      ),
    );
  }

  static IconData _accessIcon(TripAccessLevel level) => switch (level) {
        TripAccessLevel.private => Icons.lock_outline,
        TripAccessLevel.byLink => Icons.link,
        TripAccessLevel.public => Icons.public,
      };

  static String _accessHint(TripAccessLevel level) => switch (level) {
        TripAccessLevel.private => 'Only you can see this trip.',
        TripAccessLevel.byLink => 'Anyone with the link can view it, without an account.',
        TripAccessLevel.public => 'Anyone can view this trip.',
      };
}

/// The route preview and the list of markers, or a note that nothing is recorded yet.
class _RouteAndMarkers extends StatelessWidget {
  const _RouteAndMarkers({required this.route, required this.markers, required this.showMap});

  final List<RoutePoint> route;
  final List<TripMarker> markers;
  final bool showMap;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final fit = tripCameraFit(route: route, markers: markers, padding: const EdgeInsets.all(28));

    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Text('Route', style: text.titleLarge),
        const SizedBox(height: 8),
        if (route.isEmpty && markers.isEmpty)
          GlassPanel(
            child: Text(
              'No route recorded yet. Open the trip on the map and record the first point.',
              style: text.bodyMedium?.copyWith(color: AppColors.textMuted),
            ),
          )
        else if (showMap)
          ClipRRect(
            borderRadius: BorderRadius.circular(24),
            child: SizedBox(
              height: 200,
              // A still preview: the full, movable map is on the Map tab.
              child: FlutterMap(
                options: MapOptions(
                  initialCenter: route.isNotEmpty
                      ? LatLng(route.first.latitude, route.first.longitude)
                      : LatLng(markers.first.latitude, markers.first.longitude),
                  initialZoom: 13,
                  initialCameraFit: fit,
                  interactionOptions: const InteractionOptions(flags: InteractiveFlag.none),
                ),
                children: [
                  TileLayer(
                    urlTemplate: 'https://tile.openstreetmap.org/{z}/{x}/{y}.png',
                    userAgentPackageName: 'com.triptracker.trip_tracker_app',
                  ),
                  ...tripMapLayers(route: route, markers: markers, markerSize: 28),
                ],
              ),
            ),
          ),
        if (route.isNotEmpty) ...[
          const SizedBox(height: 6),
          Text(
            '${route.length} points recorded · © OpenStreetMap contributors',
            style: text.labelSmall?.copyWith(color: AppColors.textMuted),
          ),
        ],
        if (markers.isNotEmpty) ...[
          const SizedBox(height: 24),
          Text('Markers', style: text.titleLarge),
          const SizedBox(height: 8),
          for (final marker in markers) ...[
            GlassPanel(
              padding: const EdgeInsets.all(14),
              child: Row(
                children: [
                  MarkerBadge(category: marker.category, size: 44),
                  const SizedBox(width: 12),
                  Expanded(
                    child: Column(
                      mainAxisSize: MainAxisSize.min,
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(marker.title, style: text.titleSmall),
                        Text(
                          marker.description ?? marker.category.label,
                          style: text.bodySmall?.copyWith(color: AppColors.textSecondary),
                        ),
                      ],
                    ),
                  ),
                ],
              ),
            ),
            const SizedBox(height: 8),
          ],
        ],
      ],
    );
  }
}

/// A small colored label, like the "25 lessons" chips of the style reference.
class _Pill extends StatelessWidget {
  const _Pill({required this.icon, required this.label, required this.color});

  final IconData icon;
  final String label;
  final Color color;

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 10),
      decoration: BoxDecoration(color: color, borderRadius: BorderRadius.circular(24)),
      child: Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          Icon(icon, size: 18, color: AppColors.background),
          const SizedBox(width: 6),
          Text(label, style: const TextStyle(color: AppColors.background, fontWeight: FontWeight.w600)),
        ],
      ),
    );
  }
}
