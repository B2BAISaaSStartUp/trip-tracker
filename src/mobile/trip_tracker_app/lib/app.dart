import 'package:material_ui/material_ui.dart';

import 'core/api/api_client.dart';
import 'core/auth/app_mode.dart';
import 'core/auth/app_session.dart';
import 'core/auth/auth_api.dart';
import 'core/config/app_config.dart';
import 'core/location/location_service.dart';
import 'core/photos/photo_picker.dart';
import 'core/tracking/track_point_buffer.dart';
import 'features/auth/account_sheet.dart';
import 'features/auth/auth_flow.dart';
import 'features/shell/home_shell.dart';
import 'theme/app_theme.dart';

/// The root widget. Receives every dependency from [main], so tests can pass fakes.
///
/// What it shows follows [session]: the demo trips (with [demoApi]), the real trips (with [liveApi]) when a user
/// is signed in, or the sign-in screens when the real API has no user.
class TripTrackerApp extends StatefulWidget {
  const TripTrackerApp({
    super.key,
    required this.session,
    required this.demoApi,
    required this.liveApi,
    required this.auth,
    required this.buffer,
    required this.location,
    this.photoPicker,
    this.webBaseUrl = AppConfig.defaultWebBaseUrl,
  });

  final AppSession session;

  /// Used in [AppMode.demo].
  final ApiClient demoApi;

  /// Used in [AppMode.live] by a signed-in user.
  final ApiClient liveApi;

  /// Signs in, signs up and signs out on the real API.
  final AuthApi auth;

  final TrackPointBuffer buffer;
  final LocationService location;

  /// Chooses photos on the phone; the `image_picker` plugin when null, so tests can pass a fake.
  final PhotoPicker? photoPicker;

  /// Address of the web client, for the trip links the app copies.
  final String webBaseUrl;

  @override
  State<TripTrackerApp> createState() => _TripTrackerAppState();
}

class _TripTrackerAppState extends State<TripTrackerApp> {
  final _navigatorKey = GlobalKey<NavigatorState>();

  @override
  void initState() {
    super.initState();
    widget.session.addListener(_closePushedScreens);
  }

  @override
  void didUpdateWidget(TripTrackerApp oldWidget) {
    super.didUpdateWidget(oldWidget);
    if (oldWidget.session != widget.session) {
      oldWidget.session.removeListener(_closePushedScreens);
      widget.session.addListener(_closePushedScreens);
    }
  }

  @override
  void dispose() {
    widget.session.removeListener(_closePushedScreens);
    super.dispose();
  }

  /// When the session changes (signed out, expired, demo switched), a trip screen opened on top of the old home
  /// would show data of the old session: go back to the root, which is rebuilt for the new session.
  void _closePushedScreens() => _navigatorKey.currentState?.popUntil((route) => route.isFirst);

  @override
  Widget build(BuildContext context) {
    return MaterialApp(
      navigatorKey: _navigatorKey,
      title: 'Trip Tracker',
      debugShowCheckedModeBanner: false,
      theme: AppTheme.dark(),
      home: ListenableBuilder(
        listenable: widget.session,
        builder: (context, _) => _home(context),
      ),
    );
  }

  Widget _home(BuildContext context) {
    final session = widget.session;

    if (session.mode == AppMode.live && !session.isSignedIn) {
      return AuthFlow(
        key: const ValueKey('auth'),
        auth: widget.auth,
        onSignedIn: session.signedIn,
        onUseDemo: session.useDemo,
      );
    }

    final demo = session.mode == AppMode.demo;
    return HomeShell(
      // A new key per mode: the trips of one mode must not be reused for the other.
      key: ValueKey(demo ? 'demo' : 'live'),
      api: demo ? widget.demoApi : widget.liveApi,
      buffer: widget.buffer,
      location: widget.location,
      photoPicker: widget.photoPicker,
      webBaseUrl: widget.webBaseUrl,
      isDemo: demo,
      onAccount: () => showAccountSheet(context, session: session, auth: widget.auth),
    );
  }
}
