#!/usr/bin/env bash
# Seed data for the demonstration and for measurements (TT-30): a user, the administrator from .env, a trip with a
# 500-point route, 3 markers and a photo. Safe to run again: the user is signed in when it already exists, and
# a new trip is added each time.
#
#   bash scripts/seed.sh
#   SEED_EMAIL=me@test.local SEED_PASSWORD=Secret123 bash scripts/seed.sh

source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

SEED_EMAIL="${SEED_EMAIL:-demo@triptracker.local}"
SEED_PASSWORD="${SEED_PASSWORD:-Demo12345}"

echo "Seeding $BASE_URL"

step "API is up"
require_api
pass "/health is 200"

step "Accounts"
register_or_login "$SEED_EMAIL" "$SEED_PASSWORD" "Demo traveller"
pass "user $SEED_EMAIL"
admin_login
pass "administrator $(env_value BOOTSTRAP_ADMIN_EMAIL) (created by the API at start-up)"

step "Trip with a 500-point route"
call POST /api/trips '{"title":"Kyiv walk","description":"Seed data: a 500-point route, 3 markers and a photo.","startDate":"2026-07-12","endDate":"2026-07-12"}' "$TOKEN"
expect_ok "create trip"
TRIP_ID=$(json_str id)
# The point ids repeat between runs; that is fine, the server keeps one point per id within each trip.
call POST "/api/trips/$TRIP_ID/track/points" "$(points_json 0 500)" "$TOKEN"
expect_ok "upload 500 points"
expect_equal "$(json_num stored)" 500 "stored"
call POST "/api/trips/$TRIP_ID/track/finish" "" "$TOKEN"
expect_ok "finish: the route is simplified"
call GET "/api/trips/$TRIP_ID/track/summary" "" "$TOKEN"
expect_ok "summary"
pass "length $(json_num distanceKm) km, time on the move $(( $(json_num movingSeconds) / 60 )) min"

step "Markers"
marker() {
  call POST "/api/trips/$TRIP_ID/markers" "$1" "$TOKEN"
  expect_ok "marker $(json_str title)"
}
marker '{"title":"Golden Gate","description":"Start of the walk.","category":"Landmark","latitude":50.4489,"longitude":30.5133,"visitDate":"2026-07-12"}'
FIRST_MARKER=$(json_str id)
marker '{"title":"Coffee break","description":null,"category":"Food","latitude":50.4560,"longitude":30.5250,"visitDate":"2026-07-12"}'
marker '{"title":"Volodymyr Hill","description":"View over the Dnipro.","category":"Nature","latitude":50.4570,"longitude":30.5260,"visitDate":null}'

step "Photo on the first marker"
upload_photo "$TRIP_ID" "$TOKEN" "$FIRST_MARKER"
expect_ok "upload photo"

step "Share by link"
call PUT "/api/trips/$TRIP_ID/access-level" '{"accessLevel":"ByLink"}' "$TOKEN"
expect_ok "access level ByLink"
SHARE_TOKEN=$(json_str shareToken)

WEB_URL="${WEB_URL:-http://localhost:$(env_value WEB_PORT | grep . || echo 5200)}"
cat <<INFO

Seed data is ready.
  Sign in:     $SEED_EMAIL / $SEED_PASSWORD
  Trip:        $WEB_URL/trips/$TRIP_ID
  Guest link:  $WEB_URL/shared/$SHARE_TOKEN
INFO
