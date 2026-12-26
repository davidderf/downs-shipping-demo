#!/usr/bin/env bash
# Usage: deploy-apps.sh live
#        deploy-apps.sh deploy <commit> <absolute path of the API ZIP> <web image>
#        deploy-apps.sh restore <previous API commit> <previous web image>
# Reads, updates or puts back the Operations API and the Operations web on Azure.
#   live     Prints api_commit=... and web_image=..., empty for an app that isn't live. Exits 1
#            when Azure can't be read, so a sign-in problem never looks like "nothing is live".
#   deploy   Updates the API, then the web, and checks that each one runs the new version.
#   restore  Puts back each app that no longer runs the given version. Run it from a clone that
#            contains the previous commit, because the API is rebuilt from it.
# Needs RESOURCE_GROUP, API_NAME, API_URL, WEB_NAME and WEB_URL, with no slash after the
# addresses, and an Azure CLI that is signed in.
set -uo pipefail

api_wait=${API_WAIT_SECONDS:-600}
web_wait=${WEB_WAIT_SECONDS:-300}
seconds_between_checks=10

# The CLI's progress messages include addresses that contain the subscription ID
export AZURE_CORE_ONLY_SHOW_ERRORS=true
# The setup guide sets this in Git Bash, where it would break the temporary paths used below
unset MSYS_NO_PATHCONV

say() {
  echo "$1" >&2
}

live_api_commit() {
  az webapp list --resource-group "$RESOURCE_GROUP" \
    --query "[?name=='$API_NAME'].tags.commit" --output tsv | tr -d '\r'
}

live_web_image() {
  az containerapp list --resource-group "$RESOURCE_GROUP" \
    --query "[?name=='$WEB_NAME'].properties.template.containers[0].image" --output tsv | tr -d '\r'
}

# Sets api_status, and api_commit to the commit that the running API was built from
ask_api() {
  local answer
  answer=$(curl --silent --max-time 60 --write-out '\n%{http_code}' "$API_URL/api/commit-version")
  api_status=${answer##*$'\n'}
  api_commit=$(printf '%s' "${answer%$'\n'*}" | jq -r '.commit' 2>/dev/null | tr -d '\r')
}

explain_api_status() {
  if [ "$api_status" = 403 ]; then
    say "It answers 403. Check whether the Free (F1) plan's daily CPU minutes have run out."
  else
    say "Its last answer was HTTP status $api_status (000 means no answer)."
  fi
}

# deploy_api <commit> <ZIP>
deploy_api() {
  local deadline=$((SECONDS + api_wait))
  say "Uploading the Operations API."
  # The CLI waits for the upload to be processed even with --async, and counts --timeout in
  # seconds, although its help says milliseconds
  if ! az webapp deploy --resource-group "$RESOURCE_GROUP" --name "$API_NAME" --type zip \
    --async true --track-status false --timeout "$api_wait" --src-path "$2" --output none; then
    say "The Operations API could not be uploaded."
    ask_api
    explain_api_status
    return 1
  fi

  ask_api
  while [ "$api_commit" != "$1" ]; do
    if [ "$SECONDS" -ge "$deadline" ]; then
      say "The Operations API did not answer with the new version within $api_wait seconds."
      explain_api_status
      return 1
    fi
    sleep "$seconds_between_checks"
    ask_api
  done
  say "The Operations API runs $1."
}

set_api_tag() {
  local id
  id=$(az webapp show --resource-group "$RESOURCE_GROUP" --name "$API_NAME" \
    --query id --output tsv | tr -d '\r') || return 1
  # Git Bash would turn an ID that starts with a slash into a Windows path
  MSYS_NO_PATHCONV=1 az tag update --resource-id "$id" --operation Merge \
    --tags "commit=$1" --output none
}

switch_web() {
  say "Switching the Operations web to $1."
  az containerapp update --resource-group "$RESOURCE_GROUP" --name "$WEB_NAME" \
    --image "$1" --output none
}

is_web_ready() {
  local is_latest_ready
  is_latest_ready=$(az containerapp show --resource-group "$RESOURCE_GROUP" --name "$WEB_NAME" \
    --query "properties.latestRevisionName == properties.latestReadyRevisionName" \
    --output tsv | tr -d '\r')
  [ "$is_latest_ready" = true ] &&
    [ "$(curl --silent --max-time 60 --output /dev/null --write-out '%{http_code}' "$WEB_URL")" = 200 ]
}

wait_for_web() {
  local deadline=$((SECONDS + web_wait))
  until is_web_ready; do
    if [ "$SECONDS" -ge "$deadline" ]; then
      say "The Operations web was not ready within $web_wait seconds."
      return 1
    fi
    sleep "$seconds_between_checks"
  done
  say "The Operations web is ready."
}

live() {
  local commit image
  if ! commit=$(live_api_commit) || ! image=$(live_web_image); then
    say "Could not read the live versions from Azure."
    return 1
  fi
  echo "api_commit=$commit"
  echo "web_image=$image"
}

# deploy <commit> <API ZIP> <web image>
deploy() {
  deploy_api "$1" "$2" && switch_web "$3" && wait_for_web || return 1
  # Set last, so that a failure at any point leaves the previous commit recorded
  if ! set_api_tag "$1"; then
    say "Could not record the live version on the Operations API."
    return 1
  fi
}

# build_api <commit> <folder>: writes the API's ZIP to <folder>/api.zip
build_api() {
  git worktree add --quiet --detach "$2/source" "$1" &&
    (cd "$2/source" && dotnet publish src/apps/operations-portal/api -c Release \
      "-p:SourceRevisionId=$1" "-p:DeploymentZip=$2/api.zip")
}

restore_api() {
  local folder result
  [ -n "$1" ] || return 1
  ask_api
  if [ "$api_commit" = "$1" ]; then
    say "The Operations API already runs its previous version."
    return 0
  fi
  folder=$(mktemp -d) || return 1
  # The tag is set again because Terraform may have replaced the App Service
  build_api "$1" "$folder" && deploy_api "$1" "$folder/api.zip" && set_api_tag "$1"
  result=$?
  git worktree remove --force "$folder/source"
  rm -rf "${folder:?}"
  return $result
}

restore_web() {
  [ -n "$1" ] || return 1
  if [ "$(live_web_image)" = "$1" ]; then
    say "The Operations web already uses its previous version."
  else
    switch_web "$1" || return 1
  fi
  wait_for_web
}

# restore <previous API commit> <previous web image>
restore() {
  local result=0
  if [ -z "$1$2" ]; then
    say "There is no previous version to put back."
    return 1
  fi
  if ! restore_api "$1"; then
    say "Could not put back the previous Operations API."
    result=1
  fi
  if ! restore_web "$2"; then
    say "Could not put back the previous Operations web."
    result=1
  fi
  return $result
}

case "${1:-} $#" in
"live 1") live ;;
"deploy 4") deploy "$2" "$3" "$4" ;;
"restore 3") restore "$2" "$3" ;;
*)
  say "Usage: deploy-apps.sh live | deploy <commit> <API ZIP> <web image> | restore <API commit> <web image>"
  exit 2
  ;;
esac
