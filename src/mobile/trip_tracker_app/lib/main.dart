import 'package:material_ui/material_ui.dart';

import 'app.dart';
import 'core/api/api_client.dart';
import 'core/api/fake_api_client.dart';
import 'core/api/http_api_client.dart';
import 'core/auth/secure_token_store.dart';
import 'core/config/app_config.dart';
import 'core/location/geolocator_location_service.dart';
import 'core/tracking/sqlite_track_point_buffer.dart';

/// Composition root: the only place that chooses implementations.
Future<void> main() async {
  WidgetsFlutterBinding.ensureInitialized();

  final config = AppConfig.fromEnvironment();
  final ApiClient api = config.useFakeApi
      ? FakeApiClient()
      : HttpApiClient(baseUrl: config.apiBaseUrl, tokenStore: SecureTokenStore());

  runApp(TripTrackerApp(
    api: api,
    buffer: await SqliteTrackPointBuffer.open(),
    location: GeolocatorLocationService(),
    isDemo: config.useFakeApi,
  ));
}
