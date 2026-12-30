#!/usr/bin/env bash
# Usage: terraform show -json <plan file> | refuse-database-deletion.sh
# Fails when the plan would delete or replace a SQL server or database, or can't be checked. It goes
# by the kind of Azure resource, so renaming a resource in Terraform doesn't avoid it. A plan can
# hold secrets and personal details, so this prints only a refused resource's type and name.
set -uo pipefail

# tr removes the Windows line endings that jq writes on Windows
if ! refused=$(jq --null-input --raw-output '
  def is_protected:
    if .type == "azapi_resource" then
      # The type looks like Microsoft.Sql/servers/databases@2023-08-01. Without one, split fails
      .change.before.type | split("@")[0] | ascii_downcase
      | . == "microsoft.sql/servers" or . == "microsoft.sql/servers/databases"
    else
      .type == "azurerm_mssql_server" or .type == "azurerm_mssql_database"
    end;

  input
  # A Terraform state has a format_version too, but only a plan has planned_values
  | if has("format_version") and has("planned_values") then . else error end
  # Terraform leaves out resource_changes when there are none
  | (.resource_changes // [])[]
  | if (.type | type) == "string" and (.change.actions | type) == "array" then . else error end
  | select(.mode != "data" and (.change.actions | index("delete")) and is_protected)
  | "\(.type).\(.name)"
' 2>/dev/null | tr -d '\r'); then
  # The error from jq can quote the input, so it is not shown
  echo "The Terraform plan could not be checked for database deletions. Nothing in Azure was changed." >&2
  exit 1
fi

[ -n "$refused" ] || exit 0
while IFS= read -r resource; do
  echo "Deployments may not delete $resource. Nothing in Azure was changed." >&2
done <<<"$refused"
exit 1
