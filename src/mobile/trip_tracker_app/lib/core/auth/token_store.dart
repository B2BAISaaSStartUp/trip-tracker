/// Keeps the tokens of the signed-in user between app starts: the short-lived access token (JWT) and the
/// single-use refresh token that gets the next pair.
abstract interface class TokenStore {
  Future<String?> readAccessToken();

  Future<String?> readRefreshToken();

  /// Replaces both tokens. The server issues a new refresh token with every refresh, so they change together.
  Future<void> saveTokens({required String accessToken, required String refreshToken});

  /// Forgets both tokens: sign-out, or a session the server no longer accepts.
  Future<void> clear();
}
