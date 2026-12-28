#!/usr/bin/env bash
# Usage: bash .github/scripts/apply-plan.test.sh
# Checks that apply-plan.sh applies the plan, and fails when it takes too long, after stopping
# Terraform but not the provider process that Terraform still needs.
# A fake terraform command stands in for the real one.
set -u
SCRIPT="$(cd "$(dirname "$0")" && pwd)/apply-plan.sh"

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
mkdir "$work/bin"
cat >"$work/bin/terraform" <<'FAKE'
#!/usr/bin/env bash
echo "$*" >>"$FAKE_LOG"
echo "output that could hold private values"
case $FAKE_MODE in
works) exit 0 ;;
fails)
  echo "Error: from Terraform" >&2
  exit 1
  ;;
slow)
  # The real Terraform runs its Azure provider as a second process, and needs it to stop cleanly
  (
    trap 'echo "provider was stopped too" >>"$FAKE_LOG"; exit 1' TERM
    for _ in $(seq 100); do sleep 0.1; done
  ) &
  provider=$!
  trap 'sleep 1; kill -KILL "$provider"; echo "stopped cleanly" >>"$FAKE_LOG"; exit 1' TERM
  ;;
stuck) trap '' TERM ;;
esac
for _ in $(seq 100); do sleep 0.1; done
echo "finished" >>"$FAKE_LOG"
FAKE
chmod +x "$work/bin/terraform"
export PATH="$work/bin:$PATH" FAKE_LOG="$work/log"

fail=0
# check <id> <fake mode> <time limit> <expected exit> <expected stderr> <expected log after the command>
check() {
  local id=$1 out err code log expected_log="-chdir=infrastructure apply -no-color my.tfplan"
  [ -z "$6" ] || expected_log+=$'\n'$6
  : >"$FAKE_LOG"
  out=$(FAKE_MODE=$2 APPLY_LIMIT_SECONDS=$3 APPLY_STOP_SECONDS=3 bash "$SCRIPT" my.tfplan 2>"$work/err")
  code=$?
  # Bash can add its own notice about the stopped command first
  err=$(tail -n 1 "$work/err")
  log=$(cat "$FAKE_LOG")
  if [ -z "$out" ] && [ "$code" = "$4" ] && [ "$err" = "$5" ] && [ "$log" = "$expected_log" ]; then
    echo "PASS: $id"
  else
    echo "FAIL: $id: stdout=[$out] exit=$code stderr=[$err] log=[$log]"
    fail=1
  fi
}

too_slow='Terraform did not finish within 1 seconds, so it was stopped.'
check works works 30 0 '' ''
check fails fails 30 1 'Error: from Terraform' ''
check too-slow slow 1 1 "$too_slow" 'stopped cleanly'
check does-not-stop stuck 1 1 "$too_slow" ''

exit $fail
