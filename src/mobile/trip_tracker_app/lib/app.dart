import 'package:material_ui/material_ui.dart';

import 'core/api/api_client.dart';
import 'core/location/location_service.dart';
import 'core/tracking/track_point_buffer.dart';
import 'features/shell/home_shell.dart';
import 'theme/app_theme.dart';

/// The root widget. Receives every dependency from [main], so tests can pass fakes.
class TripTrackerApp extends StatelessWidget {
  const TripTrackerApp({
    super.key,
    required this.api,
    required this.buffer,
    required this.location,
    this.isDemo = false,
  });

  final ApiClient api;
  final TrackPointBuffer buffer;
  final LocationService location;
  final bool isDemo;

  @override
  Widget build(BuildContext context) {
    return MaterialApp(
      title: 'Trip Tracker',
      debugShowCheckedModeBanner: false,
      theme: AppTheme.dark(),
      home: HomeShell(api: api, buffer: buffer, location: location, isDemo: isDemo),
    );
  }
}
