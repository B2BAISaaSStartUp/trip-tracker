import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:trip_tracker_app/core/auth/app_mode.dart';
import 'package:trip_tracker_app/core/auth/app_session.dart';
import 'package:trip_tracker_app/core/auth/memory_token_store.dart';
import 'package:trip_tracker_app/core/auth/mode_store.dart';
import 'package:trip_tracker_app/features/auth/account_sheet.dart';
import 'package:trip_tracker_app/theme/app_theme.dart';

import 'fake_auth_api.dart';

void main() {
  late FakeAuthApi auth;
  late int closed;

  setUp(() {
    auth = FakeAuthApi();
    closed = 0;
  });

  Future<AppSession> open(WidgetTester tester, {required AppMode mode, bool signedIn = false}) async {
    final session = AppSession(
      tokens: MemoryTokenStore('access', 'refresh'),
      modes: MemoryModeStore(),
      mode: mode,
      signedIn: signedIn,
    );
    if (signedIn) {
      session.signedIn(testUser);
    }

    await tester.pumpWidget(MaterialApp(
      theme: AppTheme.dark(),
      home: Scaffold(
        body: AccountSheet(session: session, auth: auth, onClose: () => closed++),
      ),
    ));
    return session;
  }

  testWidgets('on demo data it says so and offers the real API', (tester) async {
    final session = await open(tester, mode: AppMode.demo);

    expect(find.text('Demo data'), findsOneWidget);
    expect(find.text('Sign out'), findsNothing);

    await tester.tap(find.text('Use the real API'));
    await tester.pump();

    expect(closed, 1);
    expect(session.mode, AppMode.live);
  });

  testWidgets('on the real API it shows who is signed in', (tester) async {
    await open(tester, mode: AppMode.live, signedIn: true);

    expect(find.text('Ann'), findsOneWidget);
    expect(find.text('ann@example.com'), findsOneWidget);
  });

  testWidgets('after a restart, when the name is not known, it still says the user is signed in', (tester) async {
    final session = AppSession(
      tokens: MemoryTokenStore('access', 'refresh'),
      modes: MemoryModeStore(),
      mode: AppMode.live,
      signedIn: true,
    );
    await tester.pumpWidget(MaterialApp(
      theme: AppTheme.dark(),
      home: Scaffold(body: AccountSheet(session: session, auth: auth, onClose: () {})),
    ));

    expect(find.text('Signed in'), findsOneWidget);
  });

  testWidgets('Sign out closes the sheet, signs out on the server and returns to the sign-in state', (tester) async {
    final session = await open(tester, mode: AppMode.live, signedIn: true);

    await tester.tap(find.text('Sign out'));
    await tester.pump();

    expect(closed, 1);
    expect(auth.logouts, 1);
    expect(session.isSignedIn, isFalse);
  });

  testWidgets('"Use demo data" switches the mode without signing out', (tester) async {
    final session = await open(tester, mode: AppMode.live, signedIn: true);

    await tester.tap(find.text('Use demo data'));
    await tester.pump();

    expect(closed, 1);
    expect(session.mode, AppMode.demo);
    expect(auth.logouts, 0);
    expect(session.isSignedIn, isTrue);
  });
}
