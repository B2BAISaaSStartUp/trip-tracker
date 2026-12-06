# Трасування вимог

Документ пов'язує вимоги з модулями, ендпоінтами, тестами та станом реалізації. Він призначений для викладача та команди, щоб бачити, що готово, а чого бракує.

Станом на 01.12.2026.

> **Важливо.** Стани визначено за кодом, а не за запуском на реальних даних. Міграції EF Core є в усіх модулях із даними; API застосовує їх під час запуску (`Database:MigrateOnStartup`).

## Як визначено стан

| Позначка | Значення |
| --- | --- |
| виконано | Частину вимоги для цього компонента реалізовано в коді |
| частково | Реалізовано лише частину |
| не розпочато | Реалізації немає |
| — | Вимога не потребує цього компонента |

**Загальний стан «виконано»** означає, що вимога працює в кожному клієнті, якому вона потрібна. Наявності лише ендпоінта для цього недостатньо.

Потрібні клієнти визначено так: за лабораторною роботою № 1 запис за GPS і редагування даних виконуються в мобільному застосунку, а веб-клієнт у MVP призначений для перегляду. Тому веб потрібен для перегляду, облікових записів (FR-01, FR-02), адмін-панелі (FR-21) і там, де вимога прямо його називає. Для FR-22 мобільний застосунок потрібен як джерело синхронізованих даних.

## Зведені показники

У таблиці наведено кількість FR із 22. «Потрібні» — це FR, для яких потрібен цей компонент, тобто всі, крім позначених «—». Рядок «Загалом» показує, чи працює вимога в усіх потрібних їй клієнтах.

| Область | Потрібні | Виконано | Частково | Не розпочато | Не потрібні (—) |
| --- | --- | --- | --- | --- | --- |
| Сервер | 21 | 16 | 2 | 3 | 1 |
| Веб-клієнт | 12 | 4 | 5 | 3 | 10 |
| Мобільний застосунок | 21 | 6 | 4 | 11 | 1 |
| **Загалом** | 22 | 7 | 12 | 3 | 0 |

Серверна частина випереджає клієнти: сервер виконує свою частину 16 із 21 потрібних йому FR, веб-клієнт — 4 із 12, мобільний застосунок — 6 із 21. Повністю, тобто в усіх потрібних клієнтах, виконано 7 FR із 22, хоча для багатьох інших серверна частина вже є.

