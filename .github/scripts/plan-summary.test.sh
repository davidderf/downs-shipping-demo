#!/usr/bin/env bash
# Usage: bash .github/scripts/plan-summary.test.sh
# Checks the text built from a Terraform plan, and that it never shows a value from the plan.
set -u
SCRIPT="$(cd "$(dirname "$0")" && pwd)/plan-summary.sh"

errors=$(mktemp)
trap 'rm -f "$errors"' EXIT

private_values='{"email": "pat@example.com", "id": "/subscriptions/00000000-0000-0000-0000-000000000000"}'

# change <mode> <type> <name> <actions>
change() {
  printf '{"address": "%s.%s[\\"pat@example.com\\"]", "mode": "%s", "type": "%s", "name": "%s", "index": "pat@example.com", "change": {"actions": %s, "before": %s, "after": %s}}' \
    "$2" "$3" "$1" "$2" "$3" "$4" "$private_values" "$private_values"
}

# plan [change...]
plan() {
  local changes
  changes=$(printf '%s,' "$@")
  printf '{"format_version": "1.2", "variables": {"budget_alert_email": {"value": "pat@example.com"}}, "output_changes": {"id": {"after": %s}}, "resource_changes": [%s]}' \
    "$private_values" "${changes%,}"
}

fail=0
# check <id> <expected exit> <expected stdout> <expected stderr> <input>
check() {
  local id=$1 expected_code=$2 expected_out=$3 expected_err=$4 out err code
  out=$(printf '%s' "$5" | bash "$SCRIPT" 2>"$errors")
  code=$?
  err=$(cat "$errors")
  if [ "$code" = "$expected_code" ] && [ "$out" = "$expected_out" ] && [ "$err" = "$expected_err" ] &&
    ! printf '%s' "$out$err" | grep -Eq 'pat@example\.com|00000000-0000'; then
    echo "PASS: $id"
  else
    echo "FAIL: $id: exit=$code stdout=[$out] stderr=[$err]"
    fail=1
  fi
}

heading='| Terraform name | Action |
| --- | --- |'

check create-update-delete 0 "**1 to add, 1 to change, 1 to destroy**

$heading
| \`azurerm_service_plan.downs\` | create |
| \`azurerm_linux_web_app.operations_api\` | update |
| \`azurerm_container_app.operations_web\` | delete |" '' "$(plan \
  "$(change managed azurerm_service_plan downs '["create"]')" \
  "$(change managed azurerm_linux_web_app operations_api '["update"]')" \
  "$(change managed azurerm_container_app operations_web '["delete"]')")"

for actions in '["delete", "create"]' '["create", "delete"]'; do
  check "replace $actions" 0 "**1 to add, 0 to change, 1 to destroy**

$heading
| \`azurerm_service_plan.downs\` | replace |" '' \
    "$(plan "$(change managed azurerm_service_plan downs "$actions")")"
done

check unchanged-and-lookups 0 'No changes to Azure resources.' '' "$(plan \
  "$(change managed azurerm_service_plan downs '["no-op"]')" \
  "$(change data azurerm_resource_group downs '["read"]')")"

check no-resources 0 'No changes to Azure resources.' '' '{"format_version": "1.2"}'

not_a_plan='The input is not a Terraform plan in JSON format.'
check not-json 1 '' "$not_a_plan" 'Error: pat@example.com is not allowed'
check broken-json 1 '' "$not_a_plan" '{"format_version": "1.2", "email": "pat@example.com"'
check other-json 1 '' "$not_a_plan" '{"email": "pat@example.com"}'
check empty 1 '' "$not_a_plan" ''

exit $fail
