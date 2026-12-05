import 'package:flutter_map/flutter_map.dart';
import 'package:intl/intl.dart';
import 'package:latlong2/latlong.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/api/api_client.dart';
import '../../core/api/route_point.dart';
import '../../core/api/route_summary.dart';
import '../../core/api/trip.dart';
import '../../core/api/trip_marker.dart';
import '../../core/tracking/track_point_buffer.dart';
import '../../theme/app_colors.dart';
import '../../theme/glass.dart';
import '../../theme/night_backdrop.dart';
import '../common/coming_soon_tile.dart';
import '../common/marker_style.dart';
import '../common/trip_map_layers.dart';

/// One trip: dates, who can see it, a preview of the route, its markers, and what is planned next.
class TripDetailsScreen extends StatefulWidget {
  const TripDetailsScreen({
    super.key,
    required this.trip,
    required this.api,
    required this.buffer,
    required this.onRecordOnMap,
    this.index = 0,
    this.showMapPreview = true,
  });

  final Trip trip;
  final ApiClient api;
  final TrackPointBuffer buffer;

  /// Makes this the active trip and opens the map.
  final VoidCallback onRecordOnMap;

  /// Position of the trip's card in the list; keeps the same pink or periwinkle color.
  final int index;

  /// Tests turn the preview off: it loads map tiles from the internet.
  final bool showMapPreview;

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

  int get _days => widget.trip.endDate.difference(widget.trip.startDate).inDays + 1;

  @override
  Widget build(BuildContext context) {
    final trip = widget.trip;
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
                      GlassIconButton(
                        icon: Icons.arrow_back,
                        tooltip: 'Back',
                        color: AppColors.glassDark,
                        onPressed: () => Navigator.of(context).pop(),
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
                      _Pill(icon: _accessIcon(trip.accessLevel), label: trip.accessLevel.label, color: AppColors.pink),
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
                  Text('Next up', style: text.titleLarge),
                  const SizedBox(height: 8),
                  const ComingSoonTile(
                    icon: Icons.photo_library_outlined,
                    title: 'Photos',
                    subtitle: 'Add photos and pin them to markers',
                  ),
                  const SizedBox(height: 8),
                  const ComingSoonTile(
                    icon: Icons.ios_share,
                    title: 'Share link',
                    subtitle: 'Send the trip to friends who have no account',
                  ),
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
                      onPressed: widget.onRecordOnMap,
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
