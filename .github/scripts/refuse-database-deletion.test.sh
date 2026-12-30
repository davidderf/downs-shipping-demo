#!/usr/bin/env bash
# Usage: bash .github/scripts/refuse-database-deletion.test.sh
# Checks which Terraform plans are refused, and that the reason never shows a value from the plan.
set -u
SCRIPT="$(cd "$(dirname "$0")" && pwd)/refuse-database-deletion.sh"

errors=$(mktemp)
trap 'rm -f "$errors"' EXIT

server='Microsoft.Sql/servers@2023-08-01'
database='Microsoft.Sql/servers/databases@2023-08-01'
firewall_rule='Microsoft.Sql/servers/firewallRules@2023-08-01'

# values [Azure type]
values() {
  printf '{%s"email": "pat@example.com", "id": "/subscriptions/00000000-0000-0000-0000-000000000000"}' \
    "${1:+\"type\": \"$1\", }"
}

# change <type> <name> <actions> [Azure type] [Azure type after the change]
# Like Terraform, gives a new resource no values from before, and a deleted one none from after
change() {
  local before after
  before=$(values "${4:-}")
  after=$(values "${5:-${4:-}}")
  [ "$3" != '["create"]' ] || before=null
  [ "$3" != '["delete"]' ] || after=null
  printf '{"address": "%s.%s[\\"pat@example.com\\"]", "mode": "managed", "type": "%s", "name": "%s", "index": "pat@example.com", "change": {"actions": %s, "before": %s, "after": %s}}' \
    "$1" "$2" "$1" "$2" "$3" "$before" "$after"
}

# plan <change...>
plan() {
  local changes
  changes=$(printf '%s,' "$@")
  printf '{"format_version": "1.2", "planned_values": {}, "variables": {"budget_alert_email": {"value": "pat@example.com"}}, "resource_changes": [%s]}' \
    "${changes%,}"
}

fail=0
# check <id> <expected exit> <expected stderr> <input>
check() {
  local id=$1 out err code
  out=$(printf '%s' "$4" | bash "$SCRIPT" 2>"$errors")
  code=$?
  err=$(cat "$errors")
  if [ "$code" = "$2" ] && [ -z "$out" ] && [ "$err" = "$3" ] &&
    ! printf '%s' "$err" | grep -Eq 'pat@example\.com|00000000-0000'; then
    echo "PASS: $id"
  else
    echo "FAIL: $id: exit=$code stdout=[$out] stderr=[$err]"
    fail=1
  fi
}

server_refused='Deployments may not delete azurerm_mssql_server.downs. Nothing in Azure was changed.'
database_refused='Deployments may not delete azapi_resource.database. Nothing in Azure was changed.'

check delete-database 1 "$database_refused" \
  "$(plan "$(change azapi_resource database '["delete"]' "$database")")"

for actions in '["delete", "create"]' '["create", "delete"]'; do
  check "replace-database $actions" 1 "$database_refused" \
    "$(plan "$(change azapi_resource database "$actions" "$database")")"
done

check replace-with-another-kind 1 "$database_refused" \
  "$(plan "$(change azapi_resource database '["delete", "create"]' "$database" "$firewall_rule")")"

check delete-each-kind 1 'Deployments may not delete azurerm_mssql_server.downs. Nothing in Azure was changed.
Deployments may not delete azurerm_mssql_database.downs. Nothing in Azure was changed.
Deployments may not delete azapi_resource.server. Nothing in Azure was changed.' "$(plan \
  "$(change azurerm_mssql_server downs '["delete"]')" \
  "$(change azurerm_mssql_database downs '["delete"]')" \
  "$(change azapi_resource server '["delete"]' "$server")")"

check renamed-resource 1 'Deployments may not delete azapi_resource.other. Nothing in Azure was changed.' "$(plan \
  "$(change azapi_resource other '["delete"]' "$database")" \
  "$(change azapi_resource database '["create"]' "$database")")"

check other-version-and-case 1 "$database_refused" \
  "$(plan "$(change azapi_resource database '["delete"]' 'microsoft.sql/Servers/Databases@2030-01-01')")"

# A "forget" makes Terraform stop managing the resource. Azure keeps it
check create-update-forget 0 '' "$(plan \
  "$(change azurerm_mssql_server downs '["update"]')" \
  "$(change azapi_resource database '["create"]' "$database")" \
  "$(change azapi_resource database '["update"]' "$database")" \
  "$(change azapi_resource database '["no-op"]' "$database")" \
  "$(change azapi_resource database '["forget"]' "$database")")"

check delete-other-resources 0 '' "$(plan \
  "$(change azurerm_mssql_firewall_rule azure_services '["delete"]')" \
  "$(change azurerm_key_vault downs '["delete"]')" \
  "$(change azapi_resource rule '["delete"]' "$firewall_rule")")"

check no-resources 0 '' '{"format_version": "1.2", "planned_values": {}}'

unreadable='The Terraform plan could not be checked for database deletions. Nothing in Azure was changed.'
check unknown-azapi-kind 1 "$unreadable" "$(plan "$(change azapi_resource database '["delete"]')")"
check not-json 1 "$unreadable" 'Error: pat@example.com is not allowed'
check broken-json 1 "$unreadable" '{"format_version": "1.2", "email": "pat@example.com"'
check other-json 1 "$unreadable" '{"email": "pat@example.com"}'
check empty 1 "$unreadable" ''
check state 1 "$unreadable" '{"format_version": "1.0", "values": {"root_module": {}}}'
check changes-not-a-list 1 "$unreadable" \
  '{"format_version": "1.2", "planned_values": {}, "resource_changes": "pat@example.com"}'
check no-change 1 "$unreadable" \
  "$(plan '{"mode": "managed", "type": "azurerm_mssql_server", "name": "downs"}')"
check no-actions 1 "$unreadable" \
  "$(plan '{"mode": "managed", "type": "azurerm_mssql_server", "name": "downs", "change": {}}')"
check no-type 1 "$unreadable" \
  "$(plan '{"mode": "managed", "name": "downs", "change": {"actions": ["delete"]}}')"
check no-mode 1 "$server_refused" \
  "$(plan '{"type": "azurerm_mssql_server", "name": "downs", "change": {"actions": ["delete"]}}')"

exit $fail
