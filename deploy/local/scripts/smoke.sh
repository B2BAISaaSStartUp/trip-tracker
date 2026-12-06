#!/usr/bin/env bash
# Smoke test of the running Compose stack (TT-30): the main scenario end to end, stopping at the first failure.
#
#   cd deploy/local && docker compose up -d --build
#   bash scripts/smoke.sh                 # API at http://localhost:5183
#   BASE_URL=http://host:5183 bash scripts/smoke.sh
#
# Each run uses new e-mails, so it can be repeated on the same database. The administrator comes from .env.

source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

echo "Smoke test against $BASE_URL (run $RUN_ID)"

step "API is up"
require_api
pass "/health is 200"

step "Sign up and sign in"
EMAIL="smoke-$RUN_ID@test.local"
PASSWORD="Smoke12345"
call POST /api/auth/register "{\"email\":\"$EMAIL\",\"password\":\"$PASSWORD\",\"displayName\":\"Smoke $RUN_ID\"}"
expect_ok "register $EMAIL"
call POST /api/auth/login "{\"email\":\"$EMAIL\",\"password\":\"$PASSWORD\"}"
expect_ok "sign in"
TOKEN=$(json_str accessToken)
USER_ID=$(printf '%s' "$BODY" | grep -o '"user":{"id":"[^"]*"' | cut -d'"' -f6)
[ -n "$TOKEN" ] && [ -n "$USER_ID" ] || fail "the sign-in answer has a token and a user id"

step "Create a trip"
call POST /api/trips '{"title":"Smoke trip","description":"Created by smoke.sh","startDate":"2026-07-12","endDate":"2026-07-13"}' "$TOKEN"
expect_ok "create trip"
TRIP_ID=$(json_str id)
call GET "/api/trips/$TRIP_ID" "" "$TOKEN"
expect_status 200 "read the trip back"

step "Upload route points, with a duplicate"
call POST "/api/trips/$TRIP_ID/track/points" "$(points_json 0 20)" "$TOKEN"
expect_ok "first batch of 20 points"
expect_equal "$(json_num stored)" 20 "stored"
# The same 20 again plus 10 new: the app resends its buffer after a lost answer (NFR-08).
call POST "/api/trips/$TRIP_ID/track/points" "$(points_json 0 30)" "$TOKEN"
expect_ok "batch of 30 that repeats the first 20"
expect_equal "$(json_num stored)" 10 "stored only the new points"
expect_equal "$(json_num duplicates)" 20 "duplicates"

step "Finish the recording: simplified route and summary"
call POST "/api/trips/$TRIP_ID/track/finish" "" "$TOKEN"
expect_ok "finish"
call GET "/api/trips/$TRIP_ID/track" "" "$TOKEN"
expect_ok "full route"
FULL=$(printf '%s' "$BODY" | grep -o '"clientPointId"' | wc -l | tr -d ' ')
expect_equal "$FULL" 30 "points in the full route (no duplicates)"
call GET "/api/trips/$TRIP_ID/track?simplified=true" "" "$TOKEN"
expect_ok "simplified route"
SIMPLE=$(printf '%s' "$BODY" | grep -o '"clientPointId"' | wc -l | tr -d ' ')
[ "$SIMPLE" -ge 2 ] && [ "$SIMPLE" -lt "$FULL" ] && pass "simplified route is shorter ($SIMPLE of $FULL)" \
  || fail "simplified route should have 2 to $((FULL - 1)) points, has $SIMPLE"
call GET "/api/trips/$TRIP_ID/track/summary" "" "$TOKEN"
expect_ok "summary"
expect_equal "$(json_num pointCount)" 30 "summary point count"

step "Put a marker on the map"
call POST "/api/trips/$TRIP_ID/markers" '{"title":"Smoke marker","description":null,"category":"Landmark","latitude":50.4510,"longitude":30.5240,"visitDate":"2026-07-12"}' "$TOKEN"
expect_ok "create marker"
MARKER_ID=$(json_str id)
call POST "/api/trips/$TRIP_ID/markers" '{"title":"Bad category","category":"Transport","latitude":50.45,"longitude":30.52}' "$TOKEN"
expect_status 400 "category outside FR-14 is refused"

step "Guest link"
call PUT "/api/trips/$TRIP_ID/access-level" '{"accessLevel":"ByLink"}' "$TOKEN"
expect_ok "share by link"
SHARE_TOKEN=$(json_str shareToken)
[ -n "$SHARE_TOKEN" ] || fail "the trip has a share token"
call GET "/api/trips/shared/$SHARE_TOKEN"
expect_status 200 "guest opens the link without signing in"
call GET "/api/trips/$TRIP_ID/track/summary?shareToken=$SHARE_TOKEN"
expect_ok "guest reads the route summary"
call GET "/api/trips/$TRIP_ID/markers?shareToken=$SHARE_TOKEN"
expect_ok "guest reads the markers"
call GET "/api/trips/$TRIP_ID/markers"
expect_status 404 "without the link the trip stays hidden"
call PUT "/api/trips/$TRIP_ID/access-level" '{"accessLevel":"Private"}' "$TOKEN"
expect_ok "make the trip private again"
call GET "/api/trips/shared/$SHARE_TOKEN"
expect_status 404 "the old link no longer works"

step "An administrator blocks the user"
admin_login
call PUT "/api/admin/users/$USER_ID/block" "" "$ADMIN_TOKEN"
expect_ok "block"
call GET /api/trips "" "$TOKEN"
expect_status 401 "the user's token is refused"
call POST /api/auth/login "{\"email\":\"$EMAIL\",\"password\":\"$PASSWORD\"}"
[ "${STATUS:0:1}" != "2" ] && pass "a blocked user cannot sign in (HTTP $STATUS)" || fail "a blocked user signed in"
call DELETE "/api/admin/users/$USER_ID/block" "" "$ADMIN_TOKEN"
expect_ok "unblock"
call GET /api/trips "" "$TOKEN"
expect_status 401 "a token issued before the block stays refused after unblocking"

printf '\n\033[32mSmoke test passed\033[0m: %d steps. Marker %s on trip %s.\n' "$STEP" "$MARKER_ID" "$TRIP_ID"
