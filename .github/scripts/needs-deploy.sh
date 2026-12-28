#!/usr/bin/env bash
# Usage: needs-deploy.sh <live API commit> <live web commit> <this commit>
# Prints "true" when this commit should be deployed and "false" when it shouldn't, with the
# reason on stderr. Pass an empty string for an app that isn't live or whose commit is unknown.
# Comparing with what is live, not with the previous merge, means that the next run picks up a
# failed or skipped deployment.
set -uo pipefail
SCRIPTS="$(cd "$(dirname "$0")" && pwd)"

live_api=$1
live_web=$2
this_commit=$3

# decide <true|false> <reason>
decide() {
  echo "$2" >&2
  echo "$1"
  exit 0
}

# A full commit ID, so that the "setup" image tag is never read as a branch or tag name
is_known() {
  [[ $1 =~ ^[0-9a-f]{40}$ ]] && git cat-file -e "$1^{commit}" 2>/dev/null
}

is_newer() {
  is_known "$1" && [ "$1" != "$this_commit" ] && git merge-base --is-ancestor "$this_commit" "$1"
}

# Checked first, so that re-running an old workflow never puts an older version live
if is_newer "$live_api" || is_newer "$live_web"; then
  decide false "Not deploying: a newer version is already live."
fi
if ! is_known "$live_api" || ! is_known "$live_web"; then
  decide true "Deploying: an app isn't live yet, or its live version is unknown."
fi
if [ "$live_api" != "$live_web" ]; then
  decide true "Deploying: the live apps come from different commits."
fi
if [ "$live_api" = "$this_commit" ]; then
  decide false "Not deploying: this version is already live."
fi

# Looks at each merge, not only at the overall difference. A code change that was reverted leaves no
# difference, but its failed deployment may have left its Azure settings live.
needs_build=$(git log --first-parent -m --name-only --no-renames --format= "$live_api..$this_commit" |
  bash "$SCRIPTS/needs-build.sh")
if [ "$needs_build" = false ]; then
  decide false "Not deploying: only documentation changed since the live version."
fi
decide true "Deploying: code changed since the live version."
