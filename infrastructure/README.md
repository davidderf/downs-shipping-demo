# Azure infrastructure and one-time setup

[Terraform](https://developer.hashicorp.com/terraform/intro) manages the Azure resources that run the Operations Portal. After a merge to `main` passes its checks, GitHub updates those resources and the database's tables, then deploys the Operations API and the Operations web. Nobody has to run anything.

GitHub can only do that after the setup in this guide. Do it once, in order, on a Windows computer. Allow about an hour, plus the [trial run](#6-trial-run).

## What this guide creates

You create these once. Terraform doesn't manage them, so they stay when the site is removed.

| Resource                                 | Name                                                     |
| ---------------------------------------- | -------------------------------------------------------- |
| Resource group                           | `dmd-downs-wus2-rg`                                      |
| Storage account for Terraform's records  | `dmddownstfwus2sa`                                       |
| Managed identity for pull requests       | `dmd-downs-gh-wus2-preview-id`                           |
| Managed identity for deployments         | `dmd-downs-gh-wus2-deploy-id`                            |
| Custom role for the pull request preview | `DOWNS Terraform Preview`                                |
| Custom roles for deployments             | `DOWNS Web App Name Check`, `DOWNS Deleted Vault Lookup` |

Terraform creates the rest:

- **[main.tf](main.tf):** the App Service plan, the two apps, the Container Apps environment and the $5 budget alert.
- **[data.tf](data.tf):** the SQL server and its database, the Key Vault, and the identity that the Operations API uses to reach them. The server and database are in West US 3, because Azure doesn't let this subscription create a SQL server in West US 2.

The Key Vault starts empty. You add its three secrets in [step 7](#7-sign-in-keys-and-accounts).

## Keep private values private

This repo is public, and so are its workflow logs. These steps read your subscription ID, tenant ID and other IDs straight into the terminal's memory and send them to GitHub without showing them. Don't paste IDs, your email address or a Terraform plan into an issue, a pull request, a commit or a chat.

## Already set up before the database was added?

Do only these steps, in order, **before** you merge the pull request that adds the database. Without them, its deployment fails.

1. [Sign in](#12-sign-in) and [set the names](#13-set-the-names).
2. Repeat [step 2.2](#22-resource-providers), which now has two more resource providers. Repeating it is safe. Do its region check too.
3. Create [the role that looks up deleted vaults](#the-role-that-looks-up-deleted-vaults).
4. Give the deploy identity [its two roles for the Key Vault](#the-deploy-identitys-roles-for-the-key-vault).
5. Do the [final check](#5-final-check).

If this is your first time here, skip this section and start at step 1.

## Already set up before sign-in was added?

Do these steps, in order, **before** you merge the pull request that adds sign-in. Without the first two keys, the new Operations API can't start, so the deployment fails and puts the previous version back.

1. [Sign in](#12-sign-in) and [set the names](#13-set-the-names), which now include the Key Vault.
2. [Let yourself add secrets](#71-let-yourself-add-secrets).
3. [Create the sign-in keys](#72-create-the-sign-in-keys).
4. [Create the accounts key](#73-create-the-accounts-key).

After the merge has deployed, [create an account](#74-create-an-account) and [sign in on the live site](#75-sign-in-on-the-live-site).

If this is your first time here, skip this section too.

## 1. Tools and sign-in

### 1.1 Install the tools

**Where:** any terminal.

Install the ones you don't have:

```shell
winget install --exact --id Git.Git
winget install --exact --id Microsoft.AzureCLI
winget install --exact --id GitHub.cli
winget install --exact --id Hashicorp.Terraform --version 1.17.3
winget install --exact --id jqlang.jq
winget install --exact --id Docker.DockerDesktop
winget install --exact --id Microsoft.DotNet.SDK.10
```

**Why:** Terraform must be exactly 1.17.3, because [versions.tf](versions.tf) refuses any other version.

**Check:** close every terminal, and VS Code if you use its terminal. Start Docker Desktop, open **Git Bash** and run:

```bash
az version --output table; gh --version; terraform version; jq --version; dotnet --version; docker version --format '{{.Server.Version}}'
```

Each one prints a version. The Azure CLI must be 2.60 or later.

### 1.2 Sign in

**Where:** Git Bash, for this and every later terminal step.

```bash
az login
winpty gh auth login
```

- For `az login`, use an account with the **Owner** role on the subscription. Creating roles and role assignments needs it.
- For `gh auth login`, choose GitHub.com, HTTPS, and sign in with a browser. `winpty` lets it ask questions in Git Bash, which otherwise fails with `could not prompt`.

If your account has more than one subscription, choose the one to use by its name, which is on the **Subscriptions** page in the Azure portal:

```bash
az account set --subscription "<subscription name>"
```

**Check:** the first command prints the right subscription name, and the second your GitHub username.

```bash
az account show --query name --output tsv
gh api user --jq .login
```

### 1.3 Set the names

Go to your clone of this repo, then paste the block. **Do this again whenever you open a new terminal**, because the values are only kept until it closes.

```bash
cd "<folder of your clone>"
```

```bash
export MSYS_NO_PATHCONV=1
RESOURCE_GROUP=dmd-downs-wus2-rg
LOCATION=westus2
STORAGE_ACCOUNT=dmddownstfwus2sa
CONTAINER=tfstate
PREVIEW_IDENTITY=dmd-downs-gh-wus2-preview-id
DEPLOY_IDENTITY=dmd-downs-gh-wus2-deploy-id
VAULT=dmd-downs-wus2-kv

# Reads one value from Azure, without the Windows line ending
az_value() { az "$@" --output tsv | tr -d '\r'; }

SUBSCRIPTION_ID=$(az_value account show --query id)
SUBSCRIPTION_SCOPE="/subscriptions/$SUBSCRIPTION_ID"
GROUP_SCOPE="$SUBSCRIPTION_SCOPE/resourceGroups/$RESOURCE_GROUP"
STORAGE_SCOPE="$GROUP_SCOPE/providers/Microsoft.Storage/storageAccounts/$STORAGE_ACCOUNT"
CONTAINER_SCOPE="$STORAGE_SCOPE/blobServices/default/containers/$CONTAINER"
```

**Why:** the first line stops Git Bash from changing Azure IDs, which start with `/`, into Windows paths.

**Check:** this prints `36`, the length of a subscription ID.

```bash
echo ${#SUBSCRIPTION_ID}
```

## 2. Azure

### 2.1 Resource group

```bash
az group exists --name "$RESOURCE_GROUP"
```

If it prints `false`, create it:

```bash
az group create --name "$RESOURCE_GROUP" --location "$LOCATION" --output none
```

**Why:** Terraform puts its resources in this group, but never creates, changes or deletes the group.

**Check:** `az group exists` prints `true`.

### 2.2 Resource providers

```bash
for provider in Microsoft.App Microsoft.Web Microsoft.ManagedIdentity Microsoft.Storage Microsoft.Consumption Microsoft.Sql Microsoft.KeyVault; do
  az provider register --namespace "$provider" --wait
done
```

This can take several minutes.

**Why:** a subscription can only create a kind of resource after its provider is registered. GitHub's identities aren't allowed to register them.

**Check:** every line says `Registered`.

```bash
for provider in Microsoft.App Microsoft.Web Microsoft.ManagedIdentity Microsoft.Storage Microsoft.Consumption Microsoft.Sql Microsoft.KeyVault; do
  echo "$provider: $(az_value provider show --namespace "$provider" --query registrationState)"
done
```

Azure doesn't let every subscription create a SQL server in every region. This prints `GP_S_Gen5_2` if the database's region accepts yours. If it prints nothing or an error, see `ProvisioningDisabled` in [Troubleshooting](#8-troubleshooting).

```bash
az_value sql db list-editions --location westus3 --edition GeneralPurpose \
  --service-objective GP_S_Gen5_2 --available \
  --query "[].supportedServiceLevelObjectives[].name"
```

### 2.3 Storage for Terraform's records

Terraform keeps a record of what it manages, called its **state**. The state contains your subscription ID and email address, so it must stay private.

```bash
az storage account create --name "$STORAGE_ACCOUNT" --resource-group "$RESOURCE_GROUP" \
  --location "$LOCATION" --sku Standard_LRS --kind StorageV2 --https-only true \
  --min-tls-version TLS1_2 --allow-blob-public-access false --allow-shared-key-access false \
  --output none
az storage account blob-service-properties update --account-name "$STORAGE_ACCOUNT" \
  --resource-group "$RESOURCE_GROUP" --enable-versioning true \
  --enable-delete-retention true --delete-retention-days 30 \
  --enable-container-delete-retention true --container-delete-retention-days 30 \
  --output none
az storage container-rm create --name "$CONTAINER" --storage-account "$STORAGE_ACCOUNT" \
  --resource-group "$RESOURCE_GROUP" --output none
az lock create --name keep-terraform-state --lock-type CanNotDelete \
  --resource-group "$RESOURCE_GROUP" --resource "$STORAGE_ACCOUNT" \
  --resource-type Microsoft.Storage/storageAccounts --output none
```

**Why:** public access and storage keys are off, so only a signed-in identity with a role can read the state. Versioning and the 30-day retention let you recover a damaged or deleted state. The lock stops anyone, including GitHub, from deleting the account by mistake.

**Check:** this prints `false`, `false`, `true`, `CanNotDelete` and `tfstate`, one on each line.

```bash
az_value storage account show --name "$STORAGE_ACCOUNT" --resource-group "$RESOURCE_GROUP" \
  --query "[allowBlobPublicAccess, allowSharedKeyAccess]"
az_value storage account blob-service-properties show --account-name "$STORAGE_ACCOUNT" \
  --resource-group "$RESOURCE_GROUP" --query isVersioningEnabled
az_value lock list --resource-group "$RESOURCE_GROUP" --query "[?name=='keep-terraform-state'].level"
az_value storage container-rm show --name "$CONTAINER" --storage-account "$STORAGE_ACCOUNT" \
  --resource-group "$RESOURCE_GROUP" --query name
```

### 2.4 Your own access to the state

```bash
MY_ID=$(az_value ad signed-in-user show --query id)
az role assignment create --assignee-object-id "$MY_ID" --assignee-principal-type User \
  --role "Storage Blob Data Contributor" --scope "$CONTAINER_SCOPE" --output none
```

**Why:** you need this for the trial run. The Owner role lets you manage the storage account, but not read the data in it.

**Check:** Azure can take up to 10 minutes to apply a role. Repeat this until it finishes without an error. It prints nothing, because the container is empty.

```bash
az storage blob list --account-name "$STORAGE_ACCOUNT" --container-name "$CONTAINER" \
  --auth-mode login --query "[].name" --output tsv
```

### 2.5 Two identities for GitHub

A **workflow** is a set of automated steps that GitHub runs, defined by a file in [.github/workflows](../.github/workflows). Two of them need to sign in to Azure:

| Identity | Used by                                                                                       | Can                                                                                                      |
| -------- | --------------------------------------------------------------------------------------------- | -------------------------------------------------------------------------------------------------------- |
| Preview  | A workflow that comments on pull requests with the Azure changes that merging them would make | Only read                                                                                                |
| Deploy   | The workflow that updates the live site after a merge to `main`                               | Change this resource group and the budget alert, change the database's tables, and let apps read secrets |

```bash
for identity in "$PREVIEW_IDENTITY" "$DEPLOY_IDENTITY"; do
  az identity create --name "$identity" --resource-group "$RESOURCE_GROUP" \
    --location "$LOCATION" --output none
done
```

**Why:** a pull request can contain changes nobody has reviewed yet, so its identity can't change anything.

**Check:** this prints both names.

```bash
az_value resource list --resource-group "$RESOURCE_GROUP" \
  --resource-type Microsoft.ManagedIdentity/userAssignedIdentities --query "[].name"
```

### 2.6 Three custom roles

For the preview:

```bash
ROLE_FILE=$(cygpath -m "$(mktemp)")
cat >"$ROLE_FILE" <<ROLE
{
  "Name": "DOWNS Terraform Preview",
  "Description": "Lets the pull request preview read the settings that Reader can't.",
  "Actions": [
    "Microsoft.Web/sites/config/list/action",
    "Microsoft.App/containerApps/listSecrets/action"
  ],
  "AssignableScopes": ["$GROUP_SCOPE"]
}
ROLE
az role definition create --role-definition "@$ROLE_FILE" --output none
rm "$ROLE_FILE"
```

For deployments:

```bash
ROLE_FILE=$(cygpath -m "$(mktemp)")
cat >"$ROLE_FILE" <<ROLE
{
  "Name": "DOWNS Web App Name Check",
  "Description": "Lets deployments check whether an App Service name is available.",
  "Actions": ["Microsoft.Web/checknameavailability/read"],
  "AssignableScopes": ["$SUBSCRIPTION_SCOPE"]
}
ROLE
az role definition create --role-definition "@$ROLE_FILE" --output none
rm "$ROLE_FILE"
```

#### The role that looks up deleted vaults

Also for deployments:

```bash
ROLE_FILE=$(cygpath -m "$(mktemp)")
cat >"$ROLE_FILE" <<ROLE
{
  "Name": "DOWNS Deleted Vault Lookup",
  "Description": "Lets deployments check whether a deleted Key Vault can be recovered.",
  "Actions": ["Microsoft.KeyVault/locations/deletedVaults/read"],
  "AssignableScopes": ["$SUBSCRIPTION_SCOPE"]
}
ROLE
az role definition create --role-definition "@$ROLE_FILE" --output none
rm "$ROLE_FILE"
```

**Why the preview needs one:** Terraform compares both apps' settings with the code, and Azure's Reader role can't read all of them. This role could also read secrets saved in the apps' own settings, and pull requests use it, so keep secrets in Key Vault instead.

**Why deployments need two:** before Terraform creates the API, it asks Azure whether the name is free. Before it creates the Key Vault, it asks whether a deleted one with the same name can be recovered. Azure answers both for the whole subscription, and the deploy identity's main role covers only the resource group. These roles allow nothing else, so deployments can't delete a vault for good.

**Check:** this prints `DOWNS Terraform Preview`, `DOWNS Web App Name Check` and `DOWNS Deleted Vault Lookup`. They can take a few minutes to appear.

```bash
az_value role definition list --custom-role-only true --resource-group "$RESOURCE_GROUP" \
  --query "[?starts_with(roleName, 'DOWNS ')].roleName"
```

### 2.7 What each identity can do

```bash
PREVIEW_PRINCIPAL=$(az_value identity show --name "$PREVIEW_IDENTITY" --resource-group "$RESOURCE_GROUP" --query principalId)
DEPLOY_PRINCIPAL=$(az_value identity show --name "$DEPLOY_IDENTITY" --resource-group "$RESOURCE_GROUP" --query principalId)

# give_role <identity> <role> <where it applies>
give_role() {
  az role assignment create --assignee-object-id "$1" --assignee-principal-type ServicePrincipal \
    --role "$2" --scope "$3" --output none
}

give_role "$PREVIEW_PRINCIPAL" "Reader" "$GROUP_SCOPE"
give_role "$PREVIEW_PRINCIPAL" "DOWNS Terraform Preview" "$GROUP_SCOPE"
give_role "$PREVIEW_PRINCIPAL" "Storage Blob Data Reader" "$CONTAINER_SCOPE"
give_role "$PREVIEW_PRINCIPAL" "Cost Management Reader" "$SUBSCRIPTION_SCOPE"

give_role "$DEPLOY_PRINCIPAL" "Contributor" "$GROUP_SCOPE"
give_role "$DEPLOY_PRINCIPAL" "Storage Blob Data Contributor" "$CONTAINER_SCOPE"
give_role "$DEPLOY_PRINCIPAL" "Cost Management Contributor" "$SUBSCRIPTION_SCOPE"
give_role "$DEPLOY_PRINCIPAL" "DOWNS Web App Name Check" "$SUBSCRIPTION_SCOPE"
```

#### The deploy identity's roles for the Key Vault

```bash
DEPLOY_PRINCIPAL=$(az_value identity show --name "$DEPLOY_IDENTITY" --resource-group "$RESOURCE_GROUP" --query principalId)
az role assignment create --assignee-object-id "$DEPLOY_PRINCIPAL" --assignee-principal-type ServicePrincipal \
  --role "DOWNS Deleted Vault Lookup" --scope "$SUBSCRIPTION_SCOPE" --output none

# The ID is the same in every subscription. It means "Key Vault Secrets User"
ONLY_READING_SECRETS=$(cat <<'CONDITION'
(
 (!(ActionMatches{'Microsoft.Authorization/roleAssignments/write'}))
 OR
 (
  @Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {4633458b-17de-408a-b874-0445c86b69e6}
  AND
  @Request[Microsoft.Authorization/roleAssignments:PrincipalType] ForAnyOfAnyValues:StringEqualsIgnoreCase {'ServicePrincipal'}
 )
)
AND
(
 (!(ActionMatches{'Microsoft.Authorization/roleAssignments/delete'}))
 OR
 (
  @Resource[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {4633458b-17de-408a-b874-0445c86b69e6}
  AND
  @Resource[Microsoft.Authorization/roleAssignments:PrincipalType] ForAnyOfAnyValues:StringEqualsIgnoreCase {'ServicePrincipal'}
 )
)
CONDITION
)
az role assignment create --assignee-object-id "$DEPLOY_PRINCIPAL" --assignee-principal-type ServicePrincipal \
  --role "Role Based Access Control Administrator" --scope "$GROUP_SCOPE" \
  --condition "$ONLY_READING_SECRETS" --condition-version 2.0 --output none
```

The Azure CLI says that `--condition` and `--condition-version` are in preview. That is expected, and the check below shows whether they worked.

**Why:** each identity gets only what it needs. The Cost Management roles cover the subscription because the budget alert does. They can't change anything else there.

The last role lets deployments give the Operations API its access to the Key Vault. The condition limits it to one role, "Key Vault Secrets User", and to app identities, not people. Code on `main` controls the deploy identity, so review every pull request with that in mind.

**Check:** the first command prints the preview identity's four roles, and the second the deploy identity's six. The third prints `same`, which means that Azure has exactly the condition above.

```bash
PREVIEW_PRINCIPAL=$(az_value identity show --name "$PREVIEW_IDENTITY" --resource-group "$RESOURCE_GROUP" --query principalId)
az_value role assignment list --assignee "$PREVIEW_PRINCIPAL" --all --query "[].roleDefinitionName"
az_value role assignment list --assignee "$DEPLOY_PRINCIPAL" --all --query "[].roleDefinitionName"
LIVE_CONDITION=$(az_value role assignment list --assignee "$DEPLOY_PRINCIPAL" --all \
  --query "[?roleDefinitionName=='Role Based Access Control Administrator'].condition")
if [ "$(tr -d '[:space:]' <<<"$LIVE_CONDITION")" = "$(tr -d '[:space:]' <<<"$ONLY_READING_SECRETS")" ]; then echo same; else echo different; fi
```

### 2.8 Trust between Azure and GitHub

```bash
SUBJECT_PREFIX=$(gh api repos/{owner}/{repo}/actions/oidc/customization/sub --jq .sub_claim_prefix)

# trust_github <identity> <name> <what GitHub is running>
trust_github() {
  az identity federated-credential create --identity-name "$1" --name "$2" \
    --resource-group "$RESOURCE_GROUP" --issuer https://token.actions.githubusercontent.com \
    --subject "$SUBJECT_PREFIX:$3" --audiences api://AzureADTokenExchange --output none
}

trust_github "$PREVIEW_IDENTITY" github-pull-request pull_request
trust_github "$DEPLOY_IDENTITY" github-main ref:refs/heads/main
```

**Why:** this replaces a stored password. When a workflow runs, GitHub gives it a short-lived signed token that says which repo it belongs to and what started it. That description is called the **subject**. Azure accepts the token only when the subject matches exactly, so a copy (**fork**) of this repo can't sign in, and only runs on `main` can use the deploy identity.

**Check:** each line starts with `repo:` and your GitHub username. The first ends with `:pull_request` and the second with `:ref:refs/heads/main`.

```bash
for identity in "$PREVIEW_IDENTITY" "$DEPLOY_IDENTITY"; do
  az_value identity federated-credential list --identity-name "$identity" \
    --resource-group "$RESOURCE_GROUP" --query "[].subject"
done
```

## 3. GitHub secrets and variables

Workflows read their settings from the repo. A **secret** is hidden: nobody can read it back, and GitHub replaces it with `***` in logs. A **variable** is a setting that anyone who can edit the repo can see. The IDs aren't passwords, but as secrets they stay out of the public logs.

### 3.1 Read the IDs

```bash
TENANT_ID=$(az_value account show --query tenantId)
PREVIEW_CLIENT_ID=$(az_value identity show --name "$PREVIEW_IDENTITY" --resource-group "$RESOURCE_GROUP" --query clientId)
DEPLOY_CLIENT_ID=$(az_value identity show --name "$DEPLOY_IDENTITY" --resource-group "$RESOURCE_GROUP" --query clientId)
```

**Check:** this prints `36 36 36 36`. If not, repeat step 1.3 and this one. GitHub would accept an empty value without a warning.

```bash
echo ${#SUBSCRIPTION_ID} ${#TENANT_ID} ${#PREVIEW_CLIENT_ID} ${#DEPLOY_CLIENT_ID}
```

### 3.2 Save them in GitHub

```bash
gh secret set AZURE_SUBSCRIPTION_ID --body "$SUBSCRIPTION_ID"
gh secret set AZURE_TENANT_ID --body "$TENANT_ID"
gh secret set AZURE_PREVIEW_CLIENT_ID --body "$PREVIEW_CLIENT_ID"
gh secret set AZURE_DEPLOY_CLIENT_ID --body "$DEPLOY_CLIENT_ID"
gh variable set AZURE_RESOURCE_GROUP --body "$RESOURCE_GROUP"
gh variable set TFSTATE_STORAGE_ACCOUNT --body "$STORAGE_ACCOUNT"
gh variable set TFSTATE_CONTAINER --body "$CONTAINER"
```

Then run this by itself. It asks for the address that should get the budget alert. Type it and press Enter.

```bash
read -rp "Budget alert email address: " EMAIL && gh secret set BUDGET_ALERT_EMAIL --body "$EMAIL"
```

**Check:** on the repo's GitHub page, open **Settings > Secrets and variables > Actions**. The **Secrets** tab lists five names and the **Variables** tab lists three. These commands show the same:

```bash
gh secret list
gh variable list
```

## 4. Operations web image

The Operations web runs from a Docker image that is stored on GitHub as a **package**. Terraform needs an image to create the app, so you publish the first one. After that, the deploy workflow publishes a new one for each version. The Operations API needs no image.

### 4.1 Publish the first image

First, give your GitHub sign-in permission to publish packages:

```bash
winpty gh auth refresh --scopes write:packages
```

If it asks **Authenticate Git with your GitHub credentials?**, answer `n`, because Git is already signed in. Then follow its steps in the browser.

**Check:** this prints a line that includes `write:packages`. Don't continue until it does.

```bash
gh auth status 2>&1 | grep "write:packages"
```

Then publish the image:

```bash
gh auth token | docker login ghcr.io --username "$(gh api user --jq .login)" --password-stdin
docker compose build web
docker tag "$(docker compose config --images web | grep -- '-web$')" ghcr.io/davidderf/downs-operations-web:setup
docker push ghcr.io/davidderf/downs-operations-web:setup
```

**Why:** the first command passes your GitHub sign-in to Docker without showing it.

**Check:** the last command ends with a line that starts with `setup: digest:`.

### 4.2 Make it public, and let workflows update it

**Where:** GitHub, on the [package's page](https://github.com/users/davidderf/packages/container/package/downs-operations-web).

1. Select **Package settings**.
2. Under **Manage Actions access**, if `downs-shipping-demo` isn't listed, select **Add repository** and choose it. Set its role to **Write**.
3. Under **Danger Zone**, select **Change visibility**, choose **Public**, and type the package name to confirm.

**Why:** a new package is private, even in a public repo, and Azure downloads it without signing in. The **Write** role lets the deploy workflow publish new versions. A public package can't be made private again, which is fine because it holds only what every visitor's browser downloads.

**Check:** this prints `public`. Don't continue until it does, or Azure can't create the Operations web.

```bash
# Asks GitHub for the image without any sign-in, as Azure does
image_visibility() {
  local image=davidderf/downs-operations-web token
  token=$(curl -s "https://ghcr.io/token?service=ghcr.io&scope=repository:$image:pull" | jq -r '.token // empty' | tr -d '\r')
  if curl -sf -o NUL -H "Authorization: Bearer $token" "https://ghcr.io/v2/$image/tags/list"; then echo public; else echo private; fi
}
image_visibility
```

## 5. Final check

Paste this in a terminal where you have done step 1.3. Every line must start with `ok`. If one doesn't, go back to the step it names. To correct a role's condition, first delete the role assignment in the Azure portal (**Access control (IAM) > Role assignments**, in the resource group).

```bash
# expect <step> <what> <expected> <actual>
expect() { if [ "$3" = "$4" ]; then echo "ok   $2"; else echo "FIX  $2 (step $1)"; fi; }
count() { grep -c . || true; }

expect 2.1 "resource group" true "$(az group exists --name "$RESOURCE_GROUP" | tr -d '\r')"
for provider in Microsoft.App Microsoft.Web Microsoft.ManagedIdentity Microsoft.Storage Microsoft.Consumption Microsoft.Sql Microsoft.KeyVault; do
  expect 2.2 "$provider" Registered "$(az_value provider show --namespace "$provider" --query registrationState)"
done
expect 2.3 "state storage is locked" CanNotDelete \
  "$(az_value lock list --resource-group "$RESOURCE_GROUP" --query "[?name=='keep-terraform-state'].level")"
expect 2.3 "state storage keys are off" false \
  "$(az_value storage account show --name "$STORAGE_ACCOUNT" --resource-group "$RESOURCE_GROUP" --query allowSharedKeyAccess)"
for identity in "$PREVIEW_IDENTITY:4" "$DEPLOY_IDENTITY:6"; do
  name=${identity%:*}
  principal=$(az_value identity show --name "$name" --resource-group "$RESOURCE_GROUP" --query principalId)
  expect 2.7 "$name roles" "${identity##*:}" "$(az_value role assignment list --assignee "$principal" --all --query "[].id" | count)"
  expect 2.8 "$name trusts GitHub" 1 \
    "$(az_value identity federated-credential list --identity-name "$name" --resource-group "$RESOURCE_GROUP" --query "[].subject" | count)"
done
# Compares the condition in Azure with the one in step 2.7, which it reads from this guide
condition_in_guide=$(tr -d '\r' <infrastructure/README.md |
  sed -n '/^ONLY_READING_SECRETS=/,/^CONDITION$/p' | sed '1d;$d' | tr -d '[:space:]')
# $principal is now the deploy identity
expect 2.7 "deploy identity can only give out one role" "${condition_in_guide:-not found in the guide}" \
  "$(az_value role assignment list --assignee "$principal" --all \
    --query "[?roleDefinitionName=='Role Based Access Control Administrator'].condition" | tr -d '[:space:]')"
expect 3.2 "GitHub secrets" 5 \
  "$(gh secret list | grep -cE '^(AZURE_(SUBSCRIPTION|TENANT|PREVIEW_CLIENT|DEPLOY_CLIENT)_ID|BUDGET_ALERT_EMAIL)\b')"
expect 3.2 "GitHub variables" 3 \
  "$(gh variable list | grep -cE '^(AZURE_RESOURCE_GROUP|TFSTATE_STORAGE_ACCOUNT|TFSTATE_CONTAINER)\b')"
# Asks GitHub for the image without any sign-in, as Azure does
image_visibility() {
  local image=davidderf/downs-operations-web token
  token=$(curl -s "https://ghcr.io/token?service=ghcr.io&scope=repository:$image:pull" | jq -r '.token // empty' | tr -d '\r')
  if curl -sf -o NUL -H "Authorization: Bearer $token" "https://ghcr.io/v2/$image/tags/list"; then echo public; else echo private; fi
}
expect 4.2 "public image" public "$(image_visibility)"
```

GitHub is ready to deploy. Do the trial run next, because it also creates the Key Vault. The Operations API needs keys in that vault before it can start.

## 6. Trial run

Do this once, before the first merge that deploys. It finds problems while they are easy to fix. It uses your own Azure sign-in, so it doesn't test the deploy identity. The first merge does.

### 6.1 Create the Azure resources

```bash
export ARM_SUBSCRIPTION_ID=$SUBSCRIPTION_ID
export TF_VAR_resource_group_name=$RESOURCE_GROUP
read -rp "Budget alert email address: " TF_VAR_budget_alert_email
export TF_VAR_budget_alert_email
```

```bash
terraform -chdir=infrastructure init -reconfigure \
  -backend-config="storage_account_name=$STORAGE_ACCOUNT" -backend-config="container_name=$CONTAINER"
terraform -chdir=infrastructure apply
```

Read the plan, then type `yes`. It should say `11 to add, 0 to change, 0 to destroy`. If the site is already live without the database, it says `6 to add, 1 to change, 0 to destroy`.

**Why:** this also creates the state file, which the pull request preview can read but not create.

**Check:** the last lines say `Apply complete!` and list eight outputs, one of them hidden as `<sensitive>`. Then this prints `No changes`:

```bash
terraform -chdir=infrastructure plan | grep "No changes"
```

Then do steps [7.1](#71-let-yourself-add-secrets) to [7.3](#73-create-the-accounts-key), which put the keys in the new Key Vault. Without them, the Operations API can't start and step 6.2 fails.

### 6.2 Deploy both apps

Commit your work first, because this builds the version in your last commit.

```bash
export RESOURCE_GROUP
export API_NAME=$(terraform -chdir=infrastructure output -raw operations_api_name)
export API_URL=$(terraform -chdir=infrastructure output -raw operations_api_url)
export WEB_NAME=$(terraform -chdir=infrastructure output -raw operations_web_name)
export WEB_URL=$(terraform -chdir=infrastructure output -raw operations_web_url)
COMMIT=$(git rev-parse HEAD)
IMAGE=ghcr.io/davidderf/downs-operations-web:$COMMIT
WORK=$(cygpath -m "$(mktemp -d)")
```

```bash
dotnet publish src/apps/operations-portal/api -c Release \
  -p:SourceRevisionId="$COMMIT" -p:DeploymentZip="$WORK/api.zip"
docker compose build web
docker tag "$(docker compose config --images web | grep -- '-web$')" "$IMAGE"
docker push "$IMAGE"
bash .github/scripts/deploy-apps.sh deploy "$COMMIT" "$WORK/api.zip" "$IMAGE"
```

**Check:** `echo "$WEB_URL"` prints the live address. Open it in a browser. After a moment it shows the page **Sign in to Operations Portal**. You can't sign in yet, because the database has no tables.

Then check who can reach what:

```bash
curl -s -o NUL -w '%{http_code}\n' "http://${WEB_URL#https://}"
curl -s -o NUL -w '%{http_code}\n' "http://${API_URL#https://}/api/greeting"
curl -s -o NUL -w '%{http_code}\n' "$API_URL/api/greeting"
curl -s -D - -o NUL -H 'Origin: https://other.example.com' "$API_URL/api/greeting" | grep -ci access-control-allow-origin
curl -s -o NUL -w '%{http_code}\n' "https://$STORAGE_ACCOUNT.blob.core.windows.net/$CONTAINER/downs.tfstate"
```

- The first two print a redirect (`301`, `302`, `307` or `308`), because both apps only work over HTTPS.
- The third prints `401`, because nobody is signed in.
- The fourth prints `0`, because the API doesn't let other websites read its answers.
- The last prints a number from `400` up, because the state is private.

### 6.3 Preview a pull request

**Where:** GitHub. Open a **draft** pull request, which is one marked as not ready to merge, from a branch that changes a Terraform file or the preview workflow.

**Why:** the preview must run while the resources exist, or it can't show a missing permission.

**Check:** after a few minutes, the pull request has a comment that says `No changes to Azure resources.` If the preview failed instead, follow the comment's link and look for the error in [Troubleshooting](#8-troubleshooting).

### 6.4 Check that a bad version is undone

This deploys a ZIP file with no app in it. The live API is down until you put the working version back.

If this is a new terminal, first do step 1.3, the first block of step 6.1 and the first block of step 6.2. Then read the live version from Azure, because your last commit may be newer:

```bash
LIVE=$(bash .github/scripts/deploy-apps.sh live)
COMMIT=$(sed -n 's/^api_commit=//p' <<<"$LIVE")
IMAGE=$(sed -n 's/^web_image=//p' <<<"$LIVE")
echo "$COMMIT" "$IMAGE"
```

**Check:** it prints a commit, then an image that ends with the same commit. Then deploy the bad version:

```bash
echo "not an app" >"$WORK/bad.txt"
powershell.exe -NoProfile -Command "Compress-Archive -Path '$WORK/bad.txt' -DestinationPath '$WORK/bad.zip'"
API_WAIT_SECONDS=120 bash .github/scripts/deploy-apps.sh deploy bad-version "$WORK/bad.zip" "$IMAGE"
```

**Check:** it fails after a few minutes and says that the API couldn't be uploaded or didn't answer with the new version. Then put the working version back:

```bash
bash .github/scripts/deploy-apps.sh restore "$COMMIT" "$IMAGE"
```

It ends with `The Operations web is ready.`, and the live site shows the sign-in page again.

### 6.5 Check that the API can use its identity

Copy the identity's client ID to the clipboard, without showing it:

```bash
terraform -chdir=infrastructure output -raw api_identity_client_id | clip
```

Then, in the Azure portal, open the App Service `dmd-downs-ops-wus2-api-as` and select **Development Tools > SSH > Go**. In the page that opens, run this, paste the client ID and press Enter:

```bash
read -rsp "Client ID: " CLIENT_ID
```

Then run this in the same page:

```bash
for resource in https://database.windows.net/ https://vault.azure.net; do
  curl -s -H "X-IDENTITY-HEADER: $IDENTITY_HEADER" "$IDENTITY_ENDPOINT?resource=$resource&client_id=$CLIENT_ID&api-version=2019-08-01" | grep -c access_token
done
```

**Why:** the API uses this identity to reach the database and Key Vault without a password. This checks that the Free tier supports it. The command counts the tokens instead of showing them.

**Check:** it prints `1` twice.

### 6.6 Configure the database

After a merge, the deploy workflow does this as the deploy identity, which is the database's only administrator. For this trial, make yourself the administrator and let your computer through the firewall.

Azure allows this only because your account is an Owner of the subscription. Anyone else who runs these commands is refused, even though this guide and the server's name are public.

```bash
SQL_SERVER=dmd-downs-wus3-sql
MY_ID=$(az_value ad signed-in-user show --query id)
MY_ADDRESS=$(curl -s4 https://api.ipify.org)
az sql server ad-admin create --server-name "$SQL_SERVER" --resource-group "$RESOURCE_GROUP" \
  --display-name trial --object-id "$MY_ID" --output none
az sql server firewall-rule create --name trial --server "$SQL_SERVER" --resource-group "$RESOURCE_GROUP" \
  --start-ip-address "$MY_ADDRESS" --end-ip-address "$MY_ADDRESS" --output none
```

Then run the program that creates the tables, registers the Operations web's address for sign-in, and gives the API its access:

```bash
export DATABASE_SERVER=$(terraform -chdir=infrastructure output -raw database_server)
export DATABASE_NAME=$(terraform -chdir=infrastructure output -raw database_name)
export API_IDENTITY_NAME=$(terraform -chdir=infrastructure output -raw api_identity_name)
export API_IDENTITY_CLIENT_ID=$(terraform -chdir=infrastructure output -raw api_identity_client_id)
export PORTAL_ORIGIN=$(terraform -chdir=infrastructure output -raw operations_web_url)
dotnet run --project src/database-config
```

**Check:** it lists the migrations it applies and ends with `The database is ready for the apps`. The firewall can take 5 minutes to let you in, and the program keeps trying for 10. Run the last command again. This time it says `has no new migrations`.

Then remove your access. The plan should say `0 to add, 1 to change, 0 to destroy`:

```bash
az sql server firewall-rule delete --name trial --server "$SQL_SERVER" --resource-group "$RESOURCE_GROUP"
terraform -chdir=infrastructure apply
```

**Check:** this prints `dmd-downs-gh-wus2-deploy-id`, and then only `AllowAzureServices`.

```bash
az_value sql server ad-admin list --server-name "$SQL_SERVER" --resource-group "$RESOURCE_GROUP" --query "[].login"
az_value sql server firewall-rule list --server "$SQL_SERVER" --resource-group "$RESOURCE_GROUP" --query "[].name"
```

### 6.7 Time how long the API takes to wake up

Leave the site alone for at least 30 minutes, then run this. Do it three times.

```bash
curl -s -o NUL -w '%{http_code} after %{time_total} seconds\n' "$API_URL/api/commit-version"
```

**Why:** the Free tier stops an idle app. The Operations web gives up after 60 seconds.

**Check:** it prints `200` and less than 60 seconds each time.

### 6.8 Remove and recreate everything

Removing everything can take 20 to 30 minutes.

```bash
terraform -chdir=infrastructure destroy
az_value resource list --resource-group "$RESOURCE_GROUP" --query "[].name"
```

**Check:** only the storage account and the two identities are listed. Then straight away repeat steps 6.1 and 6.2 to prove that the names can be used again. This also recovers the deleted Key Vault.

Finish by removing everything again:

```bash
terraform -chdir=infrastructure destroy
```

The first merge then creates it all, and recovers the deleted vault with your keys. Azure keeps a deleted vault for only 7 days. If you merge later than that, the first deployment creates an empty vault and fails. Then do steps 7.1 to 7.3 and select **Re-run all jobs**.

## 7. Sign-in keys and accounts

Signing in needs three secrets in the Key Vault. Terraform doesn't create them, because it would keep a copy in its state.

| Secret                  | Used for                                       | Without it                             |
| ----------------------- | ---------------------------------------------- | -------------------------------------- |
| `SignIn--SigningKey`    | Proving that a sign-in token came from the API | The API can't start                    |
| `SignIn--EncryptionKey` | Keeping what is inside those tokens private    | The API can't start                    |
| `Accounts--ApiKey`      | Letting you create accounts and set passwords  | The API refuses every accounts request |

Do steps 7.1 to 7.3 after the vault exists and before the Operations API is deployed. Do them again if the vault was deleted for good. If it was only deleted and recovered, the secrets are still there, but your own access isn't.

### 7.1 Let yourself add secrets

If this is a new terminal, do step 1.3 first.

```bash
MY_ID=$(az_value ad signed-in-user show --query id)
az role assignment create --assignee-object-id "$MY_ID" --assignee-principal-type User \
  --role "Key Vault Secrets Officer" --output none \
  --scope "$GROUP_SCOPE/providers/Microsoft.KeyVault/vaults/$VAULT"
```

**Why:** the Owner role lets you manage the vault, but not read or change the secrets in it. This role covers only this vault.

**Check:** Azure can take up to 10 minutes to apply a role. Repeat this until it finishes without an error. It lists the names of the secrets, so it prints nothing for a new vault.

```bash
az_value keyvault secret list --vault-name "$VAULT" --query "[].name"
```

### 7.2 Create the sign-in keys

```bash
# Leaves out the first and last lines of the key file, and joins the rest into one line
new_sign_in_key() {
  openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:3072 2>/dev/null | sed '/-----/d' | tr -d '\r\n'
}
for name in SignIn--SigningKey SignIn--EncryptionKey; do
  KEY=$(new_sign_in_key)
  if [ "${#KEY}" -gt 2000 ]; then
    az keyvault secret set --vault-name "$VAULT" --name "$name" --value "$KEY" --output none
  else
    echo "Could not create a key for $name"
  fi
done
unset KEY
```

**Why:** anyone with the signing key could make their own sign-in tokens. These commands never show a key or save it in a file. Git Bash includes `openssl`.

**Check:** this prints two numbers near `2392`, which are the lengths of the keys.

```bash
for name in SignIn--SigningKey SignIn--EncryptionKey; do
  az_value keyvault secret show --vault-name "$VAULT" --name "$name" --query "length(value)"
done
```

**To replace the keys later,** such as after a leak, repeat this step and [restart the API](#restart-the-api). Everyone then has to sign in again.

### 7.3 Create the accounts key

```bash
az keyvault secret set --vault-name "$VAULT" --name Accounts--ApiKey \
  --value "$(openssl rand -base64 32 | tr -d '\r\n')" --output none
```

**Why:** this key lets you create accounts before any account exists. Anyone who has it can set anyone's password.

**Check:** this prints `44`.

```bash
az_value keyvault secret show --vault-name "$VAULT" --name Accounts--ApiKey --query "length(value)"
```

**To replace the key later,** repeat this step, [restart the API](#restart-the-api), and save the new key in Postman as in step 7.4. The old key works until the restart.

#### Restart the API

The API reads the vault only when it starts:

```bash
az webapp restart --name dmd-downs-ops-wus2-api-as --resource-group "$RESOURCE_GROUP"
```

**Check:** after a minute, the live address shows the sign-in page.

### 7.4 Create an account

Do this after the site is deployed and its database is configured. A merge does both.

**Where:** the [Postman](https://www.postman.com/downloads/) desktop app. Keep the key and passwords in its **Local Vault**, which stays on your computer. Postman can copy everything else in a request to your Postman account, so use made-up names such as `pat.example` and Pat Example, and never type the key or a password into a request.

1. Print the API's address, without `https://`:

   ```bash
   az_value webapp show --name dmd-downs-ops-wus2-api-as --resource-group "$RESOURCE_GROUP" --query defaultHostName
   ```

2. Copy the accounts key without showing it. If Windows keeps your clipboard history (**Settings > System > Clipboard**), turn that off first.

   ```bash
   az_value keyvault secret show --vault-name "$VAULT" --name Accounts--ApiKey --query value | tr -d '\n' | clip
   ```

3. In Postman, select **Vault** at the bottom, then **Local Vault**. The first time, it gives you a vault key to keep somewhere safe, such as a password manager.
4. Add two secrets. For each, enter the address from item 1 under **Allowed domains**, so that Postman can't send it anywhere else.

   | Key              | Value                                                                         |
   | ---------------- | ----------------------------------------------------------------------------- |
   | `accounts-key`   | Paste the key                                                                 |
   | `staff-password` | A new password with 12 to 128 characters, but no `"` or `\`, which break JSON |

5. Clear the clipboard: `echo | clip`
6. Send this request, with the address from item 1:

   | Part    | Value                                                                                                                               |
   | ------- | ----------------------------------------------------------------------------------------------------------------------------------- |
   | Address | `POST https://<address>/api/accounts`                                                                                               |
   | Header  | `X-Api-Key` with the value `{{vault:accounts-key}}`                                                                                 |
   | Body    | **raw**, **JSON**: `{"username": "pat.example", "firstName": "Pat", "lastName": "Example", "password": "{{vault:staff-password}}"}` |

**Check:** it answers `201` with the account's ID, username and names.

| Other answer | Meaning                                                                                                        |
| ------------ | -------------------------------------------------------------------------------------------------------------- |
| `400`        | The answer says what to correct                                                                                |
| `401`        | The key is missing or wrong, or the API hasn't restarted since you changed it                                  |
| `409`        | The username is taken                                                                                          |
| `429`        | More than 10 requests in a minute. Wait a minute                                                               |
| `500`        | The database may have been paused. Wait a minute and send it again. `409` then means that the first one worked |

**To set a new password later,** put it in `staff-password` and send `PUT https://<address>/api/accounts/password` with the same header and the body `{"username": "pat.example", "password": "{{vault:staff-password}}"}`. It answers `204`. This also unlocks the account and signs it out everywhere, within 5 minutes. `404` means that the username doesn't exist or the password has the wrong length.

### 7.5 Sign in on the live site

Open the live address, which is in the summary of the last deployment, and sign in with the new account.

**Check:** the greeting appears, with the account's first and last name at the top. Refresh the page, and you stay signed in. Select **Sign out**, and the sign-in page returns.

If it says "We're having trouble signing you in", the database was paused. Wait a minute and try again.

## 8. Troubleshooting

To see an error, open the repo's **Actions** tab on GitHub, select the failed run (one execution of a workflow), then the failed job and step.

| Error                                                                                                          | Cause                                                                                                                                                                                               | Fix                                                                                                                                                                                                                                                                                                                                    |
| -------------------------------------------------------------------------------------------------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `AADSTS70021` or `AADSTS700213`, no matching federated identity record found                                   | The trust in Azure doesn't match the repo or what started the workflow                                                                                                                              | Do the check in step 2.8. To correct a trust, delete it in the Azure portal (the identity's **Settings > Federated credentials**), then repeat step 2.8                                                                                                                                                                                |
| `AuthorizationPermissionMismatch`                                                                              | The role on the state container is missing or hasn't taken effect                                                                                                                                   | Wait 10 minutes and try again. If it still fails, do the checks in steps 2.4 and 2.7                                                                                                                                                                                                                                                   |
| `AuthorizationFailed`                                                                                          | An identity is missing a role                                                                                                                                                                       | Do the check in step 2.7. If the roles are right, the error names an action that is missing, such as `Microsoft.Web/sites/config/list/action`. Add it to that identity's custom role in the Azure portal (**Access control (IAM) > Roles**, in the resource group for the preview or the subscription for deployments) and to step 2.6 |
| The preview fails, and nothing has ever been deployed                                                          | The state file doesn't exist yet, and the preview can't create it                                                                                                                                   | Do step 6.1, then re-run the preview                                                                                                                                                                                                                                                                                                   |
| `Resource Group "..." was not found`                                                                           | `AZURE_RESOURCE_GROUP` in GitHub is wrong, or the group doesn't exist                                                                                                                               | Do the checks in steps 2.1 and 3.2. Nothing was created                                                                                                                                                                                                                                                                                |
| `UNAUTHORIZED` or `DENIED` for `ghcr.io/davidderf/downs-operations-web` while Azure creates or updates the app | The package is still private                                                                                                                                                                        | Repeat step 4.2, item 3, and its check. Then remove the app, as in the next row                                                                                                                                                                                                                                                        |
| `a resource with the ID "..." already exists`                                                                  | An earlier run failed or was stopped while Azure was creating the resource, so Terraform didn't record it                                                                                           | Do [Remove a resource that Terraform didn't record](#remove-a-resource-that-terraform-didnt-record)                                                                                                                                                                                                                                    |
| `Terraform did not finish within 3600 seconds, so it was stopped.`                                             | Azure was much slower than usual                                                                                                                                                                    | Wait 10 minutes, so Azure can finish what it started, then re-run the workflow. If that run reports one of the errors `already exists` or `Error acquiring the state lock`, do the fix in its row                                                                                                                                      |
| `The token provided does not match expected scopes` in step 4.1                                                | Your GitHub sign-in can't publish packages, or Docker still has the older sign-in                                                                                                                   | Repeat all of step 4.1                                                                                                                                                                                                                                                                                                                 |
| `denied: permission_denied: write_package` in **Publish the Operations web image**                             | The repo's workflows can't update the package                                                                                                                                                       | Repeat step 4.2, item 2                                                                                                                                                                                                                                                                                                                |
| `MissingSubscriptionRegistration`                                                                              | A resource provider isn't registered                                                                                                                                                                | Repeat step 2.2                                                                                                                                                                                                                                                                                                                        |
| `Website with given name ... already exists`, or `StorageAccountAlreadyTaken`                                  | These names are shared by everyone on Azure, and someone else has this one                                                                                                                          | For the API, change its name in [main.tf](main.tf). For the storage account, change it in step 1.3 and repeat from step 2.3                                                                                                                                                                                                            |
| `ProvisioningDisabled`, or step 2.2's region check prints nothing                                              | Azure doesn't let your subscription create a SQL server in West US 3                                                                                                                                | Run step 2.2's region check with other regions, such as `centralus`. Then change `database_location` and the two `wus3` names in [data.tf](data.tf). Azure keeps every free database of a subscription in the region of the first one                                                                                                  |
| The SQL server's or Key Vault's name is already taken                                                          | These names are shared by everyone on Azure, and someone else has this one. A deleted vault also keeps its name for 7 days                                                                          | If the vault was yours, `az keyvault list-deleted --query "[].name"` lists it, and you can delete it for good as in step 9.1. Otherwise change the name in [data.tf](data.tf)                                                                                                                                                          |
| `AuthorizationFailed` for `Microsoft.Authorization/roleAssignments/write` or `delete`                          | The deploy identity's role for giving access is missing, or its condition refuses the request                                                                                                       | Do the check in step 2.7. The condition allows only "Key Vault Secrets User", and only for app identities. If a pull request needs to give out another role, change the condition in step 2.7 first                                                                                                                                    |
| `Step failed: Wait for the database` with SQL error `40615`                                                    | The database's firewall refused GitHub for 10 minutes                                                                                                                                               | In the Azure portal, open the SQL server's **Security > Networking** and check that **Allow Azure services and resources to access this server** is on. Then re-run the workflow, which also puts the setting back                                                                                                                     |
| `Step failed: Wait for the database` with SQL error `40613` or `-2`                                            | The database was still paused or unavailable after 10 minutes                                                                                                                                       | Check the next row. If the allowance isn't used up, re-run the workflow                                                                                                                                                                                                                                                                |
| The API can't sign in to the database or Key Vault, or step 6.5 prints `0`, although deployments succeed       | Someone deleted the API's identity and Terraform created it again. The App Service is still linked to the deleted one, and Terraform can't see the difference                                       | Do [Link the API to its identity again](#link-the-api-to-its-identity-again)                                                                                                                                                                                                                                                           |
| Every deployment fails at `Wait for the database`, and the live site still works                               | The database's free allowance for the month may have run out. Azure then keeps it paused until the next month                                                                                       | In the Azure portal, open the database's **Overview** and look at **Free monthly vCore amount**. If nothing is left, wait until the next month and re-run the workflow. Don't choose to continue with charges: that can't be undone                                                                                                    |
| `Step failed: Wait for the database` with SQL error `18456`                                                    | The deploy identity isn't the database's administrator                                                                                                                                              | Select **Re-run all jobs**. Terraform makes it the administrator again                                                                                                                                                                                                                                                                 |
| `Step failed: Apply migrations` or `Step failed: Give the API its access`                                      | Azure may have dropped the connection, which often shows as SQL error `1223`. If it fails again, a migration doesn't work with the live database. The site stays on its previous version either way | Re-run the workflow first, which is safe. If it fails again at `Apply migrations`, the log names the migration and the SQL error number. Fix it in a new pull request. If the migration was only partly applied, the fix must work from there, because tables are never rolled back                                                    |
| A deployment fails after the pull request that added the Key Vault was reverted                                | Without that pull request's settings, Terraform tries to delete the vault for good, which the deploy identity may not do                                                                            | Merge a pull request that puts the Key Vault back. Sign-in needs it                                                                                                                                                                                                                                                                    |
| `Deployments may not delete ... Nothing in Azure was changed.`                                                 | A merged pull request removes the SQL server or database, or changes its name, region or another setting that Azure can't change in place. Terraform would delete the database and its data         | Revert that pull request, or correct it in a new one. Every deployment fails until then. To delete the database on purpose, do [step 9.1](#91-remove-the-site)                                                                                                                                                                         |
| The same error, but no pull request changed the server or the database                                         | Creating the server or database failed partway, so Terraform marked it to be replaced                                                                                                               | Check it in the Azure portal. If it looks right, do step 1.3, then the first block and `init` command of step 6.1. Run `terraform -chdir=infrastructure untaint <name in the error>`, then re-run the workflow. If it is new, empty and broken, do step 9.1, which removes the whole site, then select **Re-run all jobs**             |
| `Error acquiring the state lock`                                                                               | Another run is using the state, or a stopped run left it locked                                                                                                                                     | Check that no deployment is running (`gh run list --workflow build-and-test.yml`). Then do the first terminal block of step 6.1 and its `init` command, and run `terraform -chdir=infrastructure force-unlock <ID>` with the lock ID from the error                                                                                    |
| `It answers 403`, or the live site's API answers 403                                                           | The Free tier's 60 CPU minutes for the day have run out                                                                                                                                             | Wait until the next day (UTC), then select **Re-run all jobs**, because the tested files may have been deleted by then. Usage is in the Azure portal, under the App Service plan's **Quotas**                                                                                                                                          |
| `The Operations API did not answer with the new version`, and its last answer was 503 or 000                   | The API couldn't start, often because a sign-in key is missing. The key may be new, or the vault was deleted for good                                                                               | In the Azure portal, open the App Service's **Log stream**. If it names `SignIn:SigningKey` or `SignIn:EncryptionKey`, do steps 7.1 and 7.2, then re-run the workflow                                                                                                                                                                  |
| The accounts API answers 401                                                                                   | `Accounts--ApiKey` is missing, Postman has another key, or the API started before you changed the key                                                                                               | Do the check in step 7.3, [restart the API](#restart-the-api), and copy the key into Postman again                                                                                                                                                                                                                                     |
| `We're having trouble signing you in` every time, not only after a quiet period                                | The API can't reach the database, or the month's free database allowance has run out                                                                                                                | Do step 6.5. If it prints `1` twice, look at **Free monthly vCore amount** on the database's **Overview** in the Azure portal                                                                                                                                                                                                          |
| `Username or password is incorrect.` for a password that is right                                              | 5 wrong passwords in a row locked the account for 15 minutes                                                                                                                                        | Wait 15 minutes, or set a new password as in step 7.4                                                                                                                                                                                                                                                                                  |
| `Step failed: Register the Operations Portal` or `Step failed: Delete old sign-in records`                     | Azure may have dropped the connection                                                                                                                                                               | Re-run the workflow, which is safe. The site stays on its previous version until then                                                                                                                                                                                                                                                  |
| `There is no previous version to put back.`                                                                    | The first deployment failed                                                                                                                                                                         | Fix the error above it, then re-run the workflow                                                                                                                                                                                                                                                                                       |
| A deployment failed, the previous version is back, but an Azure setting is still wrong                         | A failed run puts back the two apps, not the settings that Terraform had already changed                                                                                                            | Revert the pull request that caused it. Merging the revert deploys again and puts the settings back                                                                                                                                                                                                                                    |
| The newest merge's deploy job was cancelled, and its version isn't live                                        | Only one deployment can wait while another runs. An older run started waiting later and took its place                                                                                              | Open the newest merge's run and select **Re-run all jobs**                                                                                                                                                                                                                                                                             |
| Someone cancelled a deploy job while it was running                                                            | GitHub skips the steps that put back the previous versions, so the site can be half updated                                                                                                         | Do [Recover from a cancelled deployment](#recover-from-a-cancelled-deployment)                                                                                                                                                                                                                                                         |
| The deploy job can't find the artifact named `deployment`                                                      | The artifact (the tested files that one job passes to another) is deleted after a day                                                                                                               | Select **Re-run all jobs**, not **Re-run failed jobs**                                                                                                                                                                                                                                                                                 |

To re-run a workflow, open the failed run and select **Re-run jobs**.

### Recover from a cancelled deployment

Don't cancel a deploy job while it is running, even if it looks stuck. It stops by itself after its time limits and then puts back the previous versions. Cancelling skips that. If it was cancelled anyway:

1. If a newer merge is already deploying, wait for that run instead and skip item 2. It replaces whatever the cancelled run left.
2. Otherwise open the cancelled run and select **Re-run all jobs**. It deploys the same version again.
3. If the run reports `Error acquiring the state lock` or `already exists`, do the fix in that error's row above, then select **Re-run all jobs** again.
4. If the run fails for another reason, revert the pull request that it was deploying and merge the revert. Don't rely on the failed run to put everything back: the cancelled run may already have switched the Operations web, and then the new version counts as its previous one.

**Check:** the live address shows the sign-in page, and the run's summary says `The new version is live on Azure`. If the job was cancelled at the very end, the summary is missing and the deploy job's log says `this version is already live` instead.

### Link the API to its identity again

Do this after the identity `dmd-downs-ops-wus2-api-id` was deleted and created again while the API stayed. Do step 1.3 first if this is a new terminal. Then:

```bash
API_IDENTITY_ID=$(az_value identity show --name dmd-downs-ops-wus2-api-id --resource-group "$RESOURCE_GROUP" --query id)
az webapp identity remove --name dmd-downs-ops-wus2-api-as --resource-group "$RESOURCE_GROUP" \
  --identities "$API_IDENTITY_ID" --output none
az webapp identity assign --name dmd-downs-ops-wus2-api-as --resource-group "$RESOURCE_GROUP" \
  --identities "$API_IDENTITY_ID" --output none
```

**Why:** the new identity has the same name but new IDs, and the App Service keeps the old ones. The next deployment gives the new identity its access to the database.

**Check:** repeat step 6.5 in a new SSH page. It prints `1` twice.

### Remove a resource that Terraform didn't record

Only do this when Terraform says that a resource already exists. Its error names the resource, such as `azurerm_container_app.operations_web`. Delete only that one: the next deployment creates it again.

Do step 1.3 first if this is a new terminal. Then list what is in Azure:

```bash
az resource list --resource-group "$RESOURCE_GROUP" --query "[].{name:name, state:provisioningState}" --output table
```

The list leaves out firewall rules and role assignments. If the resource is neither `Succeeded` nor `Failed`, Azure is still working on it. Wait a few minutes and list again. Then run the command for the resource in the error:

| Resource in the error                                  | Command                                                                                                                                  |
| ------------------------------------------------------ | ---------------------------------------------------------------------------------------------------------------------------------------- |
| `azurerm_container_app.operations_web`                 | `az containerapp delete --name dmd-downs-ops-wus2-web-ca --resource-group "$RESOURCE_GROUP" --yes`                                       |
| `azurerm_container_app_environment.downs`              | `az containerapp env delete --name dmd-downs-wus2-cae --resource-group "$RESOURCE_GROUP" --yes`                                          |
| `azurerm_linux_web_app.operations_api`                 | `az webapp delete --name dmd-downs-ops-wus2-api-as --resource-group "$RESOURCE_GROUP" --keep-empty-plan`                                 |
| `azurerm_service_plan.downs`                           | `az appservice plan delete --name dmd-downs-wus2-asp --resource-group "$RESOURCE_GROUP" --yes`                                           |
| `azurerm_mssql_server.downs`                           | `az sql server delete --name dmd-downs-wus3-sql --resource-group "$RESOURCE_GROUP" --yes`                                                |
| `azurerm_mssql_firewall_rule.azure_services`           | `az sql server firewall-rule delete --name AllowAzureServices --server dmd-downs-wus3-sql --resource-group "$RESOURCE_GROUP"`            |
| `azapi_resource.database`                              | `az sql db delete --name dmd-downs-wus3-sqldb --server dmd-downs-wus3-sql --resource-group "$RESOURCE_GROUP" --yes`                      |
| `azurerm_key_vault.downs`                              | `az keyvault delete --name dmd-downs-wus2-kv --resource-group "$RESOURCE_GROUP"`                                                         |
| `azurerm_user_assigned_identity.operations_api`        | `az identity delete --name dmd-downs-ops-wus2-api-id --resource-group "$RESOURCE_GROUP"`                                                 |
| `azurerm_role_assignment.operations_api_reads_secrets` | `az role assignment delete --role "Key Vault Secrets User" --scope "$GROUP_SCOPE/providers/Microsoft.KeyVault/vaults/dmd-downs-wus2-kv"` |
| `azurerm_consumption_budget_subscription.downs`        | None. In the Azure portal, open **Cost Management > Budgets** for the subscription and delete `dmd-downs-budget`                         |

Deleting the SQL server or the database also deletes the data. A deleted Key Vault keeps its secrets, and the next deployment recovers it. If you delete the API's identity, also do [Link the API to its identity again](#link-the-api-to-its-identity-again) after the next deployment.

**Check:** the resource is gone from the list, or from the **Budgets** page. Then run `terraform apply` again as in step 6.1, or re-run the workflow.

### Switch off the Operations web quickly

Do this if a budget email arrives and you don't know why. Anyone can open the Operations web, and visits that never stop use up the free allowance and then cost money. The emails can arrive a day or two after the spending, and they don't stop it.

Use either the terminal or the Azure portal.

**In the terminal:** do step 1.3 first if this is a new terminal. Then:

```bash
az containerapp ingress disable --name dmd-downs-ops-wus2-web-ca --resource-group "$RESOURCE_GROUP" --output none
```

**In the Azure portal:**

1. Open the container app `dmd-downs-ops-wus2-web-ca` and select **Ingress** in its menu.
2. Clear **Enabled**, then select **Save**.

**Check:** the live address no longer shows the Operations web. The Operations API stays on, but its Free tier can't cost anything.

To see what the money was spent on, open **Cost Management > Cost analysis** in the Azure portal.

To switch the Operations web on again, use either of these:

- **In the terminal:** repeat step 6.1, where the plan says `1 to change`.
- **In the Azure portal:** on the same **Ingress** page, select **Enabled** and check these settings, then select **Save**:

  | Setting              | Value                               |
  | -------------------- | ----------------------------------- |
  | Ingress traffic      | **Accepting traffic from anywhere** |
  | Ingress type         | **HTTP**                            |
  | Transport            | **Auto**                            |
  | Insecure connections | Not allowed                         |
  | Target port          | `8080`                              |

**Check:** the live address shows the sign-in page again.

The next merge that changes more than documentation also switches it on, however you switched it off.

## 9. Remove everything

To remove only the site and keep the setup, do step 9.1. The next merge to `main` then creates the site again, even if it changes only documentation, and the Operations web gets a new address. To keep the site removed, do step 9.2 too, before anything is merged.

### 9.1 Remove the site

Do step 1.3, then the first block and the `init` command of step 6.1. Then:

```bash
terraform -chdir=infrastructure destroy
```

This can take 20 to 30 minutes. It deletes the database with everything in it.

**Check:** it ends with `Destroy complete!`

Azure keeps the deleted Key Vault, with its secrets, for 7 days. If the site is created again in that time, it gets the same vault back, with its keys. Your own access to its secrets isn't recovered, so do step 7.1 again if you need it. The accounts were in the database, so create them again as in step 7.4. To delete the vault for good now, which can't be undone:

```bash
az keyvault purge --name dmd-downs-wus2-kv --location "$LOCATION"
```

Before the site can be deployed again, its new vault then needs new keys. The first deployment creates the vault and fails, then you do steps 7.1 to 7.3 and select **Re-run all jobs**.

**Check:** `az keyvault list-deleted --query "[].name"` doesn't list it.

### 9.2 Remove the GitHub settings

```bash
for name in AZURE_SUBSCRIPTION_ID AZURE_TENANT_ID AZURE_PREVIEW_CLIENT_ID AZURE_DEPLOY_CLIENT_ID BUDGET_ALERT_EMAIL; do
  gh secret delete "$name"
done
for name in AZURE_RESOURCE_GROUP TFSTATE_STORAGE_ACCOUNT TFSTATE_CONTAINER; do
  gh variable delete "$name"
done
```

**Why:** without these, workflows can't recreate the site. Their deploy job then fails after every merge, until you also remove the `deploy` job from [build-and-test.yml](../.github/workflows/build-and-test.yml).

**Check:** `gh secret list` and `gh variable list` no longer show them.

### 9.3 Remove the access in Azure

```bash
az lock delete --name keep-terraform-state --resource-group "$RESOURCE_GROUP" \
  --resource "$STORAGE_ACCOUNT" --resource-type Microsoft.Storage/storageAccounts
for identity in "$PREVIEW_IDENTITY" "$DEPLOY_IDENTITY"; do
  principal=$(az_value identity show --name "$identity" --resource-group "$RESOURCE_GROUP" --query principalId)
  if [ -n "$principal" ]; then
    az_value role assignment list --assignee "$principal" --all --query "[].id" |
      xargs az role assignment delete --ids
    az identity delete --name "$identity" --resource-group "$RESOURCE_GROUP"
  fi
done
az role definition delete --name "DOWNS Terraform Preview" --resource-group "$RESOURCE_GROUP"
az role definition delete --name "DOWNS Web App Name Check" --scope "$SUBSCRIPTION_SCOPE"
az role definition delete --name "DOWNS Deleted Vault Lookup" --scope "$SUBSCRIPTION_SCOPE"
```

**Why:** the lock also protects the roles on the state container, so it goes first. Deleting an identity before its role assignments would leave them behind.

**Check:** `az_value resource list --resource-group "$RESOURCE_GROUP" --query "[].name"` lists only the storage account.

### 9.4 Remove the state storage

Only do this after step 9.1. Without the state, Terraform can't remove the site for you.

```bash
az storage account delete --name "$STORAGE_ACCOUNT" --resource-group "$RESOURCE_GROUP"
```

**Check:** the command in step 9.3's check lists nothing. The resource group itself stays.

### 9.5 Remove the package

**Where:** the [package's page](https://github.com/users/davidderf/packages/container/package/downs-operations-web) on GitHub. Select **Package settings**, then **Delete this package** under **Danger Zone**.
