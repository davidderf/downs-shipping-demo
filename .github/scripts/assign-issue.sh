#!/usr/bin/env bash
# Usage: assign-issue.sh <issue-number> <login>
# Assigns an open GitHub issue with no assignee to <login>, in the current repository
# (GH_REPO, or the repository of the current directory). Otherwise changes nothing.
# On failure prints one line to stderr, after gh's own error if there is one, and exits 1.
set -u

if [ $# -ne 2 ] || [[ ! $1 =~ ^[0-9]+$ ]] || [ -z "$2" ]; then
  echo 'Usage: assign-issue.sh <issue-number> <login>' >&2
  exit 1
fi
number=$1
login=$2

if ! can_assign=$(gh api "repos/{owner}/{repo}/issues/$number" --jq '.state == "open" and (.assignees | length) == 0'); then
  echo "Could not read #$number" >&2
  exit 1
fi
if [ "$can_assign" != true ]; then
  echo "#$number is closed or already assigned; not changed"
  exit 0
fi

# GitHub answers with success even when it ignores a login that can't be assigned.
if ! is_assigned=$(gh api "repos/{owner}/{repo}/issues/$number/assignees" -f "assignees[]=$login" --jq '(.assignees | length) > 0') ||
  [ "$is_assigned" != true ]; then
  echo "Could not assign #$number to $login" >&2
  exit 1
fi
echo "Assigned #$number to $login"
