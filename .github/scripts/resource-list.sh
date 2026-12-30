#!/usr/bin/env bash
# Usage: terraform show -json | resource-list.sh
# Prints the resources that Terraform manages as Markdown that is safe to publish. The state can
# hold secrets and personal details, so this uses only each resource's type, name and region.
set -uo pipefail

# tr removes the Windows line endings that jq writes on Windows
if ! jq --null-input --raw-output '
  input
  | if has("format_version") then . else error end
  | [.values.root_module.resources[]? | select(.mode == "managed")]
  | if length == 0 then
      "Terraform manages no resources."
    else
      "| Terraform name | Type | Region |",
      "| --- | --- | --- |",
      # Only the budget covers the whole subscription. Others without a region belong to another resource
      (.[]
        | (if .type == "azurerm_consumption_budget_subscription" then "Whole subscription" else "-" end) as $no_region
        | "| `\(.type).\(.name)` | `\(.type)` | \(.values.location // $no_region) |")
    end
' 2>/dev/null | tr -d '\r'; then
  # The error from jq can quote the input, so it is not shown
  echo "The input is not a Terraform state in JSON format." >&2
  exit 1
fi
