#!/usr/bin/env bash
# Usage: container.test.sh <image>
# Checks the built page image: requested URLs must not reach its logs.
set -u
image=$1

fail=0
# check <id> <expected> <actual>
check() {
  if [ "$2" = "$3" ]; then
    echo "PASS: $1"
  else
    echo "FAIL: $1: expected=[$2] actual=[$3]"
    fail=1
  fi
}

container=$(docker run -d -p 127.0.0.1::8080 -e API_BASE_URL=https://api.example.com "$image") || exit 1
trap 'docker rm -f "$container" >/dev/null' EXIT
address=http://$(docker port "$container" 8080)
curl -s -o /dev/null --retry 20 --retry-connrefused --retry-all-errors --retry-delay 1 "$address/"

# request <path>: prints the status code
request() {
  curl -s -o /dev/null -w '%{http_code}' --path-as-is "$address$1?marker=do-not-log"
}

check page 200 "$(request /)"
check folder 403 "$(request /assets/)"
check missing-file 404 "$(request /missing)"
check path-below-a-file 404 "$(request /index.html/below)"
check invalid-url 400 "$(request /%00)"
check no-url-in-logs 0 "$(docker logs "$container" 2>&1 | grep -c do-not-log)"

exit $fail
