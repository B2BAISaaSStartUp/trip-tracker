import 'package:material_ui/material_ui.dart';

import '../../core/api/trip_marker.dart';
import '../../theme/app_colors.dart';
import '../../theme/glass.dart';
import '../common/marker_style.dart';

/// What the user chose in the details of a marker.
enum MarkerAction { edit, delete }

/// Shows a marker and returns what the user wants to do with it, or null when the sheet was just closed.
/// [photos] is shown under the description, for example the marker's photos with buttons to add more.
Future<MarkerAction?> showMarkerDetails(BuildContext context, TripMarker marker, {Widget? photos}) {
  return showModalBottomSheet<MarkerAction>(
    context: context,
    backgroundColor: Colors.transparent,
    // Taller than half the screen when there are photos.
    isScrollControlled: photos != null,
    builder: (sheetContext) => MarkerDetailsSheet(
      marker: marker,
      photos: photos,
      onAction: (action) => Navigator.of(sheetContext).pop(action),
    ),
  );
}

/// Asks "Delete this marker?" and returns true only when the user confirms.
Future<bool> confirmMarkerDeletion(BuildContext context, TripMarker marker) async {
  final confirmed = await showDialog<bool>(
    context: context,
    builder: (dialogContext) => AlertDialog(
      title: const Text('Delete marker?'),
      content: Text('"${marker.title}" will be removed from the trip. Photos attached to it stay in the gallery.'),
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

/// A marker with its category, visit date and description, and the buttons to change or delete it.
class MarkerDetailsSheet extends StatelessWidget {
  const MarkerDetailsSheet({super.key, required this.marker, required this.onAction, this.photos});

  final TripMarker marker;
  final ValueChanged<MarkerAction> onAction;

  /// Shown under the description; nothing when null.
  final Widget? photos;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final visitDate = marker.visitDate;

    return SafeArea(
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: GlassPanel(
          padding: const EdgeInsets.all(20),
          child: SingleChildScrollView(
            child: Column(
              mainAxisSize: MainAxisSize.min,
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                Row(
                  children: [
                    MarkerBadge(category: marker.category, size: 44),
                    const SizedBox(width: 12),
                    Expanded(
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text(marker.title, style: text.titleMedium),
                          Text(
                            visitDate == null
                                ? marker.category.label
                                : '${marker.category.label} · ${MarkerDraft.formatDate(visitDate)}',
                            style: text.bodySmall?.copyWith(color: AppColors.textSecondary),
                          ),
                        ],
                      ),
                    ),
                  ],
                ),
                if (marker.description != null) ...[
                  const SizedBox(height: 12),
                  Text(marker.description!, style: text.bodyMedium),
                ],
                if (photos != null) ...[
                  const SizedBox(height: 16),
                  photos!,
                ],
                const SizedBox(height: 20),
                FilledButton(onPressed: () => onAction(MarkerAction.edit), child: const Text('Edit')),
                TextButton(
                  onPressed: () => onAction(MarkerAction.delete),
                  style: TextButton.styleFrom(foregroundColor: AppColors.pinkDeep),
                  child: const Text('Delete'),
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}
