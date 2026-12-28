#!/usr/bin/env bash
# Usage: terraform show -json <plan file> | plan-summary.sh
# Prints the planned changes as Markdown that is safe to publish. A plan can hold secrets and
# personal details, so this uses only each resource's type, name and action. It leaves out the
# address, which can include a value (e.g., name["pat@example.com"]).
set -uo pipefail

# tr removes the Windows line endings that jq writes on Windows
if ! jq --null-input --raw-output '
  def count($action): map(select(.actions | index($action))) | length;

  input
  | if has("format_version") then . else error end
  | [
      .resource_changes[]?
      | select(.mode == "managed" and .change.actions != ["no-op"])
      | { name: "\(.type).\(.name)", actions: .change.actions }
    ]
  | if length == 0 then
      "No changes to Azure resources."
    else
      "**\(count("create")) to add, \(count("update")) to change, \(count("delete")) to destroy**",
      "",
      "| Terraform name | Action |",
      "| --- | --- |",
      (.[] | "| `\(.name)` | \(if .actions | length == 2 then "replace" else .actions[0] end) |")
    end
' 2>/dev/null | tr -d '\r'; then
  # The error from jq can quote the input, so it is not shown
  echo "The input is not a Terraform plan in JSON format." >&2
  exit 1
fi
