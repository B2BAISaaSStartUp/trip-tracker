# Трекер подорожей (Trip Tracker)

[![CI](https://github.com/B2BAISaaSStartUp/trip-tracker/actions/workflows/ci.yml/badge.svg)](https://github.com/B2BAISaaSStartUp/trip-tracker/actions/workflows/ci.yml)

Тут описано, що вміє TripTracker, як його запустити й перевірити та де шукати докладнішу документацію. README призначений для викладача та нових розробників.

Станом на 01.12.2026.

## Назва й опис

**Трекер подорожей** зберігає історію подорожей із прив'язкою до карти: маршрут, позначки на місцях і фото з нотатками. Він призначений для мандрівників, а також для тих, кому вони надсилають посилання на подорож.

**Статус:** у розробці — базова структура коду (лабораторна робота № 4). Серверна частина випереджає клієнти, жодну функціональну вимогу ще не виконано повністю. У репозиторії немає міграцій бази даних, тому після запуску з порожньою базою більшість функцій не працює.

## Можливості MVP

«API» означає, що можливість є на сервері, але екрана для неї в клієнтах немає.

| Можливість | Вимоги | Де доступно |
| --- | --- | --- |
| Реєстрація, вхід і вихід | FR-01, FR-02 | API, веб-клієнт |
| Вхід через Google (потрібне налаштування) | FR-04 | API |
| Профіль: ім'я, опис, аватар, кількість подорожей | FR-05 (частково) | API |
| Створення, зміна та видалення подорожі | FR-06, FR-07 | API, мобільний |
| Список власних подорожей | FR-08 | API (пошук і сортування); веб — 20 найновіших; мобільний — список із демо-даними |
| Запис маршруту за GPS у фоні, спрощення й довжина маршруту | FR-11, FR-12 | API; мобільний: Start/Stop, синхронізація кожні 5 хв і після Stop; веб: довжина й тривалість на сторінці подорожі |
| Маршрут і позначки на карті OpenStreetMap | FR-09 (частково) | Мобільний, веб |
| Створення, зміна та видалення позначок | FR-14 (частково), FR-15 | API |
| Фото: завантаження, прив'язка до позначки, перегляд; координати з EXIF | FR-16, FR-17 (частково), FR-18 | API; веб — мініатюри фото й показ місця вибраного фото на карті |
| Рівні доступу та перегляд за посиланням | FR-19, FR-20 | API; мобільний — зміна рівня доступу й копіювання посилання; веб — сторінка гостя за посиланням, із мініатюрами фото |
| Блокування користувачів, приховування подорожей, статистика | FR-21 | API; веб — розділ лише для адміністратора |
| Веб-доступ до своїх даних | FR-22 (частково) | Веб — вхід, список подорожей і сторінка подорожі (дані, довжина й тривалість, карта, список позначок, мініатюри фото) |

Ще не розпочато відновлення пароля (FR-03), ручну побудову маршруту (FR-10) та спільну карту всіх подорожей (FR-13).

### Стан функціональних вимог

Кількість FR із 22. «Потрібні» — вимоги, для яких потрібна ця частина системи. Рядок «Загалом» показує, чи працює вимога в усіх потрібних їй клієнтах.

| Область | Потрібні | Виконано | Частково | Не розпочато |
| --- | --- | --- | --- | --- |
| Сервер | 21 | 16 | 2 | 3 |
| Веб-клієнт | 12 | 4 | 5 | 3 |
| Мобільний застосунок | 21 | 6 | 4 | 11 |
| **Загалом** | 22 | 7 | 12 | 3 |

Стани визначено за кодом, а не за роботою з реальними даними. Це кількість вимог, а не обсяг роботи. Правила підрахунку та стан кожної вимоги — у [трасуванні вимог](docs/requirements/traceability.md).

## Архітектура

Сервер — **модульний моноліт** на ASP.NET Core: один застосунок і сім модулів, кожен в окремому проєкті.

| Модуль | Відповідає за |
| --- | --- |
| Identity | Облікові записи, токени, блокування |
| Trips | Подорожі, рівні доступу, перевірку доступу |
| Tracking | Точки маршруту |
| Markers | Позначки |
| Photos | Фото та їх метадані |
| Profile | Профіль і статистику користувача |
| Administration | Керування користувачами, модерацію, статистику системи |

Клієнти — веб-клієнт на Blazor WebAssembly та застосунок на Flutter для Android — працюють із сервером через REST API.

- [Огляд архітектури](docs/architecture/overview.md) — шари, залежності, шлях запиту, відповіді та помилки.
- [Каталог модулів](docs/architecture/modules.md) — контракти, ендпоінти, стан і тести.
- [Діаграми](docs/architecture/diagrams/README.md): [компоненти](docs/architecture/diagrams/README.md#діаграма-1-компоненти-системи), [залежності проєктів](docs/architecture/diagrams/README.md#діаграма-2-залежності-проєктів), [локальне розгортання](docs/architecture/diagrams/README.md#діаграма-3-локальне-розгортання).
- [Архітектурні рішення (ADR)](docs/architecture/adr/README.md).

## Технології

| Частина | Стек |
| --- | --- |
| Сервер | C#, .NET 9, ASP.NET Core, Entity Framework Core 9 з Npgsql |
| Автентифікація | ASP.NET Core Identity, JWT, Google.Apis.Auth |
| Бібліотеки сервера | FluentValidation, CSharpFunctionalExtensions, SixLabors.ImageSharp, AWSSDK.S3 |
| Веб-клієнт | Blazor WebAssembly (.NET 9), MudBlazor |
| Мобільний застосунок | Flutter, Android 8.0+; `flutter_map`, `geolocator`, `sqflite`, `flutter_secure_storage`, `http` |
| Дані | PostgreSQL 16 (образ із PostGIS 3.5), S3-сумісне сховище MinIO |
| Тести | xUnit, EF Core InMemory, bUnit, `flutter_test` |
| Інфраструктура | Docker Compose для локальної розробки, GitHub Actions |

## Структура репозиторію

| Каталог | Вміст |
| --- | --- |
| [src/server/TripTracker.Server](src/server/TripTracker.Server/) | Серверне рішення |
| [TripTracker.Api](src/server/TripTracker.Server/TripTracker.Api/) | Точка входу: контролери, CORS, адаптери, хуки |
| [TripTracker.Framework](src/server/TripTracker.Server/TripTracker.Framework/) | Спільний код ASP.NET Core |
| [TripTracker.SharedKernel](src/server/TripTracker.Server/TripTracker.SharedKernel/) | DTO та базові типи для сервера й веб-клієнта |
| [TripTracker.DataAccess](src/server/TripTracker.Server/TripTracker.DataAccess/) | Порожній проєкт для відкладеного спільного доступу до даних |
| [Modules](src/server/TripTracker.Server/Modules/) | Сім бізнес-модулів |
| [src/web](src/web/) | Рішення веб-клієнта та його тести |
| [src/mobile/trip_tracker_app](src/mobile/trip_tracker_app/) | Застосунок на Flutter і його тести |
| [tests](tests/) | Тести серверних модулів та Api |
| [docs](docs/README.md) | Документація |
| [deploy/local](deploy/local/) | Docker Compose для локальної розробки |
| [.github](.github/) | CI та шаблон pull request |

## Вимоги до середовища та запуск

### Інструменти

| Для чого | Потрібно |
| --- | --- |
| Усе | Git |
| Сервер і веб-клієнт | .NET SDK 9 (перевірено з 9.0.321) |
| Інфраструктура | Docker із Compose (перевірено з Docker 29.9.3 та Compose 5.7.1) |
| Скрипт налаштувань | bash; у Windows — Git Bash |
| Мобільний застосунок | Flutter SDK (stable, Dart 3.14 або новіший), Android Studio з Android SDK та емулятором Android 8.0 (API 26) або новішим; у Windows — увімкнений «Режим розробника» |

Типово потрібні вільні порти 5432, 9000, 9001, 5183 та 5200.

Отримайте код:

```bash
git clone https://github.com/B2BAISaaSStartUp/trip-tracker.git
cd trip-tracker
```

### Крок 1. Інфраструктура

```bash
cd deploy/local
cp .env.example .env
```

Відкрийте `.env` і задайте власні `POSTGRES_PASSWORD`, `MINIO_ROOT_PASSWORD`, `JWT_SIGNING_KEY` та `BOOTSTRAP_ADMIN_PASSWORD` (для MinIO — щонайменше 8 символів; без `;`, `=`, `'`, `"` і пробілів).

**Усе в Docker.** Щоб запустити також API та веб-клієнт, виконайте `docker compose up -d --build`: API на `http://localhost:5183` (перевірка `/health`), веб-клієнт на `http://localhost:5200`. Кроки 2 і 3 тоді не потрібні.

**API й веб-клієнт через `dotnet run`** (для налагодження). Запустіть лише PostgreSQL і MinIO:

```bash
docker compose up -d postgres minio
docker compose ps
```

Служба `postgres` має стати `healthy`, а `minio` — `running`. Інші команди й типові проблеми описано в [інструкції локального середовища](deploy/local/README.md).

### Крок 2. Сервер

У тому самому терміналі, в `deploy/local`, збережіть налаштування в `dotnet user-secrets`. У Windows запускайте скрипт із Git Bash: у WSL він [не працює з кінцями рядків CRLF](deploy/local/README.md#скрипт-зупиняється-на-set-pipefail). Сервер запускайте в тому самому середовищі, що й скрипт.

```bash
./api-secrets.sh
cd ../..
dotnet run --project src/server/TripTracker.Server/TripTracker.Api --launch-profile http
```

API слухає `http://localhost:5183`. Перевірте його в іншому терміналі:

```bash
curl -i http://localhost:5183/openapi/v1.json
curl -i http://localhost:5183/api/trips
```

Перший запит повертає 200 з описом OpenAPI, другий — 401, бо немає токена. Стан залежностей показує `curl -i http://localhost:5183/health`: 200, якщо відповідають PostgreSQL і MinIO, 503, якщо ні. Swagger UI немає.

> **Міграції.** Таблиці створюють міграції EF Core, які API застосовує під час запуску (`Database:MigrateOnStartup`, `api-secrets.sh` його вмикає). Міграції є в усіх модулях із даними: Identity, Trips, Tracking, Markers, Photos і Profile.

### Крок 3. Веб-клієнт

В окремому терміналі з кореня репозиторію:

```bash
dotnet run --project src/web/TripTracker.Web
```

Відкрийте `http://localhost:5200`. Веб-клієнт звертається до `http://localhost:5183`, тому API запускайте з профілем `http`. Реєстрація й вхід працюють, бо таблиці Identity створюють міграції.

Карті на сторінці подорожі та сторінці гостя потрібен інтернет: Leaflet 1.9.4 завантажується з unpkg.com із перевіркою цілісності (SRI), тайли — з серверів OpenStreetMap. Сторінка гостя `/shared/{token}` входу не потребує; цим стороннім серверам браузер за політикою `strict-origin-when-cross-origin` передає лише джерело сторінки, без токена.

### Крок 4. Мобільний застосунок

Запустіть емулятор Android, а потім з кореня репозиторію:

```bash
cd src/mobile/trip_tracker_app
flutter pub get
flutter run
```

Перший запуск показує **демо-дані** й не потребує сервера. Щоб почати зі справжнього API на цьому самому комп'ютері з емулятора (`http://10.0.2.2:5183`):

```bash
flutter run --dart-define=USE_FAKE_API=false
```

На справжньому API застосунок показує екран входу й реєстрації; між демо-даними та справжнім API перемикає кнопка акаунта в заголовку Trips, вибір запам'ятовується. Іншу адресу задає `--dart-define=API_BASE_URL=...`; API з профілем `http` слухає лише `localhost`. Докладніше — в [README застосунку](src/mobile/trip_tracker_app/README.md).

### Ключі конфігурації

`api-secrets.sh` задає все потрібне для локального запуску. Без нього ті самі ключі задають через `dotnet user-secrets` або змінні середовища, де `:` замінюють на `__`. Без обов'язкового ключа API не запускається. Значення секретів у репозиторій ніколи не додаються.

| Ключ | Обов'язковий | Значення |
| --- | --- | --- |
| `ConnectionStrings:Identity`, `Trips`, `Tracking`, `Markers`, `Photos`, `Profile` | Так, усі шість | Наприклад, `Host=localhost;Port=5432;Database=triptracker;Username=triptracker;Password=YOUR_DB_PASSWORD`; можуть вказувати на одну базу |
| `Identity:Jwt:SigningKey` | Так | Випадковий секрет, щонайменше 32 байти |
| `Photos:Storage:AccessKey`, `Photos:Storage:SecretKey` | Так | Дані доступу MinIO |
| `Photos:Storage:Endpoint`, `Photos:Storage:Bucket` | Ні | Типово `http://localhost:9000` та `trip-tracker-photos` |
| `Cors:AllowedOrigins` (список) | Ні | Джерела веб-клієнтів `http(s)://host[:port]` без `*` і скісної риски в кінці. Порожній список не дозволяє жодного. У Development дозволено `http://localhost:5200` та `https://localhost:7200`; у production вказуйте лише HTTPS. Змінна середовища першого елемента — `Cors__AllowedOrigins__0` |
| `Identity:BootstrapAdmin:Email`, `Identity:BootstrapAdmin:Password` | Ні | Створюють адміністратора під час запуску. Не задавайте, доки немає таблиць Identity |
| `Identity:Google:ClientIds` (список) | Ні | Ідентифікатори клієнтів Google; без них вхід через Google вимкнено |

Адресу API для веб-клієнта задає `Api:BaseUrl` у [wwwroot/appsettings.json](src/web/TripTracker.Web/wwwroot/appsettings.json).

## Тести

З кореня репозиторію; база даних і Docker для тестів не потрібні:

```bash
dotnet test src/server/TripTracker.Server/TripTracker.Server.sln
dotnet test src/web/TripTracker.Web.sln
```

Мобільний застосунок:

```bash
cd src/mobile/trip_tracker_app
flutter pub get
flutter analyze
flutter test
```

Щоб переглянути покриття .NET, зберіть дані вбудованим збирачем і побудуйте звіти ReportGenerator (з кореня репозиторію):

```bash
dotnet test src/server/TripTracker.Server/TripTracker.Server.sln --collect "Code Coverage;Format=cobertura" --results-directory TestResults/server
dotnet test src/web/TripTracker.Web.sln --collect "Code Coverage;Format=cobertura" --results-directory TestResults/web
dotnet tool install dotnet-reportgenerator-globaltool --tool-path TestResults/tools
./TestResults/tools/reportgenerator "-reports:TestResults/server/**/*.cobertura.xml" "-targetdir:TestResults/report-server" "-reporttypes:Html;TextSummary" "-assemblyfilters:+TripTracker.*;-TripTracker.*.Tests"
./TestResults/tools/reportgenerator "-reports:TestResults/web/**/*.cobertura.xml" "-targetdir:TestResults/report-web" "-reporttypes:Html;TextSummary" "-assemblyfilters:+TripTracker.Web"
```

Відкрийте `index.html` або `Summary.txt` у `TestResults/report-server` чи `TestResults/report-web`. Вимірювання 01.12.2026: покриття рядків серверного коду — 78,7% (ціль NFR-19 — 70%), веб-клієнта — 80,4%. Це вимірювання передує TT-38, який додав тести контролерів Auth, Trips, фото, маршруту й позначок та хуків Api: 05.12.2026 покриття збірки Api — 88,4% рядків.

[CI](.github/workflows/ci.yml) збирає й тестує сервер і веб-клієнт, а для мобільного застосунку виконує аналіз і тести. Покриття CI збирає лише для сервера й не проходить, якщо воно нижче 70% рядків (NFR-19; тестові збірки та згенеровані міграції не враховуються). Докладніше, зокрема як перевірити поріг локально, — у [тест-плані](docs/testing/test-plan.md#поріг-покриття).

## Відомі обмеження

Обмеження визначено за кодом; не всі з них відтворювали під час запуску.

| Область | Обмеження |
| --- | --- |
| Експлуатація | Немає `/health` і Swagger UI; є лише опис OpenAPI в середовищі Development |
| Профіль (FR-05) | Країн і кілометрів немає, клієнти не мають екранів профілю |
| Модерація (FR-21) | Скарг немає: адміністратор приховує публічні подорожі з власної ініціативи. У списку для модерації власник подорожі показаний лише скороченим ідентифікатором |
| Токени | Після розблокування ще дійсний старий access-токен знову приймається |
| Залежність від Identity | Кожен запит із дійсним токеном читає базу Identity; без неї не працюють навіть анонімні ендпоінти, якщо запит містить токен |
| Фото | Ідентифікатор позначки не перевіряється під час завантаження та призначення |
| Мобільний застосунок | Перший запуск на демо-даних; вхід, реєстрація й вихід є; запис маршруту зі справжнім сервером і на пристрої не перевірено |
| Мобільна синхронізація | Sync завжди надсилає 500 найстаріших точок; одна недійсна точка відхиляє весь пакет і блокує пізніші, доки лишається недійсною |
| Веб-клієнт | Лише перші 20 подорожей; на карті немає супутникового шару; фото лише мініатюрами (до 24, без перегляду на весь екран). Карту в браузері, завантаження Leaflet, сторінку гостя в браузері (зокрема заголовок `Referer`) і ширину 360–1920 px не перевірено. Мініатюри фото зі справжнім сервером і показ місця фото на карті в браузері не перевірено. Адмін-розділ проти запущеного сервера з справжнім адміністратором і в браузері не перевірено |

## Робота з репозиторієм

- Гілка на кожну роботу: `<тип>/TT-<номер>-<опис>`; типи `feature`, `fix`, `test`, `docs`, `ci`, `chore`.
- Коміти: `TT-<номер> <що зроблено>`, англійською, до 72 символів.
- `TT-<номер>` — порядковий номер роботи в репозиторії, а не ключ задачі Jira.
- `main` захищено: потрібні pull request, щонайменше одне схвалення та успішні обов'язкові перевірки CI; дозволено лише merge commit.

Докладніше: [робота з Git](docs/process/git-workflow.md), [чекліст рев'ю](docs/process/review-checklist.md), [визначення готовності](docs/process/definition-of-done.md), [відстеження задач](docs/process/task-tracking.md).

## Команда

Стовпець «Роль за табл. 3.2» показує **план** з інструкції до лабораторної роботи № 4: номери робіт з її таблиці 3.1 та призначені модулі. Фактичний розподіл відрізняється від плану; його наведено в останньому стовпці.

| Учасник | GitHub | Роль за табл. 3.2 (план) | Фактичний внесок |
| --- | --- | --- | --- |
| Коломієць М. О. | `robert779` | Роботи 1, 2, 3, 5, 12; головний рецензент і власник репозиторію; модуль Trips | Спільне ядро сервера: початкові SharedKernel, серверний код ASP.NET Core та каркас Api |
| Рудика М. М. | `KavunSvizhyi` | Роботи 4, 6, 7, 13, 14; модулі Identity та Photos | Локальний Docker Compose; модулі Identity та Photos |
| Хижняк А. С. | `ggixiy` | Роботи 8, 9, 15, 16, 18; модулі Tracking і Markers | Початкова структура репозиторію; застосунок на Flutter; модулі Tracking і Markers; завдання `mobile` у CI |
| Дикий Д. М. | `AgerageKPIEnjoyer` | Роботи 10, 11, 17, 19, 20; модулі Profile та Administration | Модулі Trips, Profile та Administration; веб-клієнт; CORS; відокремлення Framework; завдання `server` і `web` у CI; надійність блокування облікових записів і модерації; документація |

Тести модулів і клієнтів їхні автори писали разом із кодом.

## Посилання

- [Дошка Jira](https://trip-tracker-ip41.atlassian.net/jira/software/projects/TT/boards/1) — беклог лабораторної роботи № 3; поточну роботу відстежують у pull request.
- [Документація](docs/README.md).
