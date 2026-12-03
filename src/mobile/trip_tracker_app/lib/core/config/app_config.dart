/// Settings chosen at build time with `--dart-define`, so no address or secret is hard-coded.
///
/// ```
/// flutter run                                          # starts on demo data, no server needed
/// flutter run --dart-define=USE_FAKE_API=false         # starts on the real API at http://10.0.2.2:5183
/// flutter run --dart-define=USE_FAKE_API=false --dart-define=API_BASE_URL=http://192.168.0.10:5183
/// ```
///
/// `USE_FAKE_API` only decides the first start: the account sheet in the app switches between demo data and the
/// real API, and the app remembers the last choice.
class AppConfig {
  const AppConfig({required this.apiBaseUrl, required this.useFakeApi});

  /// Reads the values passed with `--dart-define`.
  factory AppConfig.fromEnvironment() => const AppConfig(
        // 10.0.2.2 is the computer that runs the Android emulator; localhost would be the emulator itself.
        apiBaseUrl: String.fromEnvironment('API_BASE_URL', defaultValue: 'http://10.0.2.2:5183'),
        // The first start; later the user's own choice in the app is used.
        useFakeApi: bool.fromEnvironment('USE_FAKE_API', defaultValue: true),
      );

  final String apiBaseUrl;
  final bool useFakeApi;
}
