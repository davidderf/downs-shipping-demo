#!/usr/bin/env bash
# Usage: bash .github/scripts/assign-issue.test.sh
# Runs assign-issue.sh against a fake gh on PATH. The fake logs its arguments, answers
# the read call with $FAKE_CAN_ASSIGN and the assign call with $FAKE_IS_ASSIGNED (the
# results of the script's --jq filters), and fails either call on request.
set -u
SCRIPT="$(cd "$(dirname "$0")" && pwd)/assign-issue.sh"
ROOT=$(mktemp -d)
mkdir "$ROOT/bin"
cat >"$ROOT/bin/gh" <<'EOF'
#!/usr/bin/env bash
printf '%s\n' "$*" >>"$FAKE_LOG"
if [[ $2 == */assignees ]]; then
  answer=$FAKE_IS_ASSIGNED exit_code=$FAKE_ASSIGN_EXIT
else
  answer=$FAKE_CAN_ASSIGN exit_code=$FAKE_READ_EXIT
fi
if [ "$exit_code" != 0 ]; then
  echo "gh: Not Found (HTTP 404)" >&2
  exit "$exit_code"
fi
printf '%s\n' "$answer"
EOF
chmod +x "$ROOT/bin/gh"
export PATH="$ROOT/bin:$PATH" FAKE_LOG="$ROOT/gh.log"

USAGE='Usage: assign-issue.sh <issue-number> <login>'
GH_ERROR='gh: Not Found (HTTP 404)'

# Sets up the fake for the next case: $1 is whether the issue is open with no assignee,
# $2 whether it has an assignee after the assign call.
fake_issue() {
  export FAKE_CAN_ASSIGN=$1 FAKE_IS_ASSIGNED=$2 FAKE_READ_EXIT=0 FAKE_ASSIGN_EXIT=0
}

fail=0
# check <id> <stdout> <stderr> <exit> <log check> -- <script args...>
# Log checks: "assign" (octocat assigned to issue 12), "no-assign", "empty" (gh not called).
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
    assign)
      [[ $log == *"/issues/12/assignees -f assignees[]=octocat"* ]] || problems+=" octocat not assigned"
      ;;
    no-assign) [[ $log == *"/issues/12 "* && $log != */assignees* ]] || problems+=" log=[$log]" ;;
    empty) [ -z "$log" ] || problems+=" gh was called" ;;
  esac
  if [ -z "$problems" ]; then echo "PASS: $id"; else echo "FAIL: $id:$problems"; fail=1; fi
}

fake_issue true true
check A1-assigns "Assigned #12 to octocat" "" 0 assign -- 12 octocat

fake_issue false true
check A2-closed-or-assigned "#12 is closed or already assigned; not changed" "" 0 no-assign -- 12 octocat

fake_issue true false
check A3-login-ignored "" "Could not assign #12 to octocat" 1 assign -- 12 octocat

fake_issue true true
export FAKE_READ_EXIT=1
check A4-read-fails "" "$GH_ERROR
Could not read #12" 1 no-assign -- 12 octocat

fake_issue true true
export FAKE_ASSIGN_EXIT=1
check A5-assign-fails "" "$GH_ERROR
Could not assign #12 to octocat" 1 assign -- 12 octocat

fake_issue true true
check A6-bad-number "" "$USAGE" 1 empty -- "#12" octocat
check A7-no-login "" "$USAGE" 1 empty -- 12
check A8-empty-login "" "$USAGE" 1 empty -- 12 ""

rm -rf "$ROOT"
exit $fail
