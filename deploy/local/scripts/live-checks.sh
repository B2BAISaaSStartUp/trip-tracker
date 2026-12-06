#!/usr/bin/env bash
# Live checks on PostgreSQL (TT-30): what the unit tests on EF Core InMemory cannot show.
#
#   1. The unique key of route points holds when the same batch arrives several times at once.
#   2. Concurrent first writes in Tracking and Profile (REPEATS times) end without a 5xx.
#   3. Deleting a trip removes its route, markers and photos.
#   4. Two concurrent deletes of a trip with data (REPEATS times): one succeeds, the other gets 404, none 5xx.
#
#   bash scripts/live-checks.sh            # REPEATS=25
#   REPEATS=30 bash scripts/live-checks.sh
#
# Record the output in the test report as a live check, separately from the automated tests.

source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

REPEATS="${REPEATS:-25}"

# bg_call NAME METHOD PATH [BODY] [TOKEN]: starts a request in the background; its HTTP status goes to $TMP_DIR/NAME.
bg_call() {
  local name=$1 method=$2 path=$3 body=${4-} token=${5-}
  local args=(--silent --max-time "${HTTP_TIMEOUT:-30}" --output /dev/null --write-out '%{http_code}' --request "$method" "$BASE_URL$path")
  [ -n "$token" ] && args+=(--header "Authorization: Bearer $token")
  [ -n "$body" ] && args+=(--header 'Content-Type: application/json' --data-binary "$body")
  (curl "${args[@]}" > "$TMP_DIR/$name" 2>/dev/null || echo 000 > "$TMP_DIR/$name") &
}

status_of() { cat "$TMP_DIR/$1"; }
is_5xx() { case "$1" in 5??|000) return 0 ;; *) return 1 ;; esac; }

# new_trip_with_data TOKEN -> TRIP_ID; the trip has 50 points, a marker and a photo.
new_trip_with_data() {
  call POST /api/trips '{"title":"Live check","startDate":"2026-07-12","endDate":"2026-07-12"}' "$1"
  [ "${STATUS:0:1}" = "2" ] || fail "create trip"
  TRIP_ID=$(json_str id)
  call POST "/api/trips/$TRIP_ID/track/points" "$(points_json 0 50)" "$1"
  [ "${STATUS:0:1}" = "2" ] || fail "upload points"
  call POST "/api/trips/$TRIP_ID/markers" '{"title":"Live marker","category":"Other","latitude":50.45,"longitude":30.52}' "$1"
  [ "${STATUS:0:1}" = "2" ] || fail "create marker"
  MARKER_ID=$(json_str id)
  upload_photo "$TRIP_ID" "$1" "$MARKER_ID"
  [ "${STATUS:0:1}" = "2" ] || fail "upload photo"
  PHOTO_ID=$(json_str id)
}

echo "Live checks against $BASE_URL (run $RUN_ID, $REPEATS repeats)"

step "API is up"
require_api
pass "/health is 200"
register_or_login "live-$RUN_ID@test.local" "Live12345" "Live check"
OWNER_TOKEN=$TOKEN

step "1. Unique key of route points under concurrent uploads"
call POST /api/trips '{"title":"Unique key","startDate":"2026-07-12","endDate":"2026-07-12"}' "$OWNER_TOKEN"
expect_ok "create trip"
UNIQUE_TRIP=$(json_str id)
BATCH=$(points_json 0 100)
for i in 1 2 3 4 5; do bg_call "unique-$i" POST "/api/trips/$UNIQUE_TRIP/track/points" "$BATCH" "$OWNER_TOKEN"; done
wait
for i in 1 2 3 4 5; do
  is_5xx "$(status_of "unique-$i")" && { STATUS=$(status_of "unique-$i"); BODY=""; fail "upload $i of 5 at once"; }
done
pass "5 identical uploads at once, none failed ($(cat "$TMP_DIR"/unique-* | tr '\n' ' '))"
call GET "/api/trips/$UNIQUE_TRIP/track/summary" "" "$OWNER_TOKEN"
expect_equal "$(json_num pointCount)" 100 "points stored once each"

