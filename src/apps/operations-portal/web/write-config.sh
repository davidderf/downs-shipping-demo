#!/bin/sh
# Run by the nginx image at startup, so one image works in every environment.
# The strict pattern also keeps the value safe to place inside JavaScript. grep checks each
# line separately, so tr turns a line break into a space, which the pattern rejects.
set -eu

if ! printf '%s' "${API_BASE_URL:-}" | tr '\n' ' ' | grep -Eq '^https?://[A-Za-z0-9.:-]+/?$'; then
  echo "API_BASE_URL must be the API's address, such as https://api.example.com" >&2
  exit 1
fi

echo "window.downsConfig = { apiBaseUrl: '$API_BASE_URL' }" >/usr/share/nginx/html/config.js
