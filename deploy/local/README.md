# Local Environment

Docker Compose starts the infrastructure used by the server during development (section 3.1 of the Architecture document):

| Service | Image | Purpose | Address on your computer |
|---|---|---|---|
| `postgres` | `postgis/postgis:16-3.5` | PostgreSQL 16 + PostGIS: one `triptracker` database, with a separate schema for each module | `localhost:5432` |
| `minio` | `cgr.dev/chainguard/minio` | S3-compatible storage for original photos and thumbnails (Photos module) | S3 API `localhost:9000`, console <http://localhost:9001> |

The API and web client do not run in Docker: they are separate services in Azure, and locally it is more convenient to run them with `dotnet run`.
All ports are published only on `127.0.0.1`.

## Quick Start

Docker (Docker Desktop or Docker Engine with the Compose plugin) and .NET SDK 9 are required.

```bash
cd deploy/local
cp .env.example .env          # set POSTGRES_PASSWORD and MINIO_ROOT_PASSWORD
docker compose up -d          # start the infrastructure
docker compose ps             # postgres should be healthy; minio should be running
./api-secrets.sh              # save API settings to user-secrets (Linux, macOS, WSL, Git Bash)

cd ../..
dotnet run --project src/server/TripTracker.Server/TripTracker.Api --launch-profile http
```

The API listens at `http://localhost:5183`, and the web client (`src/web/TripTracker.Web`) at `http://localhost:5200`; these addresses are already configured
in `launchSettings.json`, the web client's `wwwroot/appsettings.json`, and `Cors:AllowedOrigins` for the Development environment.

## What `api-secrets.sh` Configures

The server reads all sensitive values from configuration, not from files in the repository. The script reads values from `.env` and uses
`dotnet user-secrets` to save them for the `TripTracker.Api` project (`UserSecretsId` = `trip-tracker-api`):

| Key | Value |
|---|---|
| `ConnectionStrings:Identity`, `Trips`, `Tracking`, `Markers`, `Photos`, `Profile` | The same server and database, but a separate connection string for each module (each module requires its own) |
| `Photos:Storage:Endpoint`, `AccessKey`, `SecretKey` | MinIO address and `MINIO_ROOT_USER` / `MINIO_ROOT_PASSWORD` |
| `Identity:Jwt:SigningKey` | A random key (48 bytes); generated once and unchanged by subsequent runs |
| `Identity:BootstrapAdmin:*` | Only if `BOOTSTRAP_ADMIN_EMAIL` and `BOOTSTRAP_ADMIN_PASSWORD` are set |

Without the script, the same keys can be set using environment variables (`ConnectionStrings__Identity`, `Photos__Storage__AccessKey`, and so on).

You do not need to create the `trip-tracker-photos` bucket: the Photos module creates it when the first photo is saved.

## Database

On the **first** startup with an empty volume, `postgres/init/20-schemas.sql` runs: it enables PostGIS and creates the schemas
`identity`, `trips`, `tracking`, `markers`, `photos`, and `profile` (one per module; the names match `SchemaName` in the
module DbContexts). **Compose does not create tables**; that is the responsibility of EF Core migrations. There are currently no migrations in the repository,
so database queries that require tables will fail for now. Do not set `BOOTSTRAP_ADMIN_*` until the Identity tables have been created: the startup check
queries the users table on its first run and will stop the API from starting if it is missing.

Migrations for Identity, Profile, and Photos can be applied with `dotnet ef`; their `*DbContextFactory` implementations
read the connection string from the `ConnectionStrings__<Module>` environment variable:

```bash
export ConnectionStrings__Identity="Host=localhost;Port=5432;Database=triptracker;Username=triptracker;Password=<POSTGRES_PASSWORD>"
```

To connect to the database manually: `docker compose exec postgres psql -U triptracker -d triptracker`.

## Common Commands

```bash
docker compose up -d        # start (data is stored in Docker volumes)
docker compose stop         # stop without removing anything
docker compose logs -f minio
docker compose down         # remove containers; data is retained
docker compose down -v      # remove containers AND data (the database and photos are deleted; the init script runs again)
```

## Common Issues

- **`required variable POSTGRES_PASSWORD is missing`** - `.env` has not been created: `cp .env.example .env`.
- **`port is already allocated`** - the port is already in use (often port 5432 by a local PostgreSQL instance). Change `POSTGRES_PORT`, `MINIO_PORT`, or
  `MINIO_CONSOLE_PORT` in `.env`, restart with `docker compose up -d`, and run `./api-secrets.sh` again.
- **Changed `POSTGRES_PASSWORD` after the first startup, and login no longer works** - the password is stored in the volume when the database is created.
  Run `docker compose down -v` (which also deletes the data) or change the password with `ALTER USER`.
- **Schemas were not created** - `20-schemas.sql` runs only for an empty volume; after changing it, run `docker compose down -v`.
- **Apple Silicon** - the `postgis/postgis` image is built only for amd64, so Docker runs it through emulation (with a warning).
  You can specify another image with the `POSTGRES_IMAGE` variable.
- **The MinIO image cannot be pulled** - MinIO removed `minio/minio` from Docker Hub (September 2026) and shut down `quay.io/minio/minio`
  (Community Edition is now distributed only as source code), so the Chainguard image is used by default.
  If it is unavailable, set another S3-compatible image in `MINIO_IMAGE` (for example, `pgsty/silo:<tag>`; its binary
  is named `silo`, so add `entrypoint: ["silo"]` to the service in `docker-compose.yml`) or build MinIO from source.
  The Photos module uses only the S3 API (AWSSDK), so any compatible server will work.
