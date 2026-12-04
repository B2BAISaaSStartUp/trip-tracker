import 'package:flutter_map/flutter_map.dart';
import 'package:latlong2/latlong.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/api/route_point.dart';
import '../../core/api/trip_marker.dart';
import '../../theme/app_colors.dart';
import 'marker_style.dart';

/// Map layers of a trip: the recorded route as a line and the markers as colored badges.
List<Widget> tripMapLayers({
  required List<RoutePoint> route,
  required List<TripMarker> markers,
  double markerSize = 36,

  /// Called when a marker is tapped. Without it the markers only show.
  ValueChanged<TripMarker>? onMarkerTap,
}) {
  return [
    if (route.length > 1)
      PolylineLayer(
        polylines: [
          Polyline(
            points: [for (final p in route) LatLng(p.latitude, p.longitude)],
            strokeWidth: 5,
            color: AppColors.pinkDeep,
            borderStrokeWidth: 2,
            borderColor: Colors.white,
          ),
        ],
      ),
    if (markers.isNotEmpty)
      MarkerLayer(
        markers: [
          for (final m in markers)
            Marker(
              point: LatLng(m.latitude, m.longitude),
              width: markerSize,
              height: markerSize,
              child: GestureDetector(
                onTap: onMarkerTap == null ? null : () => onMarkerTap(m),
                child: Tooltip(message: m.title, child: MarkerBadge(category: m.category, size: markerSize)),
              ),
            ),
        ],
      ),
  ];
}

/// Camera that shows the whole route and every marker, or null when there is nothing to frame.
CameraFit? tripCameraFit({
  required List<RoutePoint> route,
  required List<TripMarker> markers,
  EdgeInsets padding = const EdgeInsets.all(48),
}) {
  final points = [
    for (final p in route) LatLng(p.latitude, p.longitude),
    for (final m in markers) LatLng(m.latitude, m.longitude),
  ];

  // Bounds of a single point have no size; the caller keeps its default view instead.
  if (points.toSet().length < 2) {
    return null;
  }

  return CameraFit.bounds(bounds: LatLngBounds.fromPoints(points), padding: padding, maxZoom: 16);
}
