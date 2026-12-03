import 'package:flutter_secure_storage/flutter_secure_storage.dart';

import 'app_mode.dart';

/// Remembers whether the app shows demo data or talks to the real API, so the choice survives a restart.
abstract interface class ModeStore {
  /// The saved choice, or null when the user never made one.
  Future<AppMode?> read();

  Future<void> save(AppMode mode);
}

/// [ModeStore] that forgets the choice when the app closes. For tests.
class MemoryModeStore implements ModeStore {
  MemoryModeStore([this._mode]);

  AppMode? _mode;

  @override
  Future<AppMode?> read() async => _mode;

  @override
  Future<void> save(AppMode mode) async => _mode = mode;
}

/// [ModeStore] in the same secure storage as the tokens. The flag is not secret; this only avoids another
/// storage package.
class SecureModeStore implements ModeStore {
  SecureModeStore([FlutterSecureStorage? storage]) : _storage = storage ?? const FlutterSecureStorage();

  static const _key = 'app_mode';

  final FlutterSecureStorage _storage;

  @override
  Future<AppMode?> read() async {
    final value = await _storage.read(key: _key);
    return AppMode.values.where((mode) => mode.name == value).firstOrNull;
  }

  @override
  Future<void> save(AppMode mode) => _storage.write(key: _key, value: mode.name);
}
