import 'dart:async';

import 'package:trip_tracker_app/core/api/api_exception.dart';
import 'package:trip_tracker_app/core/auth/auth_api.dart';
import 'package:trip_tracker_app/core/auth/auth_user.dart';

const testUser = AuthUser(
  id: '11111111-1111-1111-1111-111111111111',
  email: 'ann@example.com',
  displayName: 'Ann',
  role: 'User',
);

/// [AuthApi] for tests: records the calls and answers with [testUser], or fails with [failure].
class FakeAuthApi implements AuthApi {
  /// The next calls fail with this (an [ApiException] or any other exception).
  Exception? failure;

  /// When set, the calls wait for it: lets a test look at the screen while the request is on its way.
  Completer<void>? gate;

  final logins = <({String email, String password})>[];
  final registrations = <({String email, String password, String displayName})>[];
  int logouts = 0;

  @override
  Future<AuthUser> login({required String email, required String password}) async {
    logins.add((email: email, password: password));
    await _answer();
    return testUser;
  }

  @override
  Future<AuthUser> register({required String email, required String password, required String displayName}) async {
    registrations.add((email: email, password: password, displayName: displayName));
    await _answer();
    return testUser;
  }

  @override
  Future<void> logout() async {
    logouts++;
    final error = failure;
    if (error != null) {
      throw error;
    }
  }

  Future<void> _answer() async {
    await gate?.future;
    final error = failure;
    if (error != null) {
      throw error;
    }
  }
}

const emailTaken = ApiException('An account with this e-mail already exists', statusCode: 409, code: 'auth.email.taken');
