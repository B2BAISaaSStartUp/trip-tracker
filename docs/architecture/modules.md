# Каталог модулів

Цей каталог описує сім бізнес-модулів сервера: призначення, публічні контракти, відповідального, стан, ендпоінти й тести. Він потрібен тим, хто шукає, де реалізовано певну функцію або що в ній ще не готово.

Станом на 01.12.2026.

## Зведення

Відповідальний — автор основної реалізації модуля. Кількість тестів — це кількість тестових методів (`[Fact]` і `[Theory]`) у коді, а не результат запуску.

| Модуль | Призначення | Відповідальний | Стан сервера | Тестових методів |
| --- | --- | --- | --- | --- |
| [Identity](#identity) | Облікові записи та вхід | Рудика М. М. | Працює; відновлення пароля немає | 110 |
| [Trips](#trips) | Подорожі та доступ до них | Дикий Д. М. | Реалізовано заплановані операції з подорожами | 85 |
| [Tracking](#tracking) | Точки маршруту | Хижняк А. С. | Працює: приймання точок, спрощення й статистика маршруту | 83 |
| [Markers](#markers) | Позначки на карті | Хижняк А. С. | Працює; схема створюється міграцією | 47 |
| [Photos](#photos) | Фото подорожі | Рудика М. М. | Працює з обмеженнями | 80 |
| [Profile](#profile) | Профіль користувача | Дикий Д. М. | Частково відносно FR-05 | 77 |
| [Administration](#administration) | Адміністрування | Дикий Д. М. | Сервер і розділ у веб-клієнті | 19 |

Доопрацювання надійності блокування облікових записів в Identity та модерації подорожей у Trips виконав Дикий Д. М. Спільне ядро сервера (початкові SharedKernel і код ASP.NET Core) — Коломієць М. О.

Крім тестів модулів, є [тести Api](../../tests/TripTracker.Api.Tests/) (141 тестовий метод): адаптери, контролери, хуки видалення, атрибути авторизації, відповіді про помилки, CORS, `/health` і застосування міграцій.

Коли клієнти не згадано, у них немає екранів для функцій модуля.

## Позначення в таблицях ендпоінтів

| Доступ | Значення |
| --- | --- |
| анонім | Токен не потрібен; доступ до даних подорожі все одно перевіряється |
| увійшов | Потрібен дійсний access-токен |
| ADMIN | Потрібен токен користувача з роллю `ADMIN` |

## Identity

Реєстрація, вхід за паролем і через Google, видача та оновлення токенів, блокування, пошук і підрахунок користувачів, зміна власного імені.

- **Код:** [Modules/Identity](../../src/server/TripTracker.Server/Modules/Identity/).
- **Публічні контракти:** `IAuthService`, `IUserManagement`, `IUserDirectory`, `IDisplayNameService`.
- **Клас реєстрації:** `IdentityModule`.
- **Схема БД:** `identity`.
- **Контролер:** [AuthController](../../src/server/TripTracker.Server/TripTracker.Api/Controllers/AuthController.cs).

| Метод і шлях | Доступ | Дія |
| --- | --- | --- |
| `POST /api/auth/register` | анонім | Реєстрація та вхід |
| `POST /api/auth/login` | анонім | Вхід за поштою та паролем |
| `POST /api/auth/google` | анонім | Вхід за Google ID-токеном |
| `POST /api/auth/refresh` | анонім | Обмін refresh-токена на нову пару токенів |
| `POST /api/auth/logout` | анонім | Відкликання переданого refresh-токена |
| `GET /api/auth/me` | увійшов | Поточний користувач |

**Стан і обмеження:**

- пароль: щонайменше 8 символів, одна літера (будь-якого регістру) й одна цифра 0-9;
- access-токен містить штамп безпеки облікового запису (`stamp`); блокування й розблокування змінюють штамп, тому токен, виданий до блокування, не діє й після розблокування. Токен без штампа (виданий до TT-21) відхиляється, клієнт оновлює його через refresh-токен;
- NUL у пошті та імені під час реєстрації дає 400;
- після 5 невдалих спроб входу обліковий запис тимчасово блокується на 15 хвилин;
- access-токен типово діє 60 хвилин, refresh-токен — 30 днів і замінюється під час кожного оновлення;
- вхід через Google працює лише з налаштованими `Identity:Google:ClientIds`; клієнти його не використовують;
- першого адміністратора можна створити під час запуску через `Identity:BootstrapAdmin:*`;
- відновлення пароля (FR-03) не реалізовано;
- веб-клієнт має реєстрацію, вхід і вихід, але під час виходу не викликає `POST /api/auth/logout` і не використовує refresh-токени;
- мобільний застосунок не має екрана входу.

**Тести:** [TripTracker.Identity.Tests](../../tests/TripTracker.Identity.Tests/) — `AuthServiceTests`, `BlockReliabilityTests`, `DisplayNameServiceTests`, `UserDirectoryTests`, `UserManagementTests`, `IdentityStoreDbContextTests`, `AccountCheckTests`, `TokenServiceTests`, `IdentityModuleTests`, `ModuleBoundaryTests`.

## Trips

Створення, перегляд, зміна, видалення та список подорожей; рівні доступу; посилання для перегляду; приховування модератором. Модуль також відповідає за перевірку доступу до подорожі.

- **Код:** [Modules/Trips](../../src/server/TripTracker.Server/Modules/Trips/).
- **Публічні контракти:** `ITripService`, `ITripAccess`, `ITripModeration`, `ITripModerationQuery`, `ITripDeletionHook`, `TripAccessRequest`, `TripAccessKind`.
- **Клас реєстрації:** `TripsModule`.
- **Схема БД:** `trips`.
- **Контролер:** [TripsController](../../src/server/TripTracker.Server/TripTracker.Api/Controllers/TripsController.cs).

| Метод і шлях | Доступ | Дія |
| --- | --- | --- |
| `POST /api/trips` | увійшов | Створити подорож |
| `GET /api/trips` | увійшов | Власні подорожі: пошук за назвою, сортування за датою початку, сторінки |
| `GET /api/trips/{id}` | увійшов | Власна або видима чужа подорож |
| `PUT /api/trips/{id}` | увійшов | Змінити подорож (власник) |
| `DELETE /api/trips/{id}` | увійшов | Видалити подорож разом із фото, маршрутом і позначками (власник) |
| `PUT /api/trips/{id}/access-level` | увійшов | Рівень доступу `Private`, `ByLink` або `Public` (власник) |
| `GET /api/trips/shared/{shareToken}` | анонім | Перегляд подорожі за посиланням |

**Стан і обмеження:**

- назва — до 200 символів, опис — до 4000; дата кінця не раніше дати початку;
- токен посилання бачить лише власник; зміна рівня доступу не змінює токен;
- приховати можна лише публічну подорож; вона лишається прихованою, навіть якщо власник потім змінить рівень доступу;
- підтвердження перед видаленням має забезпечувати клієнт, а екранів видалення в клієнтах немає;
- веб-клієнт показує лише першу сторінку списку (20 найновіших за датою початку), без пошуку та вибору сортування.

**Тести:** [TripTracker.Trips.Tests](../../tests/TripTracker.Trips.Tests/) — `TripServiceTests`, `TripAccessTests`, `TripListValidationTests`, `TripModerationTests`, `TripModerationQueryTests`, `TripTests`, `TripsDbContextTests`, `TripDeleteConflictTests`, `TripModerationConflictTests`, `TripOwnerChangeConflictTests`, `TripsModuleTests`, `ModuleBoundaryTests`.

## Tracking

Приймання пакетів GPS-точок без дублікатів і читання маршруту подорожі.

- **Код:** [Modules/Tracking](../../src/server/TripTracker.Server/Modules/Tracking/).
- **Публічні контракти:** `ITrackingService`, `ITrackingTripCleanup`.
- **Клас реєстрації:** `TrackingModule`.
- **Схема БД:** `tracking`.
- **Контролер:** [TripTrackController](../../src/server/TripTracker.Server/TripTracker.Api/Controllers/TripTrackController.cs).

| Метод і шлях | Доступ | Дія |
| --- | --- | --- |
| `POST /api/trips/{tripId}/track/points` | увійшов | Пакет від 1 до 500 точок (власник) |
| `GET /api/trips/{tripId}/track` | анонім | Точки маршруту за часом запису; з `?simplified=true` — спрощений маршрут |
| `GET /api/trips/{tripId}/track/summary` | анонім | `distanceKm`, `pointCount`, `startedAt`, `endedAt`, `movingSeconds` |
| `POST /api/trips/{tripId}/track/finish` | увійшов | Завершення запису: спрощення маршруту (власник) |

**Стан і обмеження:**

- повторно надіслана точка з тим самим `ClientPointId` у тій самій подорожі не зберігається вдруге. `Id` точки виводиться з подорожі й `ClientPointId`, тож одночасні надсилання тих самих точок вставляють їх в однаковому порядку й не блокують одне одного; після конфлікту 23505 чи взаємного блокування 40P01 репозиторій перевіряє ще раз (до трьох спроб);
- недійсні точки відхиляються поодинці: валідні точки пакета зберігаються, а відповідь перелічує відхилені (індекс, `ClientPointId`, код і причина);
- схему `tracking` створює міграція `InitialTracking`; колонка `IsInSimplifiedRoute` уже є, але поки завжди `false`;
- сервер не фільтрує точки за точністю;
- `track/finish` спрощує маршрут алгоритмом Дугласа–Пекера з допуском 50 м і позначає точки, що лишилися (`IsInSimplifiedRoute`). Повторний виклик перераховує маршрут з усіх точок, тож точки, що прийшли пізніше, потрапляють у нього після наступного `finish`;
- `?simplified=true` повертає маршрут на момент останнього `finish`; якщо `finish` ще не викликали, повертається весь маршрут;
- `track/summary` рахує довжину через усі збережені точки (без спрощення), тому шум GPS трохи її збільшує. `movingSeconds` — час у русі без перерв: проміжок між сусідніми точками рахується, якщо він не довший за 10 хв або середня швидкість на ньому щонайменше 1 км/год. Тож ніч між двома записами не рахується, а поїздка в метро без GPS рахується; зникнення мережі не впливає, бо точки зберігають час запису;
- відстані рахуються на кулі радіусом 6371 км, спрощення — у плоскій проєкції навколо середньої широти маршруту, що достатньо точно для маршруту подорожі;
- запиту маршрутів усіх подорожей користувача немає;
- окремих операцій для ручної зміни порядку чи видалення точок немає;
- мобільний застосунок записує маршрут між Start і Stop через Foreground Service: точка не рідше ніж кожні 50 м, похибка до 150 м, буфер SQLite, синхронізація кожні 5 хв і після Stop, потім `track/finish`; карта показує спрощений маршрут, довжину й тривалість запису з `track/summary`;
- мобільний Sync завжди надсилає 500 найстаріших точок подорожі й після відповіді прибирає з буфера весь пакет, зокрема відхилені точки, а кількість відхилених показує в повідомленні. Точку, відхилену через час запису більш ніж на 5 хвилин попереду часу сервера, застосунок теж прибирає, хоча пізніше сервер прийняв би її.

**Тести:** [TripTracker.Tracking.Tests](../../tests/TripTracker.Tracking.Tests/) — `TrackingServiceTests`, `RouteFinishTests`, `RouteGeometryTests`, `TrackPointTests`, `TrackingDbContextTests`, `TrackingMigrationsTests`, `TrackingModuleTests`, `ModuleBoundaryTests`.

## Markers

Створення, зміна, видалення та список позначок подорожі.

- **Код:** [Modules/Markers](../../src/server/TripTracker.Server/Modules/Markers/).
- **Публічні контракти:** `IMarkerService`, `IMarkerTripCleanup`, `IMarkerDeletionHook`.
- **Клас реєстрації:** `MarkersModule`.
- **Схема БД:** `markers`.
- **Контролер:** [TripMarkersController](../../src/server/TripTracker.Server/TripTracker.Api/Controllers/TripMarkersController.cs).

| Метод і шлях | Доступ | Дія |
| --- | --- | --- |
| `GET /api/trips/{tripId}/markers` | анонім | Позначки подорожі |
| `POST /api/trips/{tripId}/markers` | увійшов | Створити позначку (власник) |
| `PUT /api/trips/{tripId}/markers/{markerId}` | увійшов | Змінити дані й координати (власник) |
| `DELETE /api/trips/{tripId}/markers/{markerId}` | увійшов | Видалити позначку (власник) |

**Стан і обмеження:**

- назва — до 200 символів, опис — до 2000;
- дата відвідування необов'язкова: `visitDate` у форматі `yyyy-MM-dd` або `null`; у `PUT` відсутня дата очищує поле;
- категорії за FR-14 передаються рядком: `Lodging` (житло), `Food` (їжа), `Landmark` (пам'ятка), `Nature` (природа), `Other` (інше). Інша назва, зокрема `Transport`, відхиляється з 400;
- символ NUL у назві чи описі відхиляється з 400 (PostgreSQL не зберігає його в тексті);
- схему `markers` створює міграція `InitialMarkers` (`MarkersDatabaseMigrator`), історія міграцій — у `markers.__ef_migrations_history`;
- після видалення позначки її фото лишаються в галереї подорожі без прив'язки;
- мобільний застосунок лише показує позначки.

**Тести:** [TripTracker.Markers.Tests](../../tests/TripTracker.Markers.Tests/) — `MarkerServiceTests`, `MarkerContractTests`, `MarkerTests`, `MarkersDbContextTests`, `MarkersMigrationsTests`, `MarkersModuleTests`, `ModuleBoundaryTests`.

## Photos

Завантаження, список, отримання, прив'язка до позначки та видалення фото; мініатюри; обробка EXIF; підрахунок обсягу сховища.

- **Код:** [Modules/Photos](../../src/server/TripTracker.Server/Modules/Photos/).
- **Публічні контракти:** `IPhotoService`, `IPhotoTripCleanup`, `IPhotoStorageUsage`, `IMarkerCheck`, `PhotoUploadRequest`, `PhotoContent`, `PhotoVariant`, `PhotoLimits`.
- **Клас реєстрації:** `PhotosModule`.
- **Схема БД:** `photos`; файли — в S3-сумісному сховищі.
- **Контролер:** [TripPhotosController](../../src/server/TripTracker.Server/TripTracker.Api/Controllers/TripPhotosController.cs).

| Метод і шлях | Доступ | Дія |
| --- | --- | --- |
| `POST /api/trips/{tripId}/photos` | увійшов | Завантажити фото (власник) |
| `GET /api/trips/{tripId}/photos` | анонім | Список фото, за потреби — однієї позначки |
| `GET /api/trips/{tripId}/photos/{photoId}/file` | анонім | Оригінал або копія без EXIF |
| `GET /api/trips/{tripId}/photos/{photoId}/thumbnail` | анонім | Мініатюра |
| `PUT /api/trips/{tripId}/photos/{photoId}/marker` | увійшов | Прив'язати фото до позначки або відв'язати |
| `DELETE /api/trips/{tripId}/photos/{photoId}` | увійшов | Видалити фото |

**Стан і обмеження:**

- формати JPEG, PNG і HEIC, файл до 15 МБ, до 20 фото на позначку, до 2 ГБ на користувача;
- автор завантаження отримує оригінал і координати з EXIF; інші отримують копію без EXIF, а координат у списку не бачать;
- для HEIC немає мініатюри та читання EXIF; оригінал HEIC отримує лише автор;
- координати з EXIF зберігаються, але пропозиції прив'язати фото до найближчої позначки (FR-17) немає;
- позначка, до якої прив'язують фото, має існувати в тій самій подорожі: інакше 400 `photo.marker.invalid`, однаково для невідомої позначки й позначки іншої подорожі. Перевірку виконує інтерфейс `IMarkerCheck`, який Photos оголошує, а проєкт Api реалізує адаптером `MarkersMarkerCheck` через `IMarkerService`. Відв'язування (`null`) і лишення фото на тій самій позначці перевірки не потребують.

**Тести:** [TripTracker.Photos.Tests](../../tests/TripTracker.Photos.Tests/) — `PhotoUploadTests`, `PhotoReadTests`, `PhotoChangeTests`, `PhotoStorageUsageTests`, `ImageFormatDetectorTests`, `ImageSharpProcessorTests`, `PhotosDbContextTests`, `PhotosModuleTests`, `ModuleBoundaryTests`.

## Profile

Перегляд і зміна імені та опису профілю, аватар, статистика.

- **Код:** [Modules/Profile](../../src/server/TripTracker.Server/Modules/Profile/).
- **Публічні контракти:** `IProfileService`, `IProfileAccount`, `ITripCountSource`, `ITravelStatisticsSource`, `TravelStatistics`, `AvatarUploadRequest`, `AvatarContent`, `AvatarLimits`.
- **Клас реєстрації:** `ProfileModule`.
- **Схема БД:** `profile`.
- **Контролер:** [ProfileController](../../src/server/TripTracker.Server/TripTracker.Api/Controllers/ProfileController.cs).

| Метод і шлях | Доступ | Дія |
| --- | --- | --- |
| `GET /api/profile` | увійшов | Власний профіль |
| `PUT /api/profile` | увійшов | Змінити ім'я та опис |
| `PUT /api/profile/avatar` | увійшов | Завантажити аватар |
| `GET /api/profile/avatar` | увійшов | Отримати власний аватар |
| `DELETE /api/profile/avatar` | увійшов | Видалити аватар |
| `GET /api/profile/statistics` | увійшов | Статистика |

**Стан і обмеження (FR-05 виконано частково):**

- доступні ім'я, опис до 500 символів, аватар (JPEG або PNG до 2 МБ) і кількість подорожей;
- кількість країн і кілометрів повертається як `null`: типове джерело статистики не має цих даних;
- користувач бачить лише власний профіль;
- аватар зберігається без видалення EXIF;
- ім'я та опис зберігаються окремо: якщо опис не збережеться, нове ім'я залишиться;
- клієнти не мають екранів профілю.

**Тести:** [TripTracker.Profile.Tests](../../tests/TripTracker.Profile.Tests/) — `ProfileServiceTests`, `ProfileAvatarTests`, `ProfileStatisticsTests`, `ValidatorTests`, `UserProfileTests`, `AvatarTests`, `ProfileDbContextTests`, `ProfileModuleTests`, `ModuleBoundaryTests`.

## Administration

Список, блокування й розблокування користувачів; список, приховування та відновлення подорожей; статистика системи. Власних таблиць модуль не має: він працює через `IUserDirectory` і `IUserManagement` (Identity), `ITripModerationQuery` і `ITripModeration` (Trips) та власний `IStorageStatisticsSource`.

- **Код:** [Modules/Administration](../../src/server/TripTracker.Server/Modules/Administration/).
- **Публічні контракти:** `IAdminService`, `IStorageStatisticsSource`.
- **Клас реєстрації:** `AdministrationModule`.
- **Контролер:** [AdminController](../../src/server/TripTracker.Server/TripTracker.Api/Controllers/AdminController.cs).

| Метод і шлях | Доступ | Дія |
| --- | --- | --- |
| `GET /api/admin/users` | ADMIN | Користувачі з пошуком за поштою та іменем |
| `PUT /api/admin/users/{userId}/block` | ADMIN | Заблокувати користувача |
| `DELETE /api/admin/users/{userId}/block` | ADMIN | Розблокувати користувача |
| `GET /api/admin/trips` | ADMIN | Публічні та приховані подорожі |
| `PUT /api/admin/trips/{tripId}/hidden` | ADMIN | Приховати публічну подорож |
| `DELETE /api/admin/trips/{tripId}/hidden` | ADMIN | Відновити приховану подорож |
| `GET /api/admin/statistics` | ADMIN | Кількість користувачів і подорожей, обсяг оригіналів фото |

**Стан і обмеження:**

- скарг на подорожі немає: адміністратор приховує публічні подорожі з власної ініціативи;
- заблокувати обліковий запис адміністратора не можна;
- розділ у веб-клієнті (`/admin`) відкривається лише ролі Admin, але роль і обліковий запис перевіряє сервер; власник подорожі там показаний лише скороченим ідентифікатором, бо список не містить імені власника.

**Тести:** [TripTracker.Administration.Tests](../../tests/TripTracker.Administration.Tests/) — `AdminUserTests`, `AdminTripTests`, `AdminStatisticsTests`, `AdministrationModuleTests`, `ModuleBoundaryTests`.
