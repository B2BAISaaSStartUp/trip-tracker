# Огляд архітектури

Цей документ описує стиль архітектури TripTracker, будову модулів, правила залежностей, шлях запиту через сервер і спільні угоди щодо відповідей та помилок. Він призначений для викладача та нових розробників.

Станом на 01.12.2026.

## Стиль: модульний моноліт

Сервер — це один застосунок ASP.NET Core (`net9.0`), який розгортається як одне ціле. Код поділено на сім бізнес-модулів: Identity, Trips, Tracking, Markers, Photos, Profile та Administration. Кожен модуль є окремим проєктом із власними публічними контрактами.

Клієнти — окремі застосунки, що звертаються до сервера лише через REST API:

- [веб-клієнт](../../src/web/TripTracker.Web/) на Blazor WebAssembly з MudBlazor;
- [мобільний застосунок](../../src/mobile/trip_tracker_app/) на Flutter для Android 8.0+.

Склад системи показано на [діаграмі компонентів](diagrams/README.md#діаграма-1-компоненти-системи), можливості кожного модуля — у [каталозі модулів](modules.md), а причини й наслідки ключових рішень — у [записах ADR](adr/README.md).

## Серверні проєкти

| Проєкт | Призначення |
| --- | --- |
| [TripTracker.Api](../../src/server/TripTracker.Server/TripTracker.Api/) | Єдина точка входу: конвеєр запитів, контролери, CORS, адаптери й хуки між модулями, реєстрація модулів |
| [TripTracker.Framework](../../src/server/TripTracker.Server/TripTracker.Framework/) | Спільний код ASP.NET Core: базовий контролер, перетворення результатів на HTTP-відповіді, обробка винятків, поточний користувач |
| [TripTracker.SharedKernel](../../src/server/TripTracker.Server/TripTracker.SharedKernel/) | DTO та базові типи (`Error`, `Envelope`, `PagedList`), спільні для сервера й веб-клієнта; не залежить від ASP.NET Core |
| [Modules](../../src/server/TripTracker.Server/Modules/) | Сім бізнес-модулів |
| [TripTracker.DataAccess](../../src/server/TripTracker.Server/TripTracker.DataAccess/) | Порожній проєкт: спільний доступ до даних не реалізовано, і жоден проєкт на нього не посилається |

Частина просторів імен коду з `TripTracker.Framework` і `TripTracker.SharedKernel` має вигляд `TripTracker.SharedKernel.TripTracker.*`. Тому назва простору імен не завжди збігається з назвою проєкту.

## Будова модуля

Шари модуля — це папки всередині одного проєкту.

| Шар | Видимість | Вміст |
| --- | --- | --- |
| `Contracts` | `public` | Інтерфейси модуля та невеликі типи, які вони використовують |
| `Domain` | `internal` | Сутності з перевіркою даних, помилки, бізнес-правила без доступу до БД |
| `Application` | `internal` | Реалізації інтерфейсів, залежні від абстракцій |
| `Persistence` | `internal` | Контекст БД модуля, налаштування таблиць, внутрішній репозиторій |
| Клас реєстрації | `public` | Метод `Add<Назва>Module`, який реєструє класи модуля в DI |

Окремі модулі мають додаткові внутрішні папки: `Security` в Identity, `Imaging` і `Storage` у Photos. Administration не має власних даних, тому складається лише з `Contracts`, `Application` і класу реєстрації.

Назовні видно лише контракти та клас реєстрації. DTO запитів і відповідей розміщено в SharedKernel. Кожен модуль має [тести меж](../../tests/), які через reflection перевіряють посилання на інші збірки та перелік публічних типів.

## Правила залежностей

| Проєкт | Посилається на проєкти |
| --- | --- |
| SharedKernel | ні на які |
| Framework | SharedKernel |
| Модулі, крім Administration | SharedKernel |
| Administration | SharedKernel, Identity, Trips (використовує лише їхні контракти) |
| Api | SharedKernel, Framework, усі сім модулів (використовує контракти та класи реєстрації) |
| Web | SharedKernel |
| DataAccess | ні на які |

Граф залежностей наведено на [діаграмі 2](diagrams/README.md#діаграма-2-залежності-проєктів).

### Зв'язок між модулями

Крім Administration, модулі не посилаються один на одного. Коли потрібні два модулі, зв'язок розміщується в Api.

| Тип зв'язку | Клас в Api | Інтерфейс, який реалізує клас | Що використовує |
| --- | --- | --- | --- |
| Адаптер | [IdentityProfileAccount](../../src/server/TripTracker.Server/TripTracker.Api/Adapters/IdentityProfileAccount.cs) | `IProfileAccount` (Profile) | `IAuthService`, `IDisplayNameService` (Identity) |
| Адаптер | [TripsTripCountSource](../../src/server/TripTracker.Server/TripTracker.Api/Adapters/TripsTripCountSource.cs) | `ITripCountSource` (Profile) | `ITripService` (Trips) |
| Адаптер | [PhotosStorageStatisticsSource](../../src/server/TripTracker.Server/TripTracker.Api/Adapters/PhotosStorageStatisticsSource.cs) | `IStorageStatisticsSource` (Administration) | `IPhotoStorageUsage` (Photos) |
| Хук | [PhotoTripDeletionHook](../../src/server/TripTracker.Server/TripTracker.Api/Hooks/PhotoTripDeletionHook.cs) | `ITripDeletionHook` (Trips) | `IPhotoTripCleanup` (Photos) |
| Хук | [TrackingTripDeletionHook](../../src/server/TripTracker.Server/TripTracker.Api/Hooks/TrackingTripDeletionHook.cs) | `ITripDeletionHook` (Trips) | `ITrackingTripCleanup` (Tracking) |
| Хук | [MarkersTripDeletionHook](../../src/server/TripTracker.Server/TripTracker.Api/Hooks/MarkersTripDeletionHook.cs) | `ITripDeletionHook` (Trips) | `IMarkerTripCleanup` (Markers) |
| Хук | [PhotoMarkerDeletionHook](../../src/server/TripTracker.Server/TripTracker.Api/Hooks/PhotoMarkerDeletionHook.cs) | `IMarkerDeletionHook` (Markers) | `IPhotoService` (Photos) |

## Шлях запиту

Конвеєр налаштовано в [Program.cs](../../src/server/TripTracker.Server/TripTracker.Api/Program.cs). Запит проходить такі кроки:

1. `ExceptionMiddleware` перехоплює необроблені винятки.
2. CORS дозволяє браузерні запити лише з налаштованих джерел (`Cors:AllowedOrigins`). Порожній список не дозволяє жодного.
3. Перенаправлення на HTTPS.
4. Автентифікація за JWT. Якщо токен дійсний, сервер додатково читає обліковий запис із бази Identity: запис має існувати, не бути заблокованим, мати ту саму роль і той самий штамп безпеки, що й у токені (штамп змінюється під час блокування й розблокування, тож токен, виданий до блокування, не оживає після розблокування).
5. Авторизація за атрибутами `[Authorize]` і `[AllowAnonymous]` кожної дії.
6. Контролер викликає інтерфейс модуля й повертає його результат.

У середовищі Development сервер також віддає опис OpenAPI за адресою `/openapi/v1.json`. Swagger UI та ендпоінта `/health` немає.

### Перевірка доступу до подорожі

Контролери маршруту, позначок і фото спочатку викликають `ITripAccess` модуля Trips і лише після дозволу звертаються до свого модуля. Самі модулі Tracking і Markers рівень доступу подорожі не перевіряють. Правила такі:

- власник може читати й змінювати свою подорож, навіть приховану;
- інші можуть лише читати: публічну подорож — без додаткових умов, подорож «за посиланням» — із правильним `shareToken`;
- приватну, приховану або недоступну без токена подорож сервер показує як неіснуючу (404);
- спроба змінити видиму чужу подорож дає 403.

Порядок викликів показано на [діаграмі 5](diagrams/README.md#діаграма-5-перевірка-доступу-до-подорожі).

## Відповіді та помилки

### Envelope

JSON-відповіді контролерів з даними або помилками загорнуто в [Envelope](../../src/server/TripTracker.Server/TripTracker.SharedKernel/TripTracker.SharedKernel/Envelope.cs) з такими полями:

| Поле | Значення |
| --- | --- |
| `result` | Дані успішної відповіді; для помилки — `null` |
| `errors` | Список помилок з полями `code`, `message`, `type`, `invalidField`; для успіху — `null` |
| `isError` | Ознака помилки |
| `timeGenerated` | Час формування відповіді |

Без Envelope повертаються:

- успішні операції без даних — `204 No Content` з порожнім тілом;
- файли: оригінал і мініатюра фото, аватар (помилки цих ендпоінтів повертаються в Envelope);
- відповіді самого ASP.NET Core, зокрема `401` і `403` від авторизації, `404` для невідомого маршруту та `415` для неправильного типу вмісту.

### Очікувані помилки

Очікувані відмови модулі повертають як значення (`Result<T, Error>` або `UnitResult<Error>` із CSharpFunctionalExtensions), а не як винятки. Винятки залишено для дефектів і неправильної конфігурації під час запуску. Коди помилок записано малими літерами через крапку, наприклад `trip.not.found`.

Відповідність типу помилки HTTP-коду задає [ErrorHttpStatusMapper](../../src/server/TripTracker.Server/TripTracker.Framework/EndpointResults/ErrorHttpStatusMapper.cs).

| Тип помилки | HTTP-код |
| --- | --- |
| `VALIDATION` | 400 |
| `UNAUTHORIZED` | 401 |
| `FORBIDDEN` | 403 |
| `NOT_FOUND` | 404 |
| `CONFLICT`, `ALREADY_EXISTS` | 409 |
| `TOO_MANY_REQUESTS` | 429 |
| `FAILURE`, `INTERNAL` | 500 |

Помилки розбору моделі запиту також повертаються в Envelope з кодом 400.

### Списки зі сторінками

Список подорожей, список користувачів і список подорожей для модерації повертають `PagedList`: `items`, `totalCount`, `page`, `pageSize`, `hasNextPage`, `hasPreviousPage`. Типовий розмір сторінки — 20, найбільший — 100.

## Дані

- Кожен модуль із даними має власний контекст EF Core та власну схему PostgreSQL: `identity`, `trips`, `tracking`, `markers`, `photos`, `profile`.
- Ідентифікатори сутностей інших модулів (наприклад, подорожі у фото) — звичайні стовпці без зовнішніх ключів.
- Сервіси Trips, Tracking, Markers, Photos і Profile працюють із даними через внутрішні репозиторії. Identity використовує `UserManager` з ASP.NET Core Identity та власні внутрішні сховища.
- Координати зберігаються як числа `double`. Типи PostGIS і NetTopologySuite код не використовує.
- Файли фото зберігаються в S3-сумісному сховищі (локально — MinIO), доступ до них — лише через API. Аватари зберігаються в схемі `profile`.

## Відомі обмеження

Наведені обмеження встановлено за кодом. Ті з них, що проявляються лише під час роботи з базою даних, окремо не відтворювалися.

| Обмеження | Наслідок |
| --- | --- |
| Trips і Tracking не мають міграцій EF Core | Нова база не має їхніх таблиць, тому ці ендпоінти не працюють, доки таблиці не створено |
| Немає `/health` і Swagger UI | Доступний лише опис OpenAPI в середовищі Development |
| Кожен запит із дійсним токеном перевіряє обліковий запис у базі Identity | Без цієї бази не працюють навіть анонімні ендпоінти, якщо запит містить токен |
| Розблокування відкликає refresh-токени, але не вже видані access-токени | Старий access-токен після розблокування знову приймається, доки не мине його термін дії |
| Photos не перевіряє ідентифікатор позначки під час завантаження та призначення фото | Фото можна прив'язати до неіснуючої позначки або позначки іншої подорожі |
| Хуки видалення подорожі не мають спільної транзакції | Якщо видалення перерветься, частина даних уже може бути видалена |
| Одночасні запити на видалення подорожі з маршрутом, позначками або фото | Конфлікт запису в модулі не обробляється, тому один із запитів може отримати 500 |
| Символ NUL не відхиляється в частині полів: пошта й ім'я під час реєстрації, пошта під час входу, назви й описи подорожей та позначок | PostgreSQL не приймає такий символ, тому замість 400 очікується 500 |
| `ExceptionMiddleware` і обробка помилок моделі передають клієнту текст помилки | Клієнт іноді бачить текст винятку або технічні подробиці |
| Мобільний Sync завжди надсилає 500 найстаріших точок подорожі, а одна недійсна точка відхиляє весь пакет | Така точка блокує свій пакет і всі пізніші точки, доки лишається недійсною; прибрати її з буфера в застосунку неможливо |

Обмеження окремих функцій і клієнтів описано в [каталозі модулів](modules.md).

## Нереалізована цільова архітектура

> **Не реалізовано.** Цей розділ описує задум із лабораторної роботи № 2, а не поточну систему.

- Спільний компонент доступу до даних (`IDataAccess`) на EF Core та NetTopologySuite.
- Фонова обробка зображень і спрощення маршруту. Зараз мініатюра створюється під час запиту на завантаження, а спрощення маршруту немає.
- Фоновий запис маршруту в мобільному застосунку з періодичною синхронізацією.
- Розгортання в Azure: App Service для API, Azure Database for PostgreSQL, Static Web Apps для веб-клієнта, віртуальна машина з MinIO та Application Insights. Налаштувань розгортання в репозиторії немає.
- Модуль сповіщень для відновлення пароля.