Ці показники рахують вимоги, а не обсяг роботи: FR різні за складністю. «Виконано» для сервера означає, що його частину реалізовано в коді; це не підтверджує роботу з реальною базою даних і не виключає обмежень, наведених у примітках нижче та в розділі «[Чого тести не покривають](#чого-тести-не-покривають)».

## Стан функціональних вимог

| ID | Вимога | Сервер | Веб | Мобільний | Загалом | Примітка |
| --- | --- | --- | --- | --- | --- | --- |
| FR-01 | Реєстрація | виконано | виконано | не розпочато | частково | Правило пароля: літера й цифра |
| FR-02 | Вхід і вихід | виконано | виконано | не розпочато | частково | Вихід у вебі видаляє локальний токен, але не викликає серверний вихід |
| FR-03 | Відновлення пароля | не розпочато | не розпочато | не розпочато | не розпочато | |
| FR-04 | Вхід через Google | виконано | не розпочато | не розпочато | частково | Потрібні `Identity:Google:ClientIds`; вхід зі справжнім Google не перевірено |
| FR-05 | Профіль | частково | — | не розпочато | частково | Є ім'я, опис, аватар і кількість подорожей; країн і кілометрів немає |
| FR-06 | Створення подорожі | виконано | — | виконано | виконано | У застосунку спільна форма створення та зміни. Зі справжнім сервером і на пристрої не перевірено |
| FR-07 | Редагування й видалення | виконано | — | виконано | виконано | Видалення в застосунку питає підтвердження; подорож, маршрут якої записується, видалити не можна. Зі справжнім сервером і на пристрої не перевірено |
| FR-08 | Список подорожей | виконано | частково | частково | частково | Веб: 20 найновіших без пошуку й сортування. Мобільний: до 100 найновіших без пошуку й сортування, типово демо-дані, без входу |
| FR-09 | Інтерактивна карта | — | частково | частково | частково | Мобільний: карта OpenStreetMap із жестами. Веб: карта OpenStreetMap (Leaflet) на сторінці подорожі зі спрощеним маршрутом і позначками; вибране фото переносить карту до свого місця (FR-18). Супутникового шару немає в обох клієнтах. Карту веб-клієнта в браузері, завантаження Leaflet і ширину 360–1920 px не перевірено |
| FR-10 | Ручна побудова маршруту | не розпочато | — | не розпочато | не розпочато | Record point записує поточну позицію, а не точку, вибрану на карті |
| FR-11 | Запис маршруту за GPS | виконано | — | виконано | виконано | Start/Stop, фоновий запис через Foreground Service (`geolocator`), точка не рідше ніж кожні 50 м, відкидання похибки понад 150 м, синхронізація кожні 5 хв і після Stop, потім `track/finish` (спрощення 50 м). Зі справжнім сервером і на пристрої не перевірено |
| FR-12 | Статистика маршруту | виконано | виконано | виконано | виконано | Сервер: `track/summary` повертає `distanceKm`, `pointCount`, `startedAt`, `endedAt`, `movingSeconds`. Застосунок показує довжину й час у русі (без перерв) з `track/summary` на карті й у деталях подорожі, а також тривалість подорожі в днях за її датами. Веб на сторінці подорожі показує довжину, кількість точок, час у русі та тривалість у днях за датами; із запущеним сервером у браузері це не перевірено |
| FR-13 | Загальна карта | не розпочато | не розпочато | не розпочато | не розпочато | |
| FR-14 | Створення позначки | виконано | — | не розпочато | частково | Застосунок лише показує позначки (категорії й дата відвідування вже читаються з API) |
| FR-15 | Редагування позначки | виконано | — | не розпочато | частково | |
| FR-16 | Фото до позначки | виконано | — | виконано | виконано | Позначка має бути в тій самій подорожі. Застосунок: галерея й камера у формі нової позначки, у деталях позначки й для самої подорожі; перевірка формату, 15 МБ і 20 фото на позначку ще до надсилання |
| FR-17 | Автоматичне розміщення фото | частково | — | не розпочато | частково | Координати читаються з EXIF JPEG і PNG; пропозиції позначки немає |
| FR-18 | Галерея подорожі | виконано | частково | частково | частково | Координати фото бачить лише автор; інші мають прив'язку до позначки. Застосунок показує галерею й фото на весь екран, але не місце фото на карті. Веб: на сторінках `/trips/{id}` і `/shared/{token}` є сітка мініатюр (до 24 фото, мініатюра до 512 КБ, не більше 4 запитів одночасно); клік по мініатюрі показує місце фото на карті: за координатами фото (їх має лише автор; на карті з'являється тимчасова позначка), інакше за позначкою фото, інакше «Location unknown». Для HEIC мініатюри немає («Preview unavailable»), місце показати можна. Немає перегляду фото на весь екран і оригіналу; понад 24 фото не показуються (сторінка про це повідомляє). Фото зі справжнім сервером, `showPlace` у Leaflet у браузері, ширину 360–1920 px і `aria-live` зі зчитувачем екрана не перевірено |
| FR-19 | Рівні доступу | виконано | — | виконано | виконано | У застосунку зміна рівня й «Copy link» для By link; скопійоване посилання веде на сторінку гостя у вебі (`/shared/{token}`), збіг перевірено лише за кодом. Зі справжнім сервером і на пристрої не перевірено |
| FR-20 | Перегляд за посиланням | виконано | частково | не розпочато | частково | Веб: сторінка гостя `/shared/{token}` без входу показує дані подорожі, довжину й тривалість, маршрут і позначки на карті, список позначок та мініатюри фото; запити гостя йдуть без заголовка `Authorization`, із `shareToken` у параметрах запиту. Координат фото сервер гостю не віддає, тому місце фото показується лише через позначку, а фото без позначки — «Location unknown». Для HEIC мініатюри немає («Preview unavailable»). Показано до 24 фото, перегляду фото на весь екран немає. Доступ без входу в браузері, фото й сторінку із запущеним сервером не перевірено. Сервер: фото HEIC гість не отримує — оригінал лише для автора, мініатюри немає |
| FR-21 | Адмін-панель | виконано | виконано | — | виконано | Скарг немає. Веб: розділ `/admin` лише для ролі Admin — статистика, користувачі з блокуванням і розблокуванням, публічні й приховані подорожі з приховуванням і відновленням; власник подорожі показаний лише скороченим ідентифікатором. Перевірка ролі у вебі — лише зручність: роль і обліковий запис перевіряє сервер. Із запущеним сервером, справжнім адміністратором і в браузері (ширина 360–1920 px) не перевірено |
| FR-22 | Веб-доступ | виконано | частково | частково | частково | Веб показує список подорожей і сторінку подорожі (дані, довжина й тривалість, маршрут і позначки на карті, список позначок, мініатюри фото з показом місця на карті); частково, бо список має лише 20 подорожей, а фото — лише мініатюри без перегляду на весь екран. Карту й фото веб-клієнта в браузері та зі справжнім сервером не перевірено. У застосунку без входу синхронізувати дані користувача не можна |

