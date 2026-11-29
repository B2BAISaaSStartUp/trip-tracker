import 'package:material_ui/material_ui.dart';

abstract final class AppColors {
  static const background = Color(0xFF120D18);
  static const backgroundRaised = Color(0xFF1E1528);

  static const pink = Color(0xFFF5A6E0);
  static const pinkDeep = Color(0xFFE77BCB);
  static const periwinkle = Color(0xFFA7B2FF);
  static const lilac = Color(0xFFC9A8FF);
  static const butter = Color(0xFFF6E08A);
  static const mint = Color(0xFFA6E8C9);

  static const textPrimary = Color(0xFFFFFFFF);
  static const textSecondary = Color(0xB3FFFFFF);
  static const textMuted = Color(0x80FFFFFF);

  /// Fill and border of a frosted glass panel.
  static const glassFill = Color(0x14FFFFFF);
  static const glassBorder = Color(0x24FFFFFF);

  /// Fill of a panel that floats over the light map: dark plum glass keeps white text readable.
  static const glassDark = Color(0x8C1E1528);

  static const pinkGradient = LinearGradient(
    begin: Alignment.topLeft,
    end: Alignment.bottomRight,
    colors: [Color(0xFFFBD3F0), pink, pinkDeep],
  );

  static const periwinkleGradient = LinearGradient(
    begin: Alignment.topLeft,
    end: Alignment.bottomRight,
    colors: [Color(0xFFD9DEFF), periwinkle, lilac],
  );
}
