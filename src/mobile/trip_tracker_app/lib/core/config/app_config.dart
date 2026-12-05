/// Settings chosen at build time with `--dart-define`, so no address or secret is hard-coded.
///
/// ```
/// flutter run                                          # starts on demo data, no server needed
/// flutter run --dart-define=USE_FAKE_API=false         # starts on the real API at http://10.0.2.2:5183
/// flutter run --dart-define=USE_FAKE_API=false --dart-define=API_BASE_URL=http://192.168.0.10:5183
/// flutter run --dart-define=WEB_BASE_URL=http://192.168.0.10:5200   # the address in copied trip links
/// ```
///
/// `USE_FAKE_API` only decides the first start: the account sheet in the app switches between demo data and the
/// real API, and the app remembers the last choice.
class AppConfig {
  const AppConfig({required this.apiBaseUrl, required this.useFakeApi, this.webBaseUrl = defaultWebBaseUrl});

  /// Reads the values passed with `--dart-define`.
  factory AppConfig.fromEnvironment() => const AppConfig(
        // 10.0.2.2 is the computer that runs the Android emulator; localhost would be the emulator itself.
        apiBaseUrl: String.fromEnvironment('API_BASE_URL', defaultValue: 'http://10.0.2.2:5183'),
        // The first start; later the user's own choice in the app is used.
        useFakeApi: bool.fromEnvironment('USE_FAKE_API', defaultValue: true),
        webBaseUrl: String.fromEnvironment('WEB_BASE_URL', defaultValue: defaultWebBaseUrl),
      );

  /// The web client of the local setup. A copied link is opened in a browser, usually on the computer that runs the
  /// servers, so this is not the emulator's `10.0.2.2`.
  static const defaultWebBaseUrl = 'http://localhost:5200';

  /// The guest page of a trip in the web client: `/shared/{token}`.
  static String sharedTripLink(String webBaseUrl, String shareToken) {
    final base = webBaseUrl.endsWith('/') ? webBaseUrl.substring(0, webBaseUrl.length - 1) : webBaseUrl;
    return '$base/shared/${Uri.encodeComponent(shareToken)}';
  }

  final String apiBaseUrl;
  final bool useFakeApi;

  /// Address of the web client, for the links the app copies.
  final String webBaseUrl;
}