Загалом не розпочато FR-03, FR-10 та FR-13.

## Реалізація та тести

Шляхи ендпоінтів наведено без параметрів запиту. Назви тестів — це класи в [тестах сервера](../../tests/), [тестах веб-клієнта](../../src/web/TripTracker.Web.Tests/) та файли в [тестах мобільного застосунку](../../src/mobile/trip_tracker_app/test/). Наявність класу означає, що він перевіряє частину вимоги, а не всю її.

| ID | Модулі | Ендпоінти | Тести |
| --- | --- | --- | --- |
| FR-01 | Identity | `POST /api/auth/register` | `AuthServiceTests`, `ApiClientTests`, `RegisterPageTests`, `AuthControllerTests` |
| FR-02 | Identity | `POST /api/auth/login`, `POST /api/auth/refresh`, `POST /api/auth/logout`, `GET /api/auth/me` | `AuthServiceTests`, `TokenServiceTests`, `AccountCheckTests`, `LoginPageTests`, `JwtAuthenticationStateProviderTests`, `BearerTokenHandlerTests`, `AuthControllerTests` |
| FR-03 | — | — | — |
| FR-04 | Identity | `POST /api/auth/google` | `AuthServiceTests` (із підробленим перевіряльником токенів), `AuthControllerTests` |
| FR-05 | Profile, Identity, Trips | `GET`, `PUT /api/profile`; `GET`, `PUT`, `DELETE /api/profile/avatar`; `GET /api/profile/statistics` | `ProfileServiceTests`, `ProfileAvatarTests`, `ProfileStatisticsTests`, `ValidatorTests`, `UserProfileTests`, `AvatarTests`, `ProfileDbContextTests`, `ProfileControllerTests`, `DisplayNameServiceTests`, `IdentityProfileAccountTests`, `TripsTripCountSourceTests` |
| FR-06 | Trips | `POST /api/trips` | `TripServiceTests`, `TripTests`, `TripsControllerTests` |
| FR-07 | Trips, Photos, Tracking, Markers | `PUT /api/trips/{id}`, `DELETE /api/trips/{id}` | `TripServiceTests`, `TripDeleteConflictTests`, `TripOwnerChangeConflictTests`, `PhotoChangeTests`, `TrackingServiceTests`, `MarkerServiceTests`, `TripsControllerTests`, `TripDeletionHookTests` |
| FR-08 | Trips | `GET /api/trips` | `TripServiceTests`, `TripListValidationTests`, `TripsDbContextTests`, `TripsPageTests`, `ApiClientTests`, `trips_screen_test.dart`, `http_api_client_test.dart`, `TripsControllerTests` |
| FR-09 | клієнти | — | `TripDetailsPageTests`, `TripMapTests`, `LeafletMapRendererTests` (без виконання JavaScript) |
| FR-10 | — | — | — |
| FR-11 | Tracking | `POST /api/trips/{tripId}/track/points`, `POST /api/trips/{tripId}/track/finish` | `TrackingServiceTests`, `RouteFinishTests`, `RouteGeometryTests`, `TrackPointTests`, `TrackingDbContextTests`, `TrackingMigrationsTests`, `track_point_buffer_test.dart`, `track_point_filter_test.dart`, `track_recorder_test.dart`, `http_api_client_test.dart`, `TripTrackControllerTests` |
| FR-12 | Tracking, клієнти | `GET /api/trips/{tripId}/track/summary` | `RouteFinishTests`, `RouteGeometryTests`, `http_api_client_test.dart`, `route_summary_test.dart`, `trip_details_screen_test.dart`, `TripDetailsPageTests`, `ApiClientTripDetailsTests`, `DisplayTextTests`, `TripTrackControllerTests` |
| FR-13 | — | — | — |
| FR-14 | Markers | `POST /api/trips/{tripId}/markers` | `MarkerServiceTests`, `MarkerContractTests`, `MarkerTests`, `MarkersDbContextTests`, `MarkersMigrationsTests`, `TripMarkersControllerTests` |
| FR-15 | Markers, Photos | `PUT`, `DELETE /api/trips/{tripId}/markers/{markerId}` | `MarkerServiceTests`, `MarkerTests`, `TripMarkersControllerTests`, `PhotoMarkerDeletionHookTests` |
| FR-16 | Photos | `POST /api/trips/{tripId}/photos`, `PUT /api/trips/{tripId}/photos/{photoId}/marker`, `DELETE /api/trips/{tripId}/photos/{photoId}` | `PhotoUploadTests`, `PhotoChangeTests`, `MarkersMarkerCheckTests`, `ImageFormatDetectorTests`, `PhotosDbContextTests`, `TripPhotosControllerTests`, `photo_selection_test.dart`, `http_photos_test.dart`, `marker_photos_section_test.dart`, `marker_form_photos_test.dart` |
| FR-17 | Photos | `POST /api/trips/{tripId}/photos` | `PhotoUploadTests`, `ImageSharpProcessorTests` |
| FR-18 | Photos, клієнти | `GET /api/trips/{tripId}/photos`, `GET …/photos/{photoId}/file`, `GET …/photos/{photoId}/thumbnail` | `PhotoReadTests`, `ImageSharpProcessorTests`, `TripPhotosControllerTests`, `ApiClientPhotoTests`, `ApiClientSharedPhotoTests`, `PhotoGalleryTests`, `TripPhotosTests`, `PhotoPlacesTests`, `PhotoRequestsOnThePageTests`, `TripOverviewTests`, `TripMapTests`, `LeafletMapRendererTests`, `TripDetailsPageTests`, `SharedTripPageTests` |
| FR-19 | Trips | `PUT /api/trips/{id}/access-level` | `TripServiceTests`, `TripAccessTests`, `TripTests`, `TripsControllerTests` |
| FR-20 | Trips, Tracking, Markers, Photos | `GET /api/trips/shared/{shareToken}`, `GET /api/trips/{tripId}/track`, `GET /api/trips/{tripId}/track/summary`, `GET /api/trips/{tripId}/markers`, `GET /api/trips/{tripId}/photos` та мініатюри й файли фото | `TripAccessTests`, `TripServiceTests`, `TrackingServiceTests`, `MarkerServiceTests`, `PhotoReadTests`, `SharedTripPageTests`, `SharedTripRoutingTests`, `ApiClientSharedTripTests`, `ApiClientSharedPhotoTests`, `PhotoGalleryTests`, `PhotoRequestsOnThePageTests`, `ReferrerPolicyTests`, `TripsControllerTests`, `TripTrackControllerTests`, `TripMarkersControllerTests`, `TripPhotosControllerTests`, `EndpointAuthorizationTests` |
| FR-21 | Administration, Identity, Trips, Photos, клієнти | `GET /api/admin/users`; `PUT`, `DELETE /api/admin/users/{userId}/block`; `GET /api/admin/trips`; `PUT`, `DELETE /api/admin/trips/{tripId}/hidden`; `GET /api/admin/statistics` | `AdminUserTests`, `AdminTripTests`, `AdminStatisticsTests`, `AdminControllerTests`, `UserDirectoryTests`, `UserManagementTests`, `BlockReliabilityTests`, `TripModerationTests`, `TripModerationQueryTests`, `TripModerationConflictTests`, `PhotoStorageUsageTests`, `PhotosStorageStatisticsSourceTests`, `ApiClientAdminTests`, `AdminUsersPageTests`, `AdminTripsPageTests`, `AdminOverviewPageTests`, `AdminRoutingTests`, `NavMenuTests`, `AdminMessagesTests`, `DisplayTextTests` |
| FR-22 | Identity, Trips, Tracking, Markers, Photos | вхід і ендпоінти читання з FR-08, FR-18 та FR-20 | `LoginPageTests`, `TripsPageTests`, `ApiClientTests`, `BearerTokenHandlerTests`, `JwtAuthenticationStateProviderTests`, `JwtReaderTests`, `TripDetailsPageTests`, `ApiClientTripDetailsTests`, `ApiClientPhotoTests`, `PhotoGalleryTests`, `TripPhotosTests` |

