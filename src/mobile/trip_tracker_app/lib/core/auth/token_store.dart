/// Keeps the access token (JWT) between app starts.
abstract interface class TokenStore {
  Future<String?> readAccessToken();

  Future<void> saveAccessToken(String token);

  Future<void> clear();
}
