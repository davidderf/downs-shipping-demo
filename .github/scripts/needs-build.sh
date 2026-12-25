#!/usr/bin/env bash
# Usage: git diff --name-only --no-renames <base> HEAD | needs-build.sh
# Prints "false" when every changed file is documentation (Markdown or under docs/), so
# the build and tests can be skipped. Prints "true" otherwise, and when no file is listed.
set -u

changed=$(cat)
while IFS= read -r path; do
  case $path in
    docs/* | *.md) ;;
    *)
      echo true
      exit 0
      ;;
  esac
done <<<"$changed"
echo false
