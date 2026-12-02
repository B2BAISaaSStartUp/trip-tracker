import 'package:material_ui/material_ui.dart';

import '../../core/api/trip_marker.dart';
import '../../theme/app_colors.dart';

/// Icon, color and label of each marker category, shared by the map and the trip details.
extension MarkerCategoryStyle on MarkerCategory {
  IconData get icon => switch (this) {
        MarkerCategory.landmark => Icons.photo_camera_outlined,
        MarkerCategory.food => Icons.restaurant,
        MarkerCategory.lodging => Icons.bed_outlined,
        MarkerCategory.nature => Icons.landscape_outlined,
        MarkerCategory.other => Icons.place_outlined,
      };

  Color get color => switch (this) {
        MarkerCategory.landmark => AppColors.pink,
        MarkerCategory.food => AppColors.butter,
        MarkerCategory.lodging => AppColors.periwinkle,
        MarkerCategory.nature => AppColors.mint,
        MarkerCategory.other => AppColors.textSecondary,
      };

  String get label => switch (this) {
        MarkerCategory.landmark => 'Landmark',
        MarkerCategory.food => 'Food',
        MarkerCategory.lodging => 'Stay',
        MarkerCategory.nature => 'Nature',
        MarkerCategory.other => 'Place',
      };
}

/// The round colored badge of a marker.
class MarkerBadge extends StatelessWidget {
  const MarkerBadge({super.key, required this.category, this.size = 36});

  final MarkerCategory category;
  final double size;

  @override
  Widget build(BuildContext context) {
    return Container(
      width: size,
      height: size,
      decoration: BoxDecoration(
        color: category.color,
        shape: BoxShape.circle,
        border: Border.all(color: Colors.white, width: 2),
        boxShadow: const [BoxShadow(color: Color(0x66000000), blurRadius: 6, offset: Offset(0, 2))],
      ),
      child: Icon(category.icon, size: size * 0.5, color: AppColors.background),
    );
  }
}