### Чого тести не покривають

- контролери Auth, Trips, фото, маршруту та позначок і хуки видалення перевірено з підробками модулів: разом зі справжніми сервісами, базою та сховищем їх не перевірено;
- складання застосунку в `Program.cs` тестами не покрите;
- наскрізних тестів із запущеним API, PostgreSQL чи сховищем немає;
- сторінка реєстрації не має тестів;
- фото веб-клієнта перевірено лише з підробленим клієнтом API, підробленим сервером на рівні `HttpClient` і підробленою картою: код `showPlace` і `clearPlace` у `tripMap.js` тести не виконують, справжніх відповідей `/photos` і `/thumbnail` вони не бачать.

## Нефункціональні вимоги

Тут наведено вимоги, які вже можна простежити в коді. Решту ще не перевіряли; спосіб перевірки кожної описано в [переліку нефункціональних вимог](non-functional.md).

| ID | Стан | Де реалізовано | Тести | Чого бракує |
| --- | --- | --- | --- | --- |
| NFR-08 | частково | Унікальний індекс і повтор у Tracking; буфер SQLite в застосунку; під час запису синхронізація кожні 5 хв, а точки без мережі лишаються в буфері | `TrackingServiceTests`, `TrackingDbContextTests`, `track_point_buffer_test.dart`, `track_recorder_test.dart` | Надсилання одразу після відновлення мережі (зараз — з наступною синхронізацією або кнопкою Sync); перевірка на пристрої та з PostgreSQL |
| NFR-09 | частково | [Політика CORS](../../src/server/TripTracker.Server/TripTracker.Api/Cors/WebClientCors.cs), перенаправлення на HTTPS | `WebClientCorsTests` | Перевірка TLS на розгортанні. Політика приймає й HTTP-джерела в будь-якому середовищі, тому в production треба вказувати лише HTTPS |
| NFR-10 | виконано | ASP.NET Core Identity | `AuthServiceTests` (пароль не зберігається) | — |
| NFR-11 | виконано | `Identity:Jwt:AccessTokenMinutes`, типово 60; `[Authorize]` на захищених діях | `TokenServiceTests`, `AccountCheckTests` | Допустиме відхилення годинника 30 с; термін змінюється налаштуванням |
| NFR-12 | частково | Перевірка доступу в Trips; видалення EXIF у Photos | `TripAccessTests`, `PhotoReadTests`, `ImageSharpProcessorTests` | Пропозиція видалити геодані під час завантаження. Аватари зберігають EXIF, але доступні лише власнику |
| NFR-15 | виконано (за кодом) | Тексти клієнтів і повідомлення API | `TripsPageTests` (англійські дати) | Окремої перевірки всіх текстів немає |
| NFR-17 | частково | `minSdk = 26` | — | Запуск на Android 8.0 |
| NFR-19 | виконано | Модульні тести всіх модулів; поріг у CI: [check_coverage.py](../../.github/scripts/check_coverage.py), [coverage.runsettings](../../tests/coverage.runsettings); [вимірювання](../testing/test-plan.md#поріг-покриття) — 88,6% рядків серверного коду без міграцій | усі серверні тестові проєкти | — |
