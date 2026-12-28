#!/usr/bin/env bash
# Usage: bash .github/scripts/deploy-apps.test.sh
# Checks deploying, restoring and reading the live versions against fake Azure apps: az, curl,
# dotnet and sleep are fakes, and git works on a temporary repo.
set -u
SCRIPT="$(cd "$(dirname "$0")" && pwd)/deploy-apps.sh"

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
mkdir "$work/bin" "$work/repo"
export STATE="$work/state"

# The state folder holds what is live, one file each: api (the commit the API answers with),
# api_tag, web_image. A missing file means that the app doesn't exist. "changes" lists every
# change made in Azure, in order.
cat >"$work/bin/az" <<'FAKE'
#!/usr/bin/env bash
subscription=/subscriptions/00000000-0000-0000-0000-000000000000
api="--resource-group test-rg --name test-api"
web="--resource-group test-rg --name test-web"
if [ "${AZ_SIGNED_OUT:-}" = yes ]; then
  echo "ERROR: Please run 'az login' to set up an account." >&2
  exit 1
fi
[[ " $* " == *" --output none "* || " $* " == *" --output tsv "* ]] || echo "{\"id\": \"$subscription\"}"
case "$*" in
"webapp list --resource-group test-rg "*test-api*tags.commit*)
  cat "$STATE/api_tag" 2>/dev/null
  exit 0
  ;;
"containerapp list --resource-group test-rg "*test-web*image*)
  cat "$STATE/web_image" 2>/dev/null
  exit 0
  ;;
"webapp deploy $api --type zip --async true "*)
  [ "${UPLOAD_FAILS:-}" != yes ] || exit 1
  while [ "$1" != --src-path ]; do shift; done
  echo "upload $(cat "$2")" >>"$STATE/changes"
  [ "${API_STUCK:-}" = yes ] || cp "$2" "$STATE/api"
  ;;
"webapp show $api --query id "*)
  echo "$subscription/test-api"
  ;;
"tag update --resource-id $subscription/test-api --operation Merge --tags commit="*)
  tag=${8#commit=}
  echo "tag $tag" >>"$STATE/changes"
  echo "$tag" >"$STATE/api_tag"
  ;;
"containerapp update $web --image "*)
  echo "image $8" >>"$STATE/changes"
  echo "$8" >"$STATE/web_image"
  ;;
"containerapp show $web --query "*latestRevisionName*latestReadyRevisionName*)
  echo "${WEB_READY:-true}"
  ;;
*)
  echo "unexpected: az $*" >&2
  exit 64
  ;;
esac
FAKE

cat >"$work/bin/curl" <<'FAKE'
#!/usr/bin/env bash
case "${!#}" in
https://api.test/api/commit-version)
  slow_answers=$(cat "$STATE/slow_answers" 2>/dev/null || echo 0)
  if [ "${API_STATUS:-200}" != 200 ]; then
    printf '<html>Error</html>\n%s' "$API_STATUS"
  elif [ "$slow_answers" -gt 0 ]; then
    echo $((slow_answers - 1)) >"$STATE/slow_answers"
    printf '{"commit":"%s"}\n200' "$(cat "$STATE/api_tag")"
  else
    printf '{"commit":"%s"}\n200' "$(cat "$STATE/api")"
  fi
  ;;
https://web.test) printf '%s' "${WEB_STATUS:-200}" ;;
*)
  echo "unexpected: curl $*" >&2
  exit 64
  ;;
esac
FAKE

