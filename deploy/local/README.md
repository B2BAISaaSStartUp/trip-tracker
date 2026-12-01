# Локальне середовище

Документ пояснює, як запустити на своєму комп'ютері базу даних і сховище фото, потрібні серверу. Він призначений для розробників і тих, хто перевіряє запуск проєкту.

Станом на 01.12.2026.

[Docker Compose](docker-compose.yml) запускає дві служби:

| Служба | Образ | Призначення | Адреса на комп'ютері |
| --- | --- | --- | --- |
| `postgres` | `postgis/postgis:16-3.5` | PostgreSQL 16 + PostGIS: одна база `triptracker` з окремою схемою на модуль | `localhost:5432` |
| `minio` | `cgr.dev/chainguard/minio` | S3-сумісне сховище оригіналів і мініатюр фото (модуль Photos) | S3 API `localhost:9000`, консоль `http://localhost:9001` |

API та веб-клієнт не входять до Compose: локально їх запускають командою `dotnet run`. Усі порти доступні лише на `127.0.0.1`. Загальну схему показано на [діаграмі локального розгортання](../../docs/architecture/diagrams/README.md#діаграма-3-локальне-розгортання).

> **Обмеження.** Compose створює лише схеми, а міграцій EF Core в репозиторії немає. Нова база не має таблиць, тому більшість ендпоінтів не працює, доки таблиці не створено.

## Швидкий старт

Потрібні Docker (Docker Desktop або Docker Engine з плагіном Compose), .NET SDK 9 і bash для скрипту `api-secrets.sh` (Linux, macOS, WSL або Git Bash).

З кореня репозиторію:

```bash
cd deploy/local
cp .env.example .env
```

Відкрийте `.env` і задайте `POSTGRES_PASSWORD` та `MINIO_ROOT_PASSWORD`. Пароль MinIO має містити щонайменше 8 символів. Не використовуйте в паролях символи `;`, `=`, `'`, `"` і пробіли, бо вони потрапляють у рядок підключення. Потім запустіть інфраструктуру та збережіть налаштування API:

```bash
docker compose up -d
docker compose ps
./api-secrets.sh
```

У виводі `docker compose ps` служба `postgres` має бути `healthy`, а `minio` — `running`.

Після цього поверніться в корінь і запустіть API:

```bash
cd ../..
dotnet run --project src/server/TripTracker.Server/TripTracker.Api --launch-profile http
```

За потреби в іншому терміналі з кореня репозиторію запустіть веб-клієнт:

```bash
dotnet run --project src/web/TripTracker.Web
```

API слухає `http://localhost:5183`, веб-клієнт — `http://localhost:5200`. Ці адреси вже налаштовано в `launchSettings.json`, `wwwroot/appsettings.json` веб-клієнта та `Cors:AllowedOrigins` середовища Development.

## Що налаштовує api-secrets.sh

Сервер читає секрети з конфігурації, а не з файлів репозиторію. [Скрипт](api-secrets.sh) читає значення з `.env` і зберігає їх командою `dotnet user-secrets` для проєкту `TripTracker.Api` (`UserSecretsId` = `trip-tracker-api`).

| Ключ | Значення |
| --- | --- |
| `ConnectionStrings:Identity`, `Trips`, `Tracking`, `Markers`, `Photos`, `Profile` | Той самий сервер і база, але окремий рядок підключення для кожного модуля |
| `Photos:Storage:Endpoint`, `AccessKey`, `SecretKey` | Адреса MinIO та значення `MINIO_ROOT_USER` і `MINIO_ROOT_PASSWORD` |
| `Identity:Jwt:SigningKey` | Випадковий ключ; створюється один раз і не змінюється під час наступних запусків |
| `Identity:BootstrapAdmin:Email`, `Password` | Лише якщо задано `BOOTSTRAP_ADMIN_EMAIL` і `BOOTSTRAP_ADMIN_PASSWORD` |

Скрипт можна запускати повторно. Секрети зберігаються в профілі користувача того середовища, де запущено скрипт, тому API запускайте там само.

Без скрипту ті самі ключі можна задати змінними середовища, замінивши `:` на `__`, наприклад `ConnectionStrings__Identity` і `Photos__Storage__AccessKey`.

Бакет `trip-tracker-photos` створювати не потрібно: модуль Photos створює його під час першого збереження фото.

## База даних

Під час **першого** запуску з порожнім томом скрипт [20-schemas.sql](postgres/init/20-schemas.sql) вмикає PostGIS і створює схеми `identity`, `trips`, `tracking`, `markers`, `photos` та `profile`. Назви збігаються з `SchemaName` у контекстах БД модулів.

Під час першого запуску служба може стати `healthy` раніше, ніж скрипти ініціалізації закінчать роботу. Тоді зачекайте кілька секунд і перевірте схеми ще раз:

```bash
docker compose exec postgres psql -U triptracker -d triptracker -c "\dn"
```

**Compose не створює таблиць**, а міграцій EF Core в репозиторії немає, тому запити, яким потрібні таблиці, завершуються помилкою. Наприклад, реєстрація повертає 500.

Не задавайте `BOOTSTRAP_ADMIN_*`, доки не створено таблиці Identity: під час запуску API звертається до таблиці користувачів і без неї не запуститься.

Щоб підключитися до бази вручну:

```bash
docker compose exec postgres psql -U triptracker -d triptracker
```

Якщо ви змінили `POSTGRES_USER` або `POSTGRES_DB` у `.env`, підставте свої значення.

## Корисні команди

Виконуйте їх у `deploy/local`.

| Команда | Дія |
| --- | --- |
| `docker compose up -d` | Запустити; дані зберігаються в томах Docker |
| `docker compose stop` | Зупинити, нічого не видаляючи |
| `docker compose logs -f minio` | Стежити за журналом MinIO |
| `docker compose down` | Видалити контейнери; дані лишаються |
| `docker compose down -v` | Видалити контейнери **та дані**: базу й фото. Під час наступного запуску скрипт ініціалізації виконається знову |

## Типові проблеми

### Не задано обов'язкову змінну

Повідомлення `required variable POSTGRES_PASSWORD is missing` означає, що немає `.env` або в ньому не задано пароль. Створіть файл із `.env.example`.

### Скрипт зупиняється на set: pipefail

Помилка `set: pipefail: invalid option name` виникає, коли bash у Linux чи WSL читає файл із кінцями рядків CRLF. Такі файли отримує, зокрема, Git для Windows із `core.autocrlf=true`. Запускайте скрипт із Git Bash у Windows або клонуйте репозиторій у самому Linux чи WSL, щоб файли мали кінці рядків LF.

### Порт зайнятий

Повідомлення `port is already allocated` означає, що порт уже використовується (часто 5432 — локальним PostgreSQL). Змініть `POSTGRES_PORT`, `MINIO_PORT` або `MINIO_CONSOLE_PORT` у `.env`, виконайте `docker compose up -d` і знову запустіть `./api-secrets.sh`.

### Після зміни пароля не вдається увійти в базу

Пароль зберігається в томі під час створення бази. Якщо ви змінили `POSTGRES_PASSWORD` пізніше, виконайте `docker compose down -v` (це видалить дані) або змініть пароль командою `ALTER USER`.

### Не створилися схеми

`20-schemas.sql` виконується лише для порожнього тому. Після його зміни виконайте `docker compose down -v`.

### Apple Silicon

Образ PostGIS 16 доступний лише для amd64, тому Docker запускає його через емуляцію з попередженням. Інший образ можна вказати змінною `POSTGRES_IMAGE`.

### Не завантажується образ MinIO

Офіційні образи `minio/minio` на Docker Hub і `quay.io/minio/minio` видалено, а Community Edition поширюється лише як вихідний код. Тому типово використано образ Chainguard. Якщо він недоступний, вкажіть інший S3-сумісний образ у `MINIO_IMAGE` або зберіть MinIO з вихідного коду. Наприклад, для `pgsty/silo` задайте образ із потрібним тегом; його виконуваний файл називається `silo`, тому додайте службі в `docker-compose.yml` рядок `entrypoint: ["silo"]`. Модуль Photos використовує лише S3 API, тому підійде будь-який сумісний сервер.
