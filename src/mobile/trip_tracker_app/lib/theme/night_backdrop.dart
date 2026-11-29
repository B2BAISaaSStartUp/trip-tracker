import 'dart:ui';

import 'package:material_ui/material_ui.dart';

import 'app_colors.dart';

/// The background of every screen: a dark plum gradient with two soft, blurred glows
/// that the glass panels pick up.
class NightBackdrop extends StatelessWidget {
  const NightBackdrop({super.key, required this.child});

  final Widget child;

  @override
  Widget build(BuildContext context) {
    return DecoratedBox(
      decoration: const BoxDecoration(
        gradient: LinearGradient(
          begin: Alignment.topCenter,
          end: Alignment.bottomCenter,
          colors: [AppColors.backgroundRaised, AppColors.background],
        ),
      ),
      child: Stack(
        children: [
          const Positioned(top: -120, right: -80, child: _Glow(color: AppColors.pink, size: 280)),
          const Positioned(bottom: 80, left: -120, child: _Glow(color: AppColors.periwinkle, size: 260)),
          Positioned.fill(child: child),
        ],
      ),
    );
  }
}

class _Glow extends StatelessWidget {
  const _Glow({required this.color, required this.size});

  final Color color;
  final double size;

  @override
  Widget build(BuildContext context) {
    return IgnorePointer(
      child: ImageFiltered(
        imageFilter: ImageFilter.blur(sigmaX: 90, sigmaY: 90),
        child: Container(
          width: size,
          height: size,
          decoration: BoxDecoration(
            shape: BoxShape.circle,
            color: color.withValues(alpha: 0.35),
          ),
        ),
      ),
    );
  }
}
