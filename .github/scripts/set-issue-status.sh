#!/usr/bin/env bash
# Usage: set-issue-status.sh <issue-number> "<status name>"
# Sets a GitHub issue's built-in Status in the current repository (GH_REPO, or the
# repository of the current directory). Statuses are looked up by name, ignoring case,
# because their IDs differ in each repository.
# Statuses only move forward: none/Draft/Backlog/Todo, then In progress, then In review,
# then Done. Not planned and Duplicate are final, and a closed issue only moves to Done,
# so a branch never reopens an issue. A move that is not forward changes nothing.
# Prints one line: "Set #N to S", "#N is already S", "#N is already C; not changed",
# or "#N is closed; not changed".
# On failure prints one line to stderr and exits 1.
set -u

if [ $# -ne 2 ] || [[ ! $1 =~ ^[0-9]+$ ]] || [ -z "$2" ]; then
  echo 'Usage: set-issue-status.sh <issue-number> "<status name>"' >&2
  exit 1
fi
number=$1
wanted=$2

errors=$(mktemp)
trap 'rm -f "$errors"' EXIT
gh_error() {
  local message
  message=$(<"$errors")
  echo "${message//$'\n'/ }"
}

# macOS ships bash 3.2, which has no ${var,,}.
lower() {
  printf %s "$1" | tr "[:upper:]" "[:lower:]"
}

rank() {
  case $(lower "$1") in
    "in progress") echo 1 ;;
    "in review") echo 2 ;;
    done) echo 3 ;;
    "not planned" | duplicate) echo 4 ;;
    *) echo 0 ;;
  esac
}

read_query='query($owner: String!, $name: String!, $number: Int!) {
  repository(owner: $owner, name: $name) {
    issue(number: $number) { id state status { name } }
    planningStatuses(first: 50) { nodes { id name } }
  }
}'
read_jq='.data.repository | "ISSUE\t\(.issue.id)\t\(.issue.state)\t\(.issue.status.name // "")", (.planningStatuses.nodes[] | "STATUS\t\(.id)\t\(.name)")'

if ! data=$(gh api graphql -F owner='{owner}' -F name='{repo}' -F number="$number" -f query="$read_query" --jq "$read_jq" 2>"$errors"); then
  echo "Could not read #$number: $(gh_error)" >&2
  exit 1
fi

issue_id=""
issue_state=""
current=""
status_ids=()
status_names=()
# ISSUE lines carry the issue's state then its status; STATUS lines carry a status name.
while IFS=$'\t' read -r kind node_id state_or_name status_name; do
  case $kind in
    ISSUE) issue_id=$node_id issue_state=$state_or_name current=$status_name ;;
    STATUS) status_ids+=("$node_id") status_names+=("$state_or_name") ;;
  esac
done <<<"$data"

target=-1
for i in "${!status_names[@]}"; do
  [ "$(lower "${status_names[i]}")" = "$(lower "$wanted")" ] && target=$i
done
if [ "$target" -lt 0 ]; then
  if [ ${#status_names[@]} -eq 0 ]; then
    echo "Status \"$wanted\" not found. This repository has no issue statuses." >&2
  else
    printf -v list '%s, ' "${status_names[@]}"
    echo "Status \"$wanted\" not found. This repository's statuses: ${list%, }" >&2
  fi
  exit 1
fi
status=${status_names[target]}

if [ "$(lower "$current")" = "$(lower "$status")" ]; then
  echo "#$number is already $status"
  exit 0
fi
if [ "$issue_state" = CLOSED ] && [ "$(rank "$status")" -ne 3 ]; then
  echo "#$number is closed; not changed"
  exit 0
fi
if [ "$(rank "$status")" -le "$(rank "$current")" ]; then
  echo "#$number is already $current; not changed"
  exit 0
fi

set_query='mutation($issueId: ID!, $statusId: ID!) {
  setIssueStatus(input: { issueId: $issueId, statusId: $statusId }) { issue { id } }
}'
if ! gh api graphql -f query="$set_query" -f issueId="$issue_id" -f statusId="${status_ids[target]}" >/dev/null 2>"$errors"; then
  echo "Could not set #$number to $status: $(gh_error)" >&2
  exit 1
fi
echo "Set #$number to $status"
