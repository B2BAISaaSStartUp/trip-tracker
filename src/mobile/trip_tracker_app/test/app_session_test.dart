import 'package:flutter_test/flutter_test.dart';
import 'package:trip_tracker_app/core/api/api_exception.dart';
import 'package:trip_tracker_app/core/auth/app_mode.dart';
import 'package:trip_tracker_app/core/auth/app_session.dart';
import 'package:trip_tracker_app/core/auth/memory_token_store.dart';
import 'package:trip_tracker_app/core/auth/mode_store.dart';

import 'fake_auth_api.dart';

void main() {
  group('restore', () {
    test('without tokens the user is signed out, and the build setting gives the mode', () async {
      final session = await AppSession.restore(
        tokens: MemoryTokenStore(),
        modes: MemoryModeStore(),
        defaultMode: AppMode.live,
      );

      expect(session.mode, AppMode.live);
      expect(session.isSignedIn, isFalse);
      expect(session.isDemo, isFalse);
    });

    test('a saved refresh token means signed in, without asking the server yet', () async {
      final session = await AppSession.restore(
        tokens: MemoryTokenStore('access', 'refresh'),
        modes: MemoryModeStore(),
        defaultMode: AppMode.live,
      );

      expect(session.isSignedIn, isTrue);
    });

    test('the mode the user chose last time wins over the build setting', () async {
      final session = await AppSession.restore(
        tokens: MemoryTokenStore(),
        modes: MemoryModeStore(AppMode.demo),
        defaultMode: AppMode.live,
      );

      expect(session.mode, AppMode.demo);
      expect(session.isDemo, isTrue);
    });
  });

  group('switching between demo data and the real API', () {
    test('useLive and useDemo change the mode, tell the listeners and remember the choice', () async {
      final modes = MemoryModeStore();
      final session = AppSession(tokens: MemoryTokenStore(), modes: modes, mode: AppMode.demo);
      var notified = 0;
      session.addListener(() => notified++);

      await session.useLive();
      expect(session.mode, AppMode.live);
      expect(await modes.read(), AppMode.live);

      await session.useDemo();
      expect(session.mode, AppMode.demo);
      expect(await modes.read(), AppMode.demo);
      expect(notified, 2);
    });

    test('switching to the mode it is already in changes nothing', () async {
      final session = AppSession(tokens: MemoryTokenStore(), modes: MemoryModeStore(), mode: AppMode.demo);
      var notified = 0;
      session.addListener(() => notified++);

      await session.useDemo();

      expect(notified, 0);
    });

    test('the demo and live sign-in states do not affect each other', () async {
      final session = AppSession(tokens: MemoryTokenStore(), modes: MemoryModeStore(), mode: AppMode.live);
      session.signedIn(testUser);

      await session.useDemo();
      await session.useLive();

      expect(session.isSignedIn, isTrue);
      expect(session.user, testUser);
    });
  });

  group('signing in and out', () {
    test('signedIn remembers the user and tells the listeners', () {
      final session = AppSession(tokens: MemoryTokenStore(), modes: MemoryModeStore(), mode: AppMode.live);
      var notified = 0;
      session.addListener(() => notified++);

      session.signedIn(testUser);

      expect(session.isSignedIn, isTrue);
      expect(session.user, testUser);
      expect(notified, 1);
    });

    test('signOut asks the server, clears the tokens and forgets the user', () async {
      final tokens = MemoryTokenStore('access', 'refresh');
      final auth = FakeAuthApi();
      final session = AppSession(tokens: tokens, modes: MemoryModeStore(), mode: AppMode.live, signedIn: true);
      session.signedIn(testUser);

      await session.signOut(auth);

      expect(auth.logouts, 1);
      expect(session.isSignedIn, isFalse);
      expect(session.user, isNull);
      expect(await tokens.readRefreshToken(), isNull);
      expect(await tokens.readAccessToken(), isNull);
    });

    test('signOut signs out on the device even if the call to the server fails', () async {
      final tokens = MemoryTokenStore('access', 'refresh');
      final auth = FakeAuthApi()..failure = const ApiException('Cannot reach the server.');
      final session = AppSession(tokens: tokens, modes: MemoryModeStore(), mode: AppMode.live, signedIn: true);

      await session.signOut(auth);

      expect(session.isSignedIn, isFalse);
      expect(await tokens.readRefreshToken(), isNull);
    });

    test('expire (the server refused the refresh token) sends the user back to sign in, once', () {
      final session = AppSession(tokens: MemoryTokenStore(), modes: MemoryModeStore(), mode: AppMode.live, signedIn: true);
      var notified = 0;
      session.addListener(() => notified++);

      session.expire();
      session.expire();

      expect(session.isSignedIn, isFalse);
      expect(notified, 1);
    });
  });
}
