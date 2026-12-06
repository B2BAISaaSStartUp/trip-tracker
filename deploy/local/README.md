# Локальне середовище

Документ пояснює, як запустити на своєму комп'ютері весь застосунок: базу даних, сховище фото, API та веб-клієнт. Він призначений для розробників і тих, хто перевіряє запуск проєкту.

Станом на 01.12.2026.

[Docker Compose](docker-compose.yml) запускає чотири служби:

| Служба | Образ | Призначення | Адреса на комп'ютері |
| --- | --- | --- | --- |
| `postgres` | `postgis/postgis:16-3.5` | PostgreSQL 16 + PostGIS: одна база `triptracker` з окремою схемою на модуль | `localhost:5432` |
| `minio` | `cgr.dev/chainguard/minio` | S3-сумісне сховище оригіналів і мініатюр фото (модуль Photos) | S3 API `localhost:9000`, консоль `http://localhost:9001` |
| `api` | збирається з [Dockerfile](../../src/server/TripTracker.Server/Dockerfile) | REST API; перед запуском застосовує міграції й створює першого адміністратора | `http://localhost:5183`, перевірка `http://localhost:5183/health` |
| `web` | збирається з [Dockerfile](../../src/web/Dockerfile) | Веб-клієнт (Blazor WebAssembly за nginx) | `http://localhost:5200` |

