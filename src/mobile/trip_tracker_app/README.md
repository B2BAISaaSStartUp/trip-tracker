# Trip Tracker — мобільний застосунок (Flutter)

Каркас Android-застосунку Trip Tracker: екрани «Trips» (список подорожей) і «Map» (карта OpenStreetMap),
абстракції для API, токена, геолокації та локального SQLite-буфера точок маршруту.

## Вимоги

- Flutter SDK (stable, 3.50+), перевірка: `flutter doctor`
- Android Studio з Android SDK і емулятором (Android 8.0 / API 26 або новіший)
- Windows: увімкнений «Режим розробника» (потрібен для плагінів)

## Запуск

```bash
cd src/mobile/trip_tracker_app
flutter pub get
flutter run                     # на запущеному емуляторі, з демо-даними
```

За замовчуванням застосунок показує **демо-дані** (`FakeApiClient`): серверу поки нема звідки взяти подорожі
(у БД немає таблиць, а в застосунку — входу). Щоб звертатися до справжнього API, запущеного на цьому ж комп'ютері:

```bash
flutter run --dart-define=USE_FAKE_API=false
# інша адреса сервера:
flutter run --dart-define=USE_FAKE_API=false --dart-define=API_BASE_URL=http://192.168.0.10:5183
```

Демо-режим показує три подорожі: дві з маршрутом і позначками (Карпати, Львів) і одну порожню.
На карті кнопка **Record point** зберігає поточну точку в локальний буфер, а **Sync** надсилає буфер
на сервер (`POST /api/trips/{id}/track/points`) і видаляє підтверджені точки.

Емулятор бачить комп'ютер за адресою `10.0.2.2`, тому за замовчуванням використовується `http://10.0.2.2:5183`
(порт API з `launchSettings.json`).

## Тести й перевірка коду

```bash
flutter analyze
flutter test
```

Тести не потребують емулятора: SQLite-буфер перевіряється через `sqflite_common_ffi`, HTTP — через `MockClient`.

## Структура

| Шлях | Призначення |
|---|---|
| `lib/main.dart` | Точка входу: вибір реалізацій (демо чи справжній API) |
| `lib/app.dart` | Кореневий віджет, тема |
| `lib/core/api/` | `ApiClient` (інтерфейс), `HttpApiClient`, `FakeApiClient` (демо-подорожі, маршрути й позначки), моделі `Trip`, `RoutePoint`, `TripMarker`, `UploadResult` |
| `lib/core/auth/` | `TokenStore` (інтерфейс), `SecureTokenStore` (Android Keystore), `MemoryTokenStore` |
| `lib/core/location/` | `LocationService` (інтерфейс), `GeolocatorLocationService` |
| `lib/core/tracking/` | `TrackPoint`, `TrackPointBuffer` (інтерфейс), `SqliteTrackPointBuffer` |
| `lib/core/config/` | `AppConfig`: налаштування з `--dart-define` |
| `lib/features/` | Екрани: `shell` (нижнє меню), `trips` (список і деталі подорожі), `map`; `common` — шари карти, стилі позначок, плашка «Coming soon» |
| `lib/theme/` | Кольори, тема, «скляні» панелі |
| `test/` | Віджет-тести екранів Trips і деталей подорожі, тести `HttpApiClient` і SQLite-буфера |

Екрани залежать лише від інтерфейсів із `lib/core`, а конкретні реалізації обираються в `main.dart`
(принцип інверсії залежностей), тому в тестах їх легко підмінити.
