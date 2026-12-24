#!/usr/bin/env bash
# Usage: status-for-event.sh (reads the event from environment variables)
# Decides whether a created ref moves its issue to In progress. Prints
# "<issue><TAB>In progress" for a new branch named for an issue, or nothing otherwise.
# Always exits 0.
# Environment: EVENT_NAME, REF_TYPE, BRANCH. BRANCH comes from whoever pushed it: it is
# only matched against a pattern, never run.
set -u

[[ ${BRANCH:-} =~ ^(feature|bug|hotfix|spike|chore)/([0-9]+)- ]] || exit 0
issue=${BASH_REMATCH[2]}

[ "${EVENT_NAME:-}" = create ] && [ "${REF_TYPE:-}" = branch ] && printf '%s\tIn progress\n' "$issue"
exit 0
