#!/usr/bin/env bash
# Writes everything the API needs to run against the local infrastructure in docker-compose.yml to user-secrets:
# 6 connection strings (Identity, Trips, Tracking, Markers, Photos, Profile), the JWT signing key, and MinIO keys.
# Values are read from deploy/local/.env. Secrets are stored outside the repository (in the OS user profile).
# Run: ./api-secrets.sh (Linux, macOS, WSL, Git Bash). It is safe to run again: the JWT key does not change.
set -euo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")"

if [[ ! -f .env ]]; then
  echo "deploy/local/.env not found. First run: cp .env.example .env" >&2
  exit 1
fi

set -a
# shellcheck disable=SC1091
source ./.env
set +a

: "${POSTGRES_PASSWORD:?Set POSTGRES_PASSWORD in .env}"
: "${MINIO_ROOT_PASSWORD:?Set MINIO_ROOT_PASSWORD in .env}"

project="../../src/server/TripTracker.Server/TripTracker.Api"
db="${POSTGRES_DB:-triptracker}"
db_user="${POSTGRES_USER:-triptracker}"
db_port="${POSTGRES_PORT:-5432}"
minio_user="${MINIO_ROOT_USER:-triptracker}"
minio_port="${MINIO_PORT:-9000}"

# All modules use the same database, but each has its own connection string and schema (see postgres/init).
connection="Host=localhost;Port=${db_port};Database=${db};Username=${db_user};Password=${POSTGRES_PASSWORD}"

secret() {
  dotnet user-secrets set "$1" "$2" --project "$project" > /dev/null
}

for module in Identity Trips Tracking Markers Photos Profile; do
  secret "ConnectionStrings:${module}" "$connection"
done

# Apply the EF Core migrations of every module that has them when the API starts (see Database:MigrateOnStartup).
secret "Database:MigrateOnStartup" "true"

secret "Photos:Storage:Endpoint" "http://localhost:${minio_port}"
secret "Photos:Storage:AccessKey" "$minio_user"
secret "Photos:Storage:SecretKey" "$MINIO_ROOT_PASSWORD"

# The JWT signing key is generated once; otherwise, every token would become invalid each time the script runs.
if ! dotnet user-secrets list --project "$project" | grep -q '^Identity:Jwt:SigningKey'; then
  if command -v openssl > /dev/null 2>&1; then
    key="$(openssl rand -base64 48)"
  else
    key="$(head -c 48 /dev/urandom | base64 | tr -d '\n')"
  fi
  secret "Identity:Jwt:SigningKey" "$key"
fi

if [[ -n "${BOOTSTRAP_ADMIN_EMAIL:-}" && -n "${BOOTSTRAP_ADMIN_PASSWORD:-}" ]]; then
  secret "Identity:BootstrapAdmin:Email" "$BOOTSTRAP_ADMIN_EMAIL"
  secret "Identity:BootstrapAdmin:Password" "$BOOTSTRAP_ADMIN_PASSWORD"
  echo "First administrator configured: ${BOOTSTRAP_ADMIN_EMAIL}"
fi

echo "API user-secrets updated (UserSecretsId: trip-tracker-api)."
