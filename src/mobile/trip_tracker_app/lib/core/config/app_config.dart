/// Settings chosen at build time with `--dart-define`, so no address or secret is hard-coded.
///
/// ```
/// flutter run                                          # demo data, no server needed
/// flutter run --dart-define=USE_FAKE_API=false         # real API at http://10.0.2.2:5183
/// flutter run --dart-define=USE_FAKE_API=false --dart-define=API_BASE_URL=http://192.168.0.10:5183
/// ```
class AppConfig {
  const AppConfig({required this.apiBaseUrl, required this.useFakeApi});

  /// Reads the values passed with `--dart-define`.
  factory AppConfig.fromEnvironment() => const AppConfig(
        // 10.0.2.2 is the computer that runs the Android emulator; localhost would be the emulator itself.
        apiBaseUrl: String.fromEnvironment('API_BASE_URL', defaultValue: 'http://10.0.2.2:5183'),
        // Until the database has tables and the app has a sign-in screen, the API cannot return trips.
        useFakeApi: bool.fromEnvironment('USE_FAKE_API', defaultValue: true),
      );

  final String apiBaseUrl;
  final bool useFakeApi;
}
