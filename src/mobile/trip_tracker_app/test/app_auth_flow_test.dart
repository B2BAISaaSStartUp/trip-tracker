import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:trip_tracker_app/app.dart';
import 'package:trip_tracker_app/core/api/fake_api_client.dart';
import 'package:trip_tracker_app/core/auth/app_mode.dart';
import 'package:trip_tracker_app/core/auth/app_session.dart';
import 'package:trip_tracker_app/core/auth/memory_token_store.dart';
import 'package:trip_tracker_app/core/auth/mode_store.dart';
import 'package:trip_tracker_app/core/location/location_service.dart';
import 'package:trip_tracker_app/core/tracking/track_point_buffer.dart';

import 'fake_auth_api.dart';

/// The signed-out screens never reach the buffer or the location, so these stand-ins fail if they are touched.
class _Untouched implements TrackPointBuffer, LocationService {
  @override
  dynamic noSuchMethod(Invocation invocation) => throw UnimplementedError('${invocation.memberName}');
}

void main() {
  Future<AppSession> open(WidgetTester tester) async {
    tester.view.physicalSize = const Size(900, 1800);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);

    final session = AppSession(tokens: MemoryTokenStore(), modes: MemoryModeStore(), mode: AppMode.live);
    final untouched = _Untouched();
    await tester.pumpWidget(TripTrackerApp(
      session: session,
      demoApi: FakeApiClient(),
      liveApi: FakeApiClient(),
      auth: FakeAuthApi(),
      buffer: untouched,
      location: untouched,
    ));
    return session;
  }

  testWidgets('on the real API without a signed-in user the app starts on the sign-in screen', (tester) async {
    await open(tester);

    expect(find.text('Welcome back'), findsOneWidget);
    expect(find.text('Sign in'), findsOneWidget);
  });

  testWidgets('the sign-in screen leads to sign-up and back', (tester) async {
    await open(tester);

    await tester.tap(find.text('Create an account'));
    await tester.pump();
    expect(find.text('Create your account'), findsOneWidget);

    await tester.tap(find.text('I already have an account'));
    await tester.pump();
    expect(find.text('Welcome back'), findsOneWidget);
  });
}
