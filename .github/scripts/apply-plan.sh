#!/usr/bin/env bash
# Usage: apply-plan.sh <plan file>
# Applies a Terraform plan without printing its output, which can hold secrets. Fails when it takes
# too long, while the deploy job still has time to put back the previous versions: GitHub skips
# those steps when the job itself reaches its limit.
set -uo pipefail

limit=${APPLY_LIMIT_SECONDS:-3600}
# After the limit, Terraform gets this long to save the state and unlock it
stop_limit=${APPLY_STOP_SECONDS:-300}

# --foreground: signal only Terraform. Its Azure provider runs as a second process, which Terraform
# needs to finish or cancel the current change and record it
timeout --foreground --kill-after="$stop_limit" "$limit" \
  terraform -chdir=infrastructure apply -no-color "$1" >/dev/null
result=$?
# 124: stopped when asked. 137: had to be killed
if [ "$result" = 124 ] || [ "$result" = 137 ]; then
  echo "Terraform did not finish within $limit seconds, so it was stopped." >&2
  exit 1
fi
exit "$result"
