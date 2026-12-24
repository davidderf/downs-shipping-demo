#!/usr/bin/env bash
# Usage: commits-list-test.sh '<command that prints the ## Commits subjects>'
# Builds a throwaway repo where local main is stale (case 1) and missing (case 2),
# runs the command on a feature branch that merged origin/main, and checks the output
# is exactly the branch's own non-merge subjects, oldest first, without the "#<issue> " prefix, as "- " bullets.
set -u
CMD="$1"
EXPECTED=$'- feature: Add patient export button\n- bug: Fix export button disabled after refresh\n- task: Rename export helper'
ROOT=$(mktemp -d)
git init -q --bare -b main "$ROOT/origin.git"
git clone -q "$ROOT/origin.git" "$ROOT/dev" 2>/dev/null
git clone -q "$ROOT/origin.git" "$ROOT/other" 2>/dev/null
c() { git -C "$1" -c user.name=t -c user.email=t@example.com commit -q --allow-empty -m "$2"; }
c "$ROOT/dev" "task: Initial commit"; git -C "$ROOT/dev" push -q origin main
git -C "$ROOT/dev" switch -q -c feature/12-patient-export
c "$ROOT/dev" "#12 feature: Add patient export button"
git -C "$ROOT/other" pull -q origin main
c "$ROOT/other" "#31 bug: Fix reminder sent twice for same visit"
c "$ROOT/other" "task: Remove unused export helper"
git -C "$ROOT/other" push -q origin main
git -C "$ROOT/dev" fetch -q origin
git -C "$ROOT/dev" -c user.name=t -c user.email=t@example.com merge -q --no-edit origin/main
c "$ROOT/dev" "#12 bug: Fix export button disabled after refresh"
c "$ROOT/dev" "task: Rename export helper"
fail=0
check() {
  actual=$(cd "$ROOT/dev" && bash -c "$CMD" 2>/dev/null)
  if [ "$actual" = "$EXPECTED" ]; then echo "PASS: $1"; else echo "FAIL: $1"; echo "$actual" | sed 's/^/    /'; fail=1; fi
}
check "local main is stale"
git -C "$ROOT/dev" branch -q -D main
check "no local main"
rm -rf "$ROOT"
exit $fail
