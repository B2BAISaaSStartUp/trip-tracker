import '../api/api_exception.dart';
import 'auth_user.dart';

/// Signing in, signing up and signing out. Kept apart from `ApiClient` so that the many fakes of the trip
/// calls do not have to know about it. A successful [login] or [register] has already saved the tokens.
abstract interface class AuthApi {
  /// Throws [ApiException] with the server's message, for example for a wrong password.
  Future<AuthUser> login({required String email, required String password});

  /// Creates an account and signs it in. Throws [ApiException], for example for a weak password.
  Future<AuthUser> register({required String email, required String password, required String displayName});

  /// Revokes the refresh token on the server and forgets the tokens on the device. Never throws: when the
  /// server cannot be reached the device still signs out.
  Future<void> logout();
}
