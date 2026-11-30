import 'package:material_ui/material_ui.dart';

import 'app_colors.dart';

/// The single dark theme of the app.
abstract final class AppTheme {
  static ThemeData dark() {
    final scheme = ColorScheme.fromSeed(
      seedColor: AppColors.pink,
      brightness: Brightness.dark,
    ).copyWith(
      primary: AppColors.pink,
      secondary: AppColors.periwinkle,
      surface: AppColors.backgroundRaised,
      onPrimary: AppColors.background,
    );

    final base = ThemeData(
      useMaterial3: true,
      colorScheme: scheme,
      scaffoldBackgroundColor: AppColors.background,
    );

    return base.copyWith(
      textTheme: base.textTheme
          .copyWith(
            displaySmall: base.textTheme.displaySmall?.copyWith(fontWeight: FontWeight.w600, letterSpacing: -0.5),
            headlineMedium: base.textTheme.headlineMedium?.copyWith(fontWeight: FontWeight.w600, letterSpacing: -0.5),
            titleLarge: base.textTheme.titleLarge?.copyWith(fontWeight: FontWeight.w600),
            titleMedium: base.textTheme.titleMedium?.copyWith(fontWeight: FontWeight.w600),
          )
          .apply(bodyColor: AppColors.textPrimary, displayColor: AppColors.textPrimary),
      progressIndicatorTheme: const ProgressIndicatorThemeData(color: AppColors.pink),
      snackBarTheme: const SnackBarThemeData(
        behavior: SnackBarBehavior.floating,
        backgroundColor: AppColors.backgroundRaised,
        contentTextStyle: TextStyle(color: AppColors.textPrimary),
      ),
    );
  }
}
