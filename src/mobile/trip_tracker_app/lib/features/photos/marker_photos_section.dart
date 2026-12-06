import 'package:material_ui/material_ui.dart';

import '../../core/api/api_client.dart';
import '../../core/photos/photo_picker.dart';
import 'photos_section.dart';

/// The photos of one marker, shown in its details on the map, with buttons to add up to 20.
class MarkerPhotosSection extends StatelessWidget {
  const MarkerPhotosSection({
    super.key,
    required this.api,
    required this.picker,
    required this.tripId,
    required this.markerId,
  });

  final ApiClient api;
  final PhotoPicker picker;
  final String tripId;
  final String markerId;

  @override
  Widget build(BuildContext context) =>
      PhotosSection(api: api, tripId: tripId, markerId: markerId, picker: picker);
}
