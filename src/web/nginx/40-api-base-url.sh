#!/bin/sh
# Run by the nginx image before it starts (every executable *.sh in /docker-entrypoint.d).
# Writes the API address from API_BASE_URL into appsettings.json, which the client reads on start.
set -eu

: "${API_BASE_URL:?API_BASE_URL must be set, for example http://localhost:5183}"

case "$API_BASE_URL" in
  http://* | https://*) ;;
  *) echo "API_BASE_URL must start with http:// or https://" >&2; exit 1 ;;
esac

case "$API_BASE_URL" in
  *\"* | *\\* | *" "*) echo "API_BASE_URL must not contain quotes, backslashes or spaces" >&2; exit 1 ;;
esac

file=/usr/share/nginx/html/appsettings.json
printf '{\n  "Api": {\n    "BaseUrl": "%s"\n  }\n}\n' "$API_BASE_URL" > "$file"

# Compressed copies made at publish time would still hold the old address.
rm -f "$file.gz" "$file.br"

echo "Web client configured to call the API at $API_BASE_URL"