Порти бази й сховища доступні лише на `127.0.0.1`. Порти API та веб-клієнта відкриті, щоб до API міг звернутися телефон із локальної мережі. Застосунок для Android працює поза Docker. Загальну схему показано на [діаграмі локального розгортання](../../docs/architecture/diagrams/README.md#діаграма-3-локальне-розгортання).

> **Обмеження.** Compose створює лише схеми, а таблиці створюють міграції EF Core, які API застосовує під час запуску (`Database:MigrateOnStartup`). Міграції мають Identity, Photos, Profile (TT-20), Markers (TT-26), Tracking (TT-27) і Trips (TT-33).

## Швидкий старт

Потрібен Docker (Docker Desktop або Docker Engine з плагіном Compose). .NET SDK 9 і bash потрібні лише для запуску API поза Docker.

З кореня репозиторію:

```bash
cd deploy/local
cp .env.example .env
```

Відкрийте `.env` і змініть `POSTGRES_PASSWORD`, `MINIO_ROOT_PASSWORD`, `JWT_SIGNING_KEY` (щонайменше 32 символи) і `BOOTSTRAP_ADMIN_PASSWORD` (щонайменше 8 символів, літера й цифра). Пароль MinIO має містити щонайменше 8 символів. Пароль MinIO має містити щонайменше 8 символів. Не використовуйте в паролях символи `;`, `=`, `'`, `"` і пробіли, бо вони потрапляють у рядок підключення. Потім зберіть і запустіть усе:

```bash
docker compose up -d --build
docker compose ps
curl http://localhost:5183/health
```

Перший запуск довгий: збираються два образи. У виводі `docker compose ps` служби `postgres`, `api` і `web` мають бути `healthy`, а `minio` — `running`. `/health` повертає 200, якщо відповідають PostgreSQL і MinIO, і 503, якщо ні; у відповіді лише назви перевірок і їхній стан. Веб-клієнт відкривається на `http://localhost:5200`; увійти можна першим адміністратором із `BOOTSTRAP_ADMIN_EMAIL` і `BOOTSTRAP_ADMIN_PASSWORD`.

### API і веб-клієнт поза Docker

Для налагодження запустіть лише інфраструктуру й збережіть налаштування API:

```bash
docker compose up -d postgres minio
./api-secrets.sh
```

Після цього поверніться в корінь і запустіть API:

```bash
cd ../..
dotnet run --project src/server/TripTracker.Server/TripTracker.Api --launch-profile http
```

За потреби в іншому терміналі з кореня репозиторію запустіть веб-клієнт:

```bash
dotnet run --project src/web/TripTracker.Web
```

У цьому режимі API слухає `http://localhost:5183`, веб-клієнт — `http://localhost:5200`. Ці адреси вже налаштовано в `launchSettings.json`, `wwwroot/appsettings.json` веб-клієнта та `Cors:AllowedOrigins` середовища Development.

## Що налаштовує api-secrets.sh

Сервер читає секрети з конфігурації, а не з файлів репозиторію. [Скрипт](api-secrets.sh) читає значення з `.env` і зберігає їх командою `dotnet user-secrets` для проєкту `TripTracker.Api` (`UserSecretsId` = `trip-tracker-api`).

| Ключ | Значення |
| --- | --- |
| `ConnectionStrings:Identity`, `Trips`, `Tracking`, `Markers`, `Photos`, `Profile` | Той самий сервер і база, але окремий рядок підключення для кожного модуля |
| `Photos:Storage:Endpoint`, `AccessKey`, `SecretKey` | Адреса MinIO та значення `MINIO_ROOT_USER` і `MINIO_ROOT_PASSWORD` |
| `Identity:Jwt:SigningKey` | Випадковий ключ; створюється один раз і не змінюється під час наступних запусків |
| `Identity:BootstrapAdmin:Email`, `Password` | Лише якщо задано `BOOTSTRAP_ADMIN_EMAIL` і `BOOTSTRAP_ADMIN_PASSWORD` |

Скрипт потрібен лише для API поза Docker; службі `api` у Compose ті самі налаштування передає `docker-compose.yml` зі змінних `.env`. Скрипт можна запускати повторно. Секрети зберігаються в профілі користувача того середовища, де запущено скрипт, тому API запускайте там само.

Без скрипту ті самі ключі можна задати змінними середовища, замінивши `:` на `__`, наприклад `ConnectionStrings__Identity` і `Photos__Storage__AccessKey`.

Бакет `trip-tracker-photos` створювати не потрібно: модуль Photos створює його під час першого збереження фото. Окремої служби для цього в Compose немає.

## База даних

Під час **першого** запуску з порожнім томом скрипт [20-schemas.sql](postgres/init/20-schemas.sql) вмикає PostGIS і створює схеми `identity`, `trips`, `tracking`, `markers`, `photos` та `profile`. Назви збігаються з `SchemaName` у контекстах БД модулів.

Під час першого запуску служба може стати `healthy` раніше, ніж скрипти ініціалізації закінчать роботу. Тоді зачекайте кілька секунд і перевірте схеми ще раз:

```bash
docker compose exec postgres psql -U triptracker -d triptracker -c "\dn"
```

**Compose не створює таблиць.** Їх створюють міграції EF Core: `api-secrets.sh` вмикає параметр `Database:MigrateOnStartup`, і API застосовує міграції всіх модулів перед іншими службами запуску, зокрема перед створенням першого адміністратора (`BOOTSTRAP_ADMIN_*`). Без цього параметра база не змінюється, і запити, яким потрібні таблиці, завершуються помилкою.

Перевірка після першого запуску API:

```bash
docker compose exec postgres psql -U triptracker -d triptracker -c "\dt identity.*"
```

**Нова міграція.** Змінили модель — створіть міграцію з кореня репозиторію (рядок підключення передається змінною середовища, див. фабрику контексту; `<Модуль>` — `Identity`, `Photos`, `Profile`, `Markers`, `Tracking` або `Trips`):

```bash
export ConnectionStrings__<Модуль>="Host=localhost;Database=triptracker;Username=triptracker;Password=<пароль з .env>"
dotnet ef migrations add <Назва> \
  --project src/server/TripTracker.Server/Modules/<Модуль>/TripTracker.<Модуль>.csproj \
  --output-dir Migrations
```

Тест `Model_HasNoChangesMissingFromTheMigrations` модуля падає, якщо модель змінено без міграції.

Щоб підключитися до бази вручну:

```bash
docker compose exec postgres psql -U triptracker -d triptracker
```

Якщо ви змінили `POSTGRES_USER` або `POSTGRES_DB` у `.env`, підставте свої значення.

## Перевірка скриптами (TT-30)

Скрипти в [scripts](scripts/) — bash і curl (без `jq`), працюють із запущеним Compose через HTTP API. Запускайте з
`deploy/local`:

- **Windows (PowerShell):** `./scripts/run.ps1 smoke` (або `seed`, `live-checks`). Обгортка запускає скрипт у
  невеликому контейнері Linux у мережі Compose, тож потрібен лише Docker. Git Bash для цього не підходить: між
  командами він може зависати, і Ctrl+C його не перериває.
- **Linux і macOS:** `bash scripts/smoke.sh` (або `seed.sh`, `live-checks.sh`).

| Скрипт | Що робить | Тривалість |
| --- | --- | --- |
| `smoke` | Основний сценарій: реєстрація → подорож → пакет точок із дублікатом → `finish` → позначка → посилання гостя → блокування користувача адміністратором. Зупиняється на першій помилці й показує відповідь сервера | ~10 с |
| `seed` | Дані для демонстрації й вимірювань: користувач `demo@triptracker.local` / `Demo12345`, подорож із маршрутом на 500 точок, 3 позначки, фото, посилання для гостя. Наприкінці друкує адреси сторінок у вебі | ~10 с |
| `live-checks` | Жива перевірка на PostgreSQL: унікальний ключ точок під одночасним надсиланням, одночасні перші записи Tracking і Profile, видалення подорожі з даними, зокрема два одночасні видалення. Кількість повторів — `REPEATS` (типово 25) | ~1–2 хв |

Адреса API — `BASE_URL` (типово `http://localhost:5183`, у контейнері — `http://api:5183`); адміністратора скрипти беруть з `BOOTSTRAP_ADMIN_EMAIL` і
`BOOTSTRAP_ADMIN_PASSWORD` у `.env`. Кожен запуск створює нових користувачів, тож скрипти можна повторювати на тій
самій базі. Для чистої перевірки (ТК-15): `docker compose down -v`, `docker compose up -d --build`, потім скрипти.
Результати живої перевірки записуйте в [журнал](../../docs/testing/live-checks.md).

## Корисні команди

Виконуйте їх у `deploy/local`.

| Команда | Дія |
| --- | --- |
| `docker compose up -d --build` | Зібрати образи й запустити; дані зберігаються в томах Docker |
| `docker compose logs -f api` | Стежити за журналом API (там видно застосування міграцій) |
| `docker compose stop` | Зупинити, нічого не видаляючи |
| `docker compose logs -f minio` | Стежити за журналом MinIO |
| `docker compose down` | Видалити контейнери; дані лишаються |
| `docker compose down -v` | Видалити контейнери **та дані**: базу й фото. Під час наступного запуску скрипт ініціалізації виконається знову |

## Типові проблеми

### Не задано обов'язкову змінну

Повідомлення `required variable POSTGRES_PASSWORD is missing` означає, що немає `.env` або в ньому не задано пароль. Створіть файл із `.env.example`.

### Не задано JWT_SIGNING_KEY або BOOTSTRAP_ADMIN_PASSWORD

Ці змінні потрібні всьому файлу `docker-compose.yml`, тому помилка `required variable ... is missing` з'являється навіть для `docker compose up -d postgres minio`. Якщо `.env` створено до TT-19, додайте в нього змінні з нового `.env.example`.

### API перезапускається

Подивіться `docker compose logs api`. Найчастіше причина — міграція не виконалася (база ще не готова, помилка в моделі) або не пройшла перевірка налаштувань: ключ JWT коротший за 32 байти чи слабкий пароль адміністратора. Служба `api` перезапускається сама, поки не підніметься база.

### Скрипт зупиняється на set: pipefail

Помилка `set: pipefail: invalid option name` виникає, коли bash у Linux чи WSL читає файл із кінцями рядків CRLF. Такі файли отримує, зокрема, Git для Windows із `core.autocrlf=true`. Запускайте скрипт із Git Bash у Windows або клонуйте репозиторій у самому Linux чи WSL, щоб файли мали кінці рядків LF.

### Веб-клієнт перезапускається з кодом 127

`docker compose ps` показує `web` як `Restarting (127)`, коли скрипт запуску `src/web/nginx/40-api-base-url.sh`
має кінці рядків CRLF: так його розгортає Git для Windows із `core.autocrlf=true`. Перетворіть файл на LF і
перезберіть образ (у PowerShell, з кореня репозиторію):

```powershell
$p = "src\web\nginx\40-api-base-url.sh"
[IO.File]::WriteAllText($p, ([IO.File]::ReadAllText($p) -replace "`r`n", "`n"))
cd deploy\local; docker compose up -d --build web
```

Вміст файла в Git від цього не змінюється. Скрипти з `deploy/local/scripts` мають власний `.gitattributes` і завжди
розгортаються з LF.

### Порт зайнятий

Повідомлення `port is already allocated` означає, що порт уже використовується (часто 5432 — локальним PostgreSQL). Змініть `POSTGRES_PORT`, `MINIO_PORT`, `MINIO_CONSOLE_PORT`, `API_PORT` або `WEB_PORT` у `.env`, виконайте `docker compose up -d` і, якщо API працює поза Docker, знову запустіть `./api-secrets.sh`.

### Після зміни пароля не вдається увійти в базу

Пароль зберігається в томі під час створення бази. Якщо ви змінили `POSTGRES_PASSWORD` пізніше, виконайте `docker compose down -v` (це видалить дані) або змініть пароль командою `ALTER USER`.

### Не створилися схеми

`20-schemas.sql` виконується лише для порожнього тому. Після його зміни виконайте `docker compose down -v`.

### Apple Silicon

Образ PostGIS 16 доступний лише для amd64, тому Docker запускає його через емуляцію з попередженням. Інший образ можна вказати змінною `POSTGRES_IMAGE`.

### Не завантажується образ MinIO

Офіційні образи `minio/minio` на Docker Hub і `quay.io/minio/minio` видалено, а Community Edition поширюється лише як вихідний код. Тому типово використано образ Chainguard. Якщо він недоступний, вкажіть інший S3-сумісний образ у `MINIO_IMAGE` або зберіть MinIO з вихідного коду. Наприклад, для `pgsty/silo` задайте образ із потрібним тегом; його виконуваний файл називається `silo`, тому додайте службі в `docker-compose.yml` рядок `entrypoint: ["silo"]`. Модуль Photos використовує лише S3 API, тому підійде будь-який сумісний сервер.
