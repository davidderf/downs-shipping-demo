#!/usr/bin/env bash
# Usage: bash .github/scripts/needs-deploy.test.sh
# Checks when needs-deploy.sh asks for a deployment, using real commits in a temporary repo.
set -u
SCRIPT="$(cd "$(dirname "$0")" && pwd)/needs-deploy.sh"

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
cd "$work" || exit 1
git init --quiet
git config user.name "Pat Example"
git config user.email "pat@example.com"
git config commit.gpgsign false
git config core.autocrlf false

# commit <path> adds a line to the file, commits it and prints the commit
commit() {
  mkdir -p "$(dirname "$1")"
  echo change >>"$1"
  git add -- "$1"
  git commit --quiet -m "Change $1"
  git rev-parse HEAD
}

# Oldest first
code=$(commit src/app.cs)
docs=$(commit infrastructure/README.md)
newer_code=$(commit infrastructure/main.tf)
newer_docs=$(commit docs/guide.md)

# merge_pull_request <command that commits> puts the commit on a branch, merges it into the current
# branch and prints the merge commit
merge_pull_request() {
  git switch --quiet -c pull-request
  "$@" >/dev/null
  git switch --quiet -
  git merge --quiet --no-ff --no-edit pull-request >/dev/null
  git branch --quiet -d pull-request
  git rev-parse HEAD
}

merged_docs=$(merge_pull_request commit docs/guide.md)
merged_code=$(merge_pull_request commit infrastructure/main.tf)
merged_revert=$(merge_pull_request git revert --no-edit -m 1 "$merged_code")
merged_docs_after_revert=$(merge_pull_request commit docs/guide.md)
more_merged_docs=$(merge_pull_request commit infrastructure/README.md)
not_in_repo=1111111111111111111111111111111111111111

fail=0
# check <id> <expected stdout> <live API commit> <live web commit> <this commit>
check() {
  local id=$1 expected=$2 out code reason
  shift 2
  out=$(bash "$SCRIPT" "$@" 2>"$work/reason")
  code=$?
  reason=$(cat "$work/reason")
  if [ "$out" = "$expected" ] && [ "$code" = 0 ] && [ "$(grep -c . "$work/reason")" = 1 ]; then
    echo "PASS: $id ($reason)"
  else
    echo "FAIL: $id: stdout=[$out] exit=$code reason=[$reason]"
    fail=1
  fi
}

check nothing-live true '' '' "$code"
check api-unknown true '' "$code" "$docs"
check web-unknown true "$code" '' "$docs"
check web-is-setup-image true "$code" setup "$docs"
check live-commit-not-in-repo true "$not_in_repo" "$not_in_repo" "$docs"

check apps-differ true "$code" "$docs" "$docs"
check code-changed true "$docs" "$docs" "$newer_code"
check code-then-docs true "$docs" "$docs" "$newer_docs"
check only-docs false "$code" "$code" "$docs"
check already-live false "$code" "$code" "$code"
check merged-only-docs false "$newer_docs" "$newer_docs" "$merged_docs"
check merged-code true "$merged_docs" "$merged_docs" "$merged_code"

# The code change's deployment failed, so the version before it is still recorded as live
check code-reverted true "$merged_docs" "$merged_docs" "$merged_revert"
check code-reverted-with-docs-between true "$newer_docs" "$newer_docs" "$merged_revert"
check code-reverted-then-docs true "$newer_docs" "$newer_docs" "$merged_docs_after_revert"
check two-docs-merges-after-revert false "$merged_revert" "$merged_revert" "$more_merged_docs"

check both-newer false "$newer_code" "$newer_code" "$docs"
check api-newer false "$newer_code" "$code" "$docs"
check web-newer false "$code" "$newer_code" "$docs"
check web-newer-api-unknown false '' "$newer_code" "$docs"

exit $fail
