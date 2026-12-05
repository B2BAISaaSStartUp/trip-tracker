import 'package:material_ui/material_ui.dart';

import 'app.dart';
import 'core/api/fake_api_client.dart';
import 'core/api/http_api_client.dart';
import 'core/auth/app_mode.dart';
import 'core/auth/app_session.dart';
import 'core/auth/mode_store.dart';
import 'core/auth/secure_token_store.dart';
import 'core/config/app_config.dart';
import 'core/location/geolocator_location_service.dart';
import 'core/tracking/sqlite_track_point_buffer.dart';

/// Composition root: the only place that chooses implementations.
Future<void> main() async {
  WidgetsFlutterBinding.ensureInitialized();

  final config = AppConfig.fromEnvironment();
  final tokens = SecureTokenStore();

  // The mode the user chose last time wins over the build setting, which only gives the first start.
  final session = await AppSession.restore(
    tokens: tokens,
    modes: SecureModeStore(),
    defaultMode: config.useFakeApi ? AppMode.demo : AppMode.live,
  );

  // One client for trips and for signing in: it keeps the tokens and refreshes them. When the server refuses the
  // refresh token, the session expires and the app shows the sign-in screen.
  final live = HttpApiClient(
    baseUrl: config.apiBaseUrl,
    tokenStore: tokens,
    onSessionExpired: session.expire,
  );

  runApp(TripTrackerApp(
    session: session,
    demoApi: FakeApiClient(),
    liveApi: live,
    auth: live,
    buffer: await SqliteTrackPointBuffer.open(),
    location: GeolocatorLocationService(),
    webBaseUrl: config.webBaseUrl,
  ));
}
