#!/usr/bin/env bash
# Usage: bash .github/scripts/set-issue-status.test.sh
# Runs set-issue-status.sh against a fake gh on PATH. The fake logs its arguments,
# answers the read call with $FAKE_READ_OUT, and fails either call on request.
set -u
SCRIPT="$(cd "$(dirname "$0")" && pwd)/set-issue-status.sh"
ROOT=$(mktemp -d)
mkdir "$ROOT/bin"
cat >"$ROOT/bin/gh" <<'EOF'
#!/usr/bin/env bash
printf '%s\n' "$*" >>"$FAKE_LOG"
for arg in "$@"; do
  if [[ $arg == *mutation* ]]; then
    [ -n "${FAKE_SET_ERR:-}" ] && printf '%s\n' "$FAKE_SET_ERR" >&2
    exit "${FAKE_SET_EXIT:-0}"
  fi
done
[ -n "${FAKE_READ_OUT:-}" ] && printf '%s\n' "$FAKE_READ_OUT"
[ -n "${FAKE_READ_ERR:-}" ] && printf '%s\n' "$FAKE_READ_ERR" >&2
exit "${FAKE_READ_EXIT:-0}"
EOF
chmod +x "$ROOT/bin/gh"
export PATH="$ROOT/bin:$PATH" FAKE_LOG="$ROOT/gh.log"

T=$'\t'
STATUSES="STATUS${T}S_draft${T}Draft
STATUS${T}S_backlog${T}Backlog
STATUS${T}S_todo${T}Todo
STATUS${T}S_prog${T}In progress
STATUS${T}S_rev${T}In review
STATUS${T}S_done${T}Done
STATUS${T}S_np${T}Not planned
STATUS${T}S_dup${T}Duplicate"
USAGE='Usage: set-issue-status.sh <issue-number> "<status name>"'

# Sets up the fake for the next case: $1 is the issue's current status name (may be empty),
# $2 its state (OPEN by default, or CLOSED).
fake_issue() {
  unset FAKE_READ_ERR FAKE_READ_EXIT FAKE_SET_ERR FAKE_SET_EXIT
  export FAKE_READ_OUT="ISSUE${T}I_12${T}${2:-OPEN}${T}$1
$STATUSES"
}

fail=0
# check <id> <stdout> <stderr> <exit> <log check> -- <script args...>
# Log checks: "set:<status id>" (a mutation for I_12 with that status), "no-mutation", "empty" (gh not called).
check() {
  local id=$1 want_out=$2 want_err=$3 want_exit=$4 log_check=$5
  shift 6
  : >"$FAKE_LOG"
  local out err code log problems=""
  out=$(bash "$SCRIPT" "$@" 2>"$ROOT/stderr")
  code=$?
  err=$(<"$ROOT/stderr")
  log=$(<"$FAKE_LOG")
  [ "$out" = "$want_out" ] || problems+=" stdout=[$out]"
  [ "$err" = "$want_err" ] || problems+=" stderr=[$err]"
  [ "$code" = "$want_exit" ] || problems+=" exit=$code"
  case $log_check in
    set:*)
      [[ $log == *mutation* && $log == *issueId=I_12* && $log == *"statusId=${log_check#set:}"* ]] ||
        problems+=" no mutation setting ${log_check#set:}"
      ;;
    no-mutation) [[ $log != *mutation* ]] || problems+=" unexpected mutation" ;;
    empty) [ -z "$log" ] || problems+=" gh was called" ;;
  esac
  if [ -z "$problems" ]; then echo "PASS: $id"; else echo "FAIL: $id:$problems"; fail=1; fi
}

fake_issue "Backlog"
check T1 "Set #12 to In progress" "" 0 set:S_prog -- 12 "In progress"

fake_issue "In progress"
check T2 "Set #12 to In review" "" 0 set:S_rev -- 12 "in Review"

fake_issue "Done"
check T3 "#12 is already Done" "" 0 no-mutation -- 12 "Done"

fake_issue "Backlog"
check T4 "" "Status \"Shipped\" not found. This repository's statuses: Draft, Backlog, Todo, In progress, In review, Done, Not planned, Duplicate" 1 no-mutation -- 12 "Shipped"

fake_issue "Backlog"
export FAKE_READ_OUT="ISSUE${T}I_12${T}OPEN${T}Backlog"
check T5 "" 'Status "Done" not found. This repository has no issue statuses.' 1 no-mutation -- 12 "Done"

fake_issue "Backlog"
check T6 "" "$USAGE" 1 empty -- "#12" "Done"

fake_issue "Backlog"
check T7 "" "$USAGE" 1 empty -- 12

fake_issue "Backlog"
export FAKE_READ_OUT="" FAKE_READ_EXIT=1 FAKE_READ_ERR="To get started with GitHub CLI, please run:  gh auth login"
check T8 "" "Could not read #12: To get started with GitHub CLI, please run:  gh auth login" 1 no-mutation -- 12 "Done"

fake_issue "In progress"
export FAKE_SET_EXIT=1 FAKE_SET_ERR="GraphQL: Resource not accessible by integration (setIssueStatus)"
check T9 "" "Could not set #12 to In review: GraphQL: Resource not accessible by integration (setIssueStatus)" 1 set:S_rev -- 12 "In review"

fake_issue ""
check T10 "Set #12 to In progress" "" 0 set:S_prog -- 12 "In progress"

fake_issue "In review"
check T11 "#12 is already In review; not changed" "" 0 no-mutation -- 12 "In progress"

fake_issue "Done"
check T12 "#12 is already Done; not changed" "" 0 no-mutation -- 12 "In progress"

fake_issue "Not planned"
check T13 "#12 is already Not planned; not changed" "" 0 no-mutation -- 12 "In review"

fake_issue "" CLOSED
check T14 "#12 is closed; not changed" "" 0 no-mutation -- 12 "In progress"

fake_issue "" CLOSED
check T15 "Set #12 to Done" "" 0 set:S_done -- 12 "Done"

rm -rf "$ROOT"
exit $fail
