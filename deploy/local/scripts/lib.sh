#!/usr/bin/env bash
# Shared helpers for the smoke, seed and live-check scripts. Source it; do not run it.
# Needs bash and curl only (Git Bash on Windows has both); JSON is read with grep, so no jq is needed.

set -u

BASE_URL="${BASE_URL:-http://localhost:5183}"
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ENV_FILE="${ENV_FILE:-$SCRIPT_DIR/../.env}"
TMP_DIR="$(mktemp -d)"
trap 'rm -rf "$TMP_DIR"' EXIT

# A run id keeps the e-mails of each run unique, so scripts can be repeated on the same database.
RUN_ID="${RUN_ID:-$(date +%s)$RANDOM}"

STATUS=""
BODY=""

# Reads KEY from deploy/local/.env (Windows line endings are dropped). Environment variables win.
env_value() {
  local key=$1
  if [ -n "${!key:-}" ]; then
    printf '%s' "${!key}"
  elif [ -f "$ENV_FILE" ]; then
    grep -E "^$key=" "$ENV_FILE" | head -n1 | cut -d= -f2- | tr -d '\r'
  fi
}

# call METHOD PATH [JSON_BODY] [TOKEN] -> sets STATUS and BODY.
call() {
  local method=$1 path=$2 body=${3-} token=${4-}
  local args=(--silent --show-error --max-time "${HTTP_TIMEOUT:-30}" --output "$TMP_DIR/body" --write-out '%{http_code}' --request "$method" "$BASE_URL$path")
  [ -n "$token" ] && args+=(--header "Authorization: Bearer $token")
  [ -n "$body" ] && args+=(--header 'Content-Type: application/json' --data-binary "$body")
  STATUS=$(curl "${args[@]}" 2>"$TMP_DIR/curl-error") || STATUS="000"
  BODY=$(cat "$TMP_DIR/body" 2>/dev/null || true)
}

# First string or number field NAME in BODY (or in the text given as the second argument).
json_str() { printf '%s' "${2-$BODY}" | grep -o "\"$1\":\"[^\"]*\"" | head -n1 | cut -d'"' -f4; }
json_num() { printf '%s' "${2-$BODY}" | grep -o "\"$1\":-\?[0-9.]*" | head -n1 | cut -d: -f2; }

STEP=0

pass() { printf '  \033[32mPASS\033[0m %s\n' "$1"; }

# Stops the script: the first failure is the one to look at.
fail() {
  printf '  \033[31mFAIL\033[0m %s\n' "$1"
  printf '       HTTP %s  %s\n' "$STATUS" "$(printf '%s' "$BODY" | head -c 400)"
  [ -s "$TMP_DIR/curl-error" ] && printf '       curl: %s\n' "$(cat "$TMP_DIR/curl-error")"
  exit 1
}

step() { STEP=$((STEP + 1)); printf '\n[%d] %s\n' "$STEP" "$1"; }

# expect_status CODE DESCRIPTION
expect_status() { [ "$STATUS" = "$1" ] && pass "$2 (HTTP $STATUS)" || fail "$2: expected HTTP $1"; }

# expect_ok DESCRIPTION: any 2xx.
expect_ok() { case "$STATUS" in 2??) pass "$1 (HTTP $STATUS)" ;; *) fail "$1: expected 2xx" ;; esac; }

# expect_equal ACTUAL EXPECTED DESCRIPTION
expect_equal() { [ "$1" = "$2" ] && pass "$3 ($1)" || fail "$3: expected $2, got $1"; }

require_api() {
  call GET /health
  [ "$STATUS" = "200" ] || fail "API at $BASE_URL is not healthy; start it with: cd deploy/local && docker compose up -d --build"
}

# register_or_login EMAIL PASSWORD NAME -> sets TOKEN and USER_ID.
register_or_login() {
  call POST /api/auth/register "{\"email\":\"$1\",\"password\":\"$2\",\"displayName\":\"$3\"}"
  if [ "${STATUS:0:1}" != "2" ]; then
    call POST /api/auth/login "{\"email\":\"$1\",\"password\":\"$2\"}"
  fi
  [ "${STATUS:0:1}" = "2" ] || fail "sign up or sign in as $1"
  TOKEN=$(json_str accessToken)
  USER_ID=$(printf '%s' "$BODY" | grep -o '"user":{"id":"[^"]*"' | cut -d'"' -f6)
}

# A GUID made from a number, so a batch can be sent again with the same point ids.
point_id() { printf '00000000-0000-4000-8000-%012d' "$1"; }

# points_json FIRST COUNT [ID_OFFSET]: COUNT points about 10 m apart along a curve through Kyiv, 10 s apart,
# recorded on 12 July 2026.
points_json() {
  awk -v first="$1" -v count="$2" -v offset="${3:-0}" 'BEGIN {
    printf "{\"points\":["
    for (i = first; i < first + count; i++) {
      lat = 50.4501 + i * 0.00009
      lon = 30.5234 + 0.004 * sin(i / 60)
      s = i * 10
      printf "%s{\"clientPointId\":\"00000000-0000-4000-8000-%012d\",\"latitude\":%.6f,\"longitude\":%.6f,\"altitude\":180,\"accuracy\":5,\"recordedAt\":\"2026-07-12T%02d:%02d:%02dZ\"}",
        (i > first ? "," : ""), i + offset, lat, lon, 9 + int(s / 3600), int(s % 3600 / 60), s % 60
    }
    printf "]}"
  }'
}

# A 1x1 PNG for photo uploads.
png_file() {
  local path="$TMP_DIR/photo.png"
  printf '%s' 'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==' \
    | base64 -d > "$path"
  printf '%s' "$path"
}

# upload_photo TRIP_ID TOKEN [MARKER_ID] -> sets STATUS and BODY.
upload_photo() {
  local args=(--silent --show-error --max-time "${HTTP_TIMEOUT:-30}" --output "$TMP_DIR/body" --write-out '%{http_code}' --request POST
    --header "Authorization: Bearer $2" --form "File=@$(png_file);type=image/png")
  [ -n "${3-}" ] && args+=(--form "MarkerId=$3")
  STATUS=$(curl "${args[@]}" "$BASE_URL/api/trips/$1/photos" 2>"$TMP_DIR/curl-error") || STATUS="000"
  BODY=$(cat "$TMP_DIR/body" 2>/dev/null || true)
}

admin_login() {
  local email password
  email=$(env_value BOOTSTRAP_ADMIN_EMAIL)
  password=$(env_value BOOTSTRAP_ADMIN_PASSWORD)
  [ -n "$email" ] && [ -n "$password" ] || fail "set BOOTSTRAP_ADMIN_EMAIL and BOOTSTRAP_ADMIN_PASSWORD in deploy/local/.env"
  call POST /api/auth/login "{\"email\":\"$email\",\"password\":\"$password\"}"
  [ "${STATUS:0:1}" = "2" ] || fail "sign in as the administrator $email"
  ADMIN_TOKEN=$(json_str accessToken)
}
