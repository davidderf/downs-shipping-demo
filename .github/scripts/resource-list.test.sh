#!/usr/bin/env bash
# Usage: bash .github/scripts/resource-list.test.sh
# Checks the list built from the Terraform state, and that it never shows any other value from it.
set -u
SCRIPT="$(cd "$(dirname "$0")" && pwd)/resource-list.sh"

errors=$(mktemp)
trap 'rm -f "$errors"' EXIT

# resource <mode> <type> <name> [location]
resource() {
  printf '{"address": "%s.%s[\\"pat@example.com\\"]", "mode": "%s", "type": "%s", "name": "%s", "values": {%s "id": "/subscriptions/00000000-0000-0000-0000-000000000000", "contact_emails": ["pat@example.com"]}}' \
    "$2" "$3" "$1" "$2" "$3" "${4:+\"location\": \"$4\",}"
}

# state [resource...]
state() {
  local resources
  resources=$(printf '%s,' "$@")
  printf '{"format_version": "1.0", "values": {"outputs": {"email": {"value": "pat@example.com"}}, "root_module": {"resources": [%s]}}}' \
    "${resources%,}"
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

check app-budget-and-lookup 0 '| Terraform name | Type | Region |
| --- | --- | --- |
| `azurerm_linux_web_app.operations_api` | `azurerm_linux_web_app` | westus2 |
| `azurerm_consumption_budget_subscription.downs` | `azurerm_consumption_budget_subscription` | Whole subscription |' '' "$(state \
  "$(resource managed azurerm_linux_web_app operations_api westus2)" \
  "$(resource managed azurerm_consumption_budget_subscription downs)" \
  "$(resource data azurerm_resource_group downs westus2)")"

check other-resource-without-a-region 0 '| Terraform name | Type | Region |
| --- | --- | --- |
| `azurerm_mssql_firewall_rule.azure_services` | `azurerm_mssql_firewall_rule` | - |' '' \
  "$(state "$(resource managed azurerm_mssql_firewall_rule azure_services)")"

check only-a-lookup 0 'Terraform manages no resources.' '' \
  "$(state "$(resource data azurerm_resource_group downs westus2)")"
check empty-state 0 'Terraform manages no resources.' '' '{"format_version": "1.0"}'

not_a_state='The input is not a Terraform state in JSON format.'
check not-json 1 '' "$not_a_state" 'Error: pat@example.com is not allowed'
check broken-json 1 '' "$not_a_state" '{"format_version": "1.0", "email": "pat@example.com"'
check other-json 1 '' "$not_a_state" '{"email": "pat@example.com"}'
check empty 1 '' "$not_a_state" ''

exit $fail
