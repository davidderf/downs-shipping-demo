#!/usr/bin/env bash
# Usage: bash .github/scripts/status-for-event.test.sh
# Checks which issue and status status-for-event.sh picks when a branch or tag is created.
set -u
SCRIPT="$(cd "$(dirname "$0")" && pwd)/status-for-event.sh"
ROOT=$(mktemp -d)
cd "$ROOT" || exit 1
T=$'\t'

# Resets the environment to the creation of branch $1.
create_event() {
  export EVENT_NAME=create REF_TYPE=branch BRANCH=$1
}

fail=0
# check <id> <expected stdout>
check() {
  local out code
  out=$(bash "$SCRIPT")
  code=$?
  if [ "$out" = "$2" ] && [ "$code" = 0 ]; then
    echo "PASS: $1"
  else
    echo "FAIL: $1: stdout=[$out] exit=$code"
    fail=1
  fi
}

create_event feature/12-export-visit-report
check E1 "12${T}In progress"

create_event bug/15-retry-loop
check E2-bug "15${T}In progress"
create_event hotfix/15-retry-loop
check E2-hotfix "15${T}In progress"
create_event spike/17-evaluate-queue
check E2-spike "17${T}In progress"
create_event chore/16-bump-prettier
check E2-chore "16${T}In progress"

create_event chore/bump-prettier
check E3 ""

create_event main
check E4-main ""
create_event release/12-cut
check E4-release ""
create_event feature/12
check E4-no-slug ""

create_event feature/12-export-visit-report
export REF_TYPE=tag
check E5 ""

create_event feature/12-export-visit-report
export EVENT_NAME=push
check E15 ""

create_event 'feature/12-x$(touch pwned)'
check E14 "12${T}In progress"
if [ -e pwned ]; then
  echo "FAIL: E14: branch name was run as a command"
  fail=1
fi

cd / && rm -rf "$ROOT"
exit $fail
