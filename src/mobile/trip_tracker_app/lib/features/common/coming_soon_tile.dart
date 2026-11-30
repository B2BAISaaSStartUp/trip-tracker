import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/glass.dart';

/// A planned feature that is not built yet. Clearly marked, so it does not look like a broken button.
class ComingSoonTile extends StatelessWidget {
  const ComingSoonTile({super.key, required this.icon, required this.title, required this.subtitle});

  final IconData icon;
  final String title;
  final String subtitle;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    return Opacity(
      opacity: 0.75,
      child: GlassPanel(
        padding: const EdgeInsets.all(14),
        child: Row(
          children: [
            CircleAvatar(
              radius: 22,
              backgroundColor: AppColors.glassBorder,
              child: Icon(icon, color: AppColors.textSecondary),
            ),
            const SizedBox(width: 12),
            Expanded(
              child: Column(
                mainAxisSize: MainAxisSize.min,
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(title, style: text.titleSmall),
                  Text(subtitle, style: text.bodySmall?.copyWith(color: AppColors.textMuted)),
                ],
              ),
            ),
            const ComingSoonChip(),
          ],
        ),
      ),
    );
  }
}

/// The small "Coming soon" label.
class ComingSoonChip extends StatelessWidget {
  const ComingSoonChip({super.key});

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
      decoration: BoxDecoration(
        borderRadius: BorderRadius.circular(20),
        border: Border.all(color: AppColors.lilac),
      ),
      child: const Text(
        'Coming soon',
        style: TextStyle(color: AppColors.lilac, fontSize: 11, fontWeight: FontWeight.w600),
      ),
    );
  }
}