# Writes the commit it was run in to the ZIP, so a test can tell which code was built
cat >"$work/bin/dotnet" <<'FAKE'
#!/usr/bin/env bash
commit=$(git rev-parse HEAD)
# With this set, Git Bash gives Windows programs a /tmp path that they can't find
[ -z "${MSYS_NO_PATHCONV:-}" ] || exit 64
[ "$1 $2" = "publish src/apps/operations-portal/api" ] && [ -d "$2" ] || exit 64
[[ " $* " == *" -p:SourceRevisionId=$commit "* ]] || exit 64
zip=${!#}
zip=${zip#-p:DeploymentZip=}
echo "$commit" >"$zip"
echo "Build output"
FAKE

printf '#!/usr/bin/env bash\n' >"$work/bin/sleep"
chmod +x "$work/bin/"*
export PATH="$work/bin:$PATH"

cd "$work/repo" || exit 1
git init --quiet
git config user.name "Pat Example"
git config user.email "pat@example.com"
git config commit.gpgsign false
git config core.autocrlf false
mkdir -p src/apps/operations-portal/api
commit() {
  echo change >>src/apps/operations-portal/api/app.cs
  git add -A
  git commit --quiet -m "Change the API"
  git rev-parse HEAD
}
old=$(commit)
new=$(commit)
old_image=ghcr.io/example/web:$old
new_image=ghcr.io/example/web:$new
echo "$new" >"$work/new.zip"

export RESOURCE_GROUP=test-rg API_NAME=test-api WEB_NAME=test-web
export API_URL=https://api.test WEB_URL=https://web.test

# live_versions <API commit> <API tag> <web image>: an empty value means that it doesn't exist
live_versions() {
  rm -rf "$STATE"
  mkdir "$STATE"
  touch "$STATE/changes"
  [ -z "$1" ] || echo "$1" >"$STATE/api"
  [ -z "$2" ] || echo "$2" >"$STATE/api_tag"
  [ -z "$3" ] || echo "$3" >"$STATE/web_image"
}

fail=0
# check <id> <expected exit> <expected changes> <text expected on stderr> [VAR=value...] -- <args>
check() {
  local id=$1 expected_code=$2 expected_changes=$3 expected_text=$4 out err code changes
  local settings=()
  shift 4
  while [ "$1" != -- ]; do
    settings+=("$1")
    shift
  done
  shift
  out=$(env "${settings[@]}" bash "$SCRIPT" "$@" 2>"$work/err")
  code=$?
  err=$(cat "$work/err")
  changes=$(cat "$STATE/changes")
  if [ "$code" = "$expected_code" ] && [ "$changes" = "$expected_changes" ] &&
    [[ $err == *"$expected_text"* ]] && [[ $err != *unexpected:* ]] &&
    [[ $out != *00000000-0000-0000-0000-000000000000* ]] &&
    [ "$out" = "${expected_out-$out}" ] && [ "$(git worktree list | wc -l)" -eq 1 ]; then
    echo "PASS: $id"
  else
    echo "FAIL: $id: exit=$code changes=[$changes] stdout=[$out] stderr=[$err]"
    fail=1
  fi
}

deploy=(deploy "$new" "$work/new.zip" "$new_image")
deployed="upload $new
image $new_image
tag $new"

live_versions "$old" "$old" "$old_image"
check deploy-works 0 "$deployed" '' -- "${deploy[@]}"

live_versions "$old" "$old" "$old_image"
echo 3 >"$STATE/slow_answers"
check deploy-waits-for-new-api 0 "$deployed" '' API_WAIT_SECONDS=60 -- "${deploy[@]}"

live_versions "$old" "$old" "$old_image"
check deploy-api-never-changes 1 "upload $new" 'did not answer with the new version' \
  API_STUCK=yes API_WAIT_SECONDS=0 -- "${deploy[@]}"

live_versions "$old" "$old" "$old_image"
check deploy-api-403 1 "upload $new" 'daily CPU minutes' \
  API_STATUS=403 API_WAIT_SECONDS=0 -- "${deploy[@]}"

live_versions "$old" "$old" "$old_image"
check deploy-upload-403 1 '' 'daily CPU minutes' UPLOAD_FAILS=yes API_STATUS=403 -- "${deploy[@]}"

live_versions "$old" "$old" "$old_image"
check deploy-web-never-ready 1 "upload $new
image $new_image" 'The Operations web was not ready' \
  WEB_READY=false WEB_WAIT_SECONDS=0 -- "${deploy[@]}"

live_versions "$old" "$old" "$old_image"
check deploy-web-does-not-load 1 "upload $new
image $new_image" 'The Operations web was not ready' \
  WEB_STATUS=500 WEB_WAIT_SECONDS=0 -- "${deploy[@]}"

restore=(restore "$old" "$old_image")
restored="upload $old
tag $old
image $old_image"

live_versions "$new" "$old" "$new_image"
check restore-after-web-failed 0 "$restored" '' -- "${restore[@]}"

live_versions "$new" "$old" "$new_image"
check restore-from-setup-terminal 0 "$restored" '' MSYS_NO_PATHCONV=1 -- "${restore[@]}"

# Terraform replaced the API, which also lost its tag
live_versions '' '' "$old_image"
check restore-replaced-api 0 "upload $old
tag $old" '' -- "${restore[@]}"

live_versions "$old" "$old" "$old_image"
check restore-nothing-changed 0 '' '' -- "${restore[@]}"

live_versions "$new" "$old" "$new_image"
check restore-api-fails 1 "image $old_image" 'Could not put back the previous Operations API.' \
  UPLOAD_FAILS=yes -- "${restore[@]}"

live_versions "$new" "$old" "$new_image"
check restore-api-commit-not-in-repo 1 "image $old_image" \
  'Could not put back the previous Operations API.' \
  -- restore 1111111111111111111111111111111111111111 "$old_image"

live_versions "$new" "$old" "$new_image"
check restore-web-fails 1 "$restored" 'Could not put back the previous Operations web.' \
  WEB_READY=false WEB_WAIT_SECONDS=0 -- "${restore[@]}"

live_versions "$new" '' "$new_image"
check restore-no-previous 1 '' 'There is no previous version to put back.' -- restore '' ''

live_versions "$new" '' "$new_image"
check restore-no-previous-api 1 "image $old_image" \
  'Could not put back the previous Operations API.' -- restore '' "$old_image"

live_versions "$old" "$old" "$old_image"
expected_out="api_commit=$old
web_image=$old_image" check live-both 0 '' '' -- live

live_versions '' '' ''
expected_out='api_commit=
web_image=' check live-neither 0 '' '' -- live

live_versions "$old" "$old" "$old_image"
expected_out='' check live-signed-out 1 '' 'Could not read' AZ_SIGNED_OUT=yes -- live

check unknown-command 2 '' 'Usage:' -- something-else

exit $fail
