import 'package:material_ui/material_ui.dart';

import '../../core/api/api_client.dart';
import '../../core/photos/photo_picker.dart';
import 'photos_section.dart';

/// Every photo of a trip, of its markers and of the trip itself, as a grid (FR-16, the gallery of FR-18). With a
/// [picker], photos can be added to the trip without a marker.
class TripGallery extends StatelessWidget {
  const TripGallery({super.key, required this.api, required this.tripId, this.picker});

  final ApiClient api;
  final String tripId;
  final PhotoPicker? picker;

  @override
  Widget build(BuildContext context) => PhotosSection(
        api: api,
        tripId: tripId,
        picker: picker,
        grid: true,
        emptyText: 'No photos yet. Add them here, or to a marker on the map.',
      );
}
