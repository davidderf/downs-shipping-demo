#!/usr/bin/env bash
# Usage: bash .github/scripts/needs-build.test.sh
# Checks which changed files make needs-build.sh ask for the build and tests.
set -u
SCRIPT="$(cd "$(dirname "$0")" && pwd)/needs-build.sh"

fail=0
# check <id> <expected stdout> [changed path...]
check() {
  local id=$1 expected=$2 out code
  shift 2
  out=$(if [ $# -gt 0 ]; then printf '%s\n' "$@"; fi | bash "$SCRIPT")
  code=$?
  if [ "$out" = "$expected" ] && [ "$code" = 0 ]; then
    echo "PASS: $id"
  else
    echo "FAIL: $id: stdout=[$out] exit=$code"
    fail=1
  fi
}

check docs-only false README.md docs/a.png
check docs-and-code true README.md src/App.tsx
check workflow true .github/workflows/build-and-test.yml
check docs-folder-in-src true src/docs/a.cs
check code-moved-to-docs true src/a.cs docs/a.cs
check no-changes true

exit $fail