step "2. Concurrent first writes in Tracking and Profile ($REPEATS times)"
FAILED=0
for n in $(seq 1 "$REPEATS"); do
  register_or_login "first-$RUN_ID-$n@test.local" "First12345" "First $n"
  call POST /api/trips '{"title":"First write","startDate":"2026-07-12","endDate":"2026-07-12"}' "$TOKEN"
  [ "${STATUS:0:1}" = "2" ] || fail "create trip $n"
  TRIP=$(json_str id)
  POINTS=$(points_json 0 10)
  bg_call "track-a-$n" POST "/api/trips/$TRIP/track/points" "$POINTS" "$TOKEN"
  bg_call "track-b-$n" POST "/api/trips/$TRIP/track/points" "$POINTS" "$TOKEN"
  bg_call "profile-a-$n" PUT /api/profile "{\"displayName\":\"First $n\",\"bio\":\"a\"}" "$TOKEN"
  bg_call "profile-b-$n" PUT /api/profile "{\"displayName\":\"First $n\",\"bio\":\"b\"}" "$TOKEN"
  wait
  for name in track-a track-b profile-a profile-b; do
    if is_5xx "$(status_of "$name-$n")"; then
      FAILED=$((FAILED + 1))
      printf '  \033[31mFAIL\033[0m repeat %d: %s got HTTP %s\n' "$n" "$name" "$(status_of "$name-$n")"
    fi
  done
  call GET "/api/trips/$TRIP/track/summary" "" "$TOKEN"
  [ "$(json_num pointCount)" = "10" ] || { FAILED=$((FAILED + 1)); printf '  \033[31mFAIL\033[0m repeat %d: %s points instead of 10\n' "$n" "$(json_num pointCount)"; }
done
[ "$FAILED" -eq 0 ] && pass "$REPEATS repeats: no 5xx, every point stored once" || { STATUS=""; BODY=""; fail "$FAILED problems in $REPEATS repeats"; }

step "3. Deleting a trip removes its data"
new_trip_with_data "$OWNER_TOKEN"
call DELETE "/api/trips/$TRIP_ID" "" "$OWNER_TOKEN"
expect_ok "delete the trip"
call GET "/api/trips/$TRIP_ID" "" "$OWNER_TOKEN"
expect_status 404 "the trip is gone"
call GET "/api/trips/$TRIP_ID/track" "" "$OWNER_TOKEN"
expect_status 404 "its route is not reachable"
call GET "/api/trips/$TRIP_ID/markers" "" "$OWNER_TOKEN"
expect_status 404 "its markers are not reachable"
call GET "/api/trips/$TRIP_ID/photos/$PHOTO_ID/file" "" "$OWNER_TOKEN"
expect_status 404 "its photo file is not reachable"

step "4. Two deletes of a trip with data at once ($REPEATS times)"
FAILED=0
for n in $(seq 1 "$REPEATS"); do
  new_trip_with_data "$OWNER_TOKEN"
  bg_call "delete-a-$n" DELETE "/api/trips/$TRIP_ID" "" "$OWNER_TOKEN"
  bg_call "delete-b-$n" DELETE "/api/trips/$TRIP_ID" "" "$OWNER_TOKEN"
  wait
  A=$(status_of "delete-a-$n"); B=$(status_of "delete-b-$n")
  if is_5xx "$A" || is_5xx "$B"; then
    FAILED=$((FAILED + 1))
    printf '  \033[31mFAIL\033[0m repeat %d: HTTP %s and %s\n' "$n" "$A" "$B"
  fi
  call GET "/api/trips/$TRIP_ID" "" "$OWNER_TOKEN"
  [ "$STATUS" = "404" ] || { FAILED=$((FAILED + 1)); printf '  \033[31mFAIL\033[0m repeat %d: trip still there (HTTP %s)\n' "$n" "$STATUS"; }
done
[ "$FAILED" -eq 0 ] && pass "$REPEATS repeats: no 5xx, the trip is deleted every time" || { STATUS=""; BODY=""; fail "$FAILED problems in $REPEATS repeats"; }

printf '\n\033[32mLive checks passed\033[0m (%s).\n' "$(date '+%Y-%m-%d %H:%M')"
