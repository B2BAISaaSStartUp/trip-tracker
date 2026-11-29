import 'dart:ui';

import 'package:material_ui/material_ui.dart';

import 'app_colors.dart';

/// A frosted, semi-transparent panel: blurs what is behind it.
class GlassPanel extends StatelessWidget {
  const GlassPanel({
    super.key,
    required this.child,
    this.padding = const EdgeInsets.all(16),
    this.radius = 24,
    this.blur = 24,
    this.color = AppColors.glassFill,
  });

  final Widget child;
  final EdgeInsetsGeometry padding;
  final double radius;
  final double blur;

  /// Fill of the glass; use [AppColors.glassDark] over light content such as the map.
  final Color color;

  @override
  Widget build(BuildContext context) {
    final shape = BorderRadius.circular(radius);
    return ClipRRect(
      borderRadius: shape,
      child: BackdropFilter(
        filter: ImageFilter.blur(sigmaX: blur, sigmaY: blur),
        child: DecoratedBox(
          decoration: BoxDecoration(
            color: color,
            borderRadius: shape,
            border: Border.all(color: AppColors.glassBorder),
          ),
          child: Padding(padding: padding, child: child),
        ),
      ),
    );
  }
}

/// A round frosted button, like the back and share buttons of the style reference.
class GlassIconButton extends StatelessWidget {
  const GlassIconButton({
    super.key,
    required this.icon,
    required this.onPressed,
    required this.tooltip,
    this.size = 48,
    this.color = AppColors.glassFill,
  });

  final IconData icon;
  final VoidCallback? onPressed;
  final String tooltip;
  final double size;
  final Color color;

  @override
  Widget build(BuildContext context) {
    return Tooltip(
      message: tooltip,
      child: SizedBox.square(
        dimension: size,
        child: GlassPanel(
          radius: size / 2,
          padding: EdgeInsets.zero,
          color: color,
          child: Material(
            type: MaterialType.transparency,
            child: InkWell(
              customBorder: const CircleBorder(),
              onTap: onPressed,
              child: Icon(
                icon,
                color: onPressed == null ? AppColors.textMuted : AppColors.textPrimary,
                size: size * 0.45,
              ),
            ),
          ),
        ),
      ),
    );
  }
}
