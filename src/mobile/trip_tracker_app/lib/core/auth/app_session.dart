import 'package:flutter/foundation.dart';

import 'app_mode.dart';
import 'auth_api.dart';
import 'auth_user.dart';
import 'mode_store.dart';
import 'token_store.dart';

/// What the app currently is: demo or live, and whether a user is signed in. The root widget listens to it and
/// shows the sign-in screens or the trips; the API client calls [expire] when the server stops accepting the
/// refresh token.
class AppSession extends ChangeNotifier {
  AppSession({
    required TokenStore tokens,
    required ModeStore modes,
    required AppMode mode,
    bool signedIn = false,
  })  : _tokens = tokens,
        _modes = modes,
        _mode = mode,
        _signedIn = signedIn;

  /// Starts from what the device remembers: the saved mode (else [defaultMode]), and signed in when a refresh
  /// token is stored. The token is not checked here; the first request that needs it will refresh it or expire.
  static Future<AppSession> restore({
    required TokenStore tokens,
    required ModeStore modes,
    required AppMode defaultMode,
  }) async {
    final mode = await modes.read() ?? defaultMode;
    final signedIn = await tokens.readRefreshToken() != null;
    return AppSession(tokens: tokens, modes: modes, mode: mode, signedIn: signedIn);
  }

  final TokenStore _tokens;
  final ModeStore _modes;

  AppMode _mode;
  bool _signedIn;
  AuthUser? _user;

  AppMode get mode => _mode;

  bool get isDemo => _mode == AppMode.demo;

  /// Whether the real API has a user. Meaningless in demo mode.
  bool get isSignedIn => _signedIn;

  /// The account that signed in during this run; null after a restart until the user signs in again.
  AuthUser? get user => _user;

  Future<void> useDemo() => _switchTo(AppMode.demo);

  Future<void> useLive() => _switchTo(AppMode.live);

  /// Called by the sign-in and sign-up screens after the tokens were saved.
  void signedIn(AuthUser user) {
    _user = user;
    _signedIn = true;
    notifyListeners();
  }

  /// Signs out on the server and on the device. The device signs out even if the server cannot be reached.
  Future<void> signOut(AuthApi auth) async {
    try {
      await auth.logout();
    } on Exception {
      // [AuthApi.logout] does not throw; this keeps a faulty implementation from leaving the user signed in.
    }

    await _tokens.clear();
    _signedIn = false;
    _user = null;
    notifyListeners();
  }

  /// The server no longer accepts the saved session (the tokens are already cleared): back to the sign-in screen.
  void expire() {
    if (!_signedIn) {
      return;
    }

    _signedIn = false;
    _user = null;
    notifyListeners();
  }

  Future<void> _switchTo(AppMode mode) async {
    if (_mode == mode) {
      return;
    }

    _mode = mode;
    notifyListeners();

    try {
      await _modes.save(mode);
    } on Exception {
      // The choice only fails to survive a restart; the app keeps working.
    }
  }
}
