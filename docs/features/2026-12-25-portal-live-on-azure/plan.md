# Operations Portal Live on Azure Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use executing-plans to implement this plan task-by-task.

**Goal:** The Operations Portal runs on Azure, and every merge to `main` updates its Azure resources, API and web automatically.

**Architecture:** Terraform manages the hosting, with its state in Azure Blob Storage. After `build-and-test` passes on `main`, a deploy workflow applies Terraform, uploads the Operations API as a ZIP file, switches the Operations web's image, and puts both back if anything fails. Pull requests get a read-only Terraform preview.

**Tech Stack:** Terraform 1.17.3, `azurerm` provider 5.16.0, GitHub Actions, Azure CLI, bash with `jq`, .NET 10, React 19

**Spec:** [design.md](design.md)

**Issue:** #16 "The portal page and API are live on Azure and update on every merge"

**Branch:** `feature/16-portal-live-on-azure`

## Global Constraints

- Region `westus2`. Resource group `dmd-downs-wus2-rg` is an input that Terraform only looks up.
- Resource names are exactly those in the design's "Azure resources" tables.
- No subscription ID, tenant ID, client ID, email address or secret in the repo, a workflow log, an artifact or a pull request comment. Commands that could print one use `--output none` or a narrow `--query`.
- Never print or upload a full Terraform plan or state.
- "Loading…" uses the single `…` character. Give up after 60 seconds.
- Production API endpoints are thin minimal APIs, mapped outside `Program.cs`, that pass their work to a handler. `GET /api/greeting` stays as it is, because it is temporary.
- APIs deploy as .NET code. Only the Operations web's image is published: `ghcr.io/davidderf/downs-operations-web`.
- Pin exact versions. In jobs that sign in to Azure, pin every action to a commit SHA with its version in a comment.
- Scripts live in `.github/scripts`, each with a `.test.sh` beside it that uses fake commands on `PATH`, like the existing ones. They must run in Git Bash on Windows too, because the owner runs them in the trial.
- Zero warnings. Format only changed files: Prettier, CSharpier, and `terraform fmt` for `.tf` files.

## Review Focus

1. The Operations API answers 403 during a deployment because F1's daily CPU minutes ran out: the deployment fails within its time limit and says the previous version could not be confirmed (Task 6).
2. The very first deployment fails: the workflow says there is no previous version to put back, and still fails (Task 6).
3. An apply fails, then a documentation-only merge follows: the failed change is still deployed (Task 5).
4. A plan or state holds an email address or subscription ID: neither appears in the preview or resource list (Task 4).
5. The Operations API accepts the request but never finishes its answer: the visitor sees the friendly message after 60 seconds, not "Loading…" forever (Task 2).

---

### Task 1: Commit version endpoint and deployment ZIP

**Files:**

- Create in `src/apps/operations-portal/api/CommitVersion/`: `CommitVersionEndpoints.cs`, `GetCommitVersionHandler.cs`
- Modify in `src/apps/operations-portal/api/`: `Program.cs`, `Downs.OperationsPortal.Api.csproj`
- Modify: `docs/references/project-context.md`
- Test in `tests/Downs.OperationsPortal.Api.Tests/`: `Unit/GetCommitVersionHandlerTests.cs`, `Integration/CommitVersionEndpointTests.cs`

**Interfaces:**

- Produces:
  - `GET /api/commit-version` returning `{ "commit": string }`
  - `internal static void MapCommitVersionEndpoints(this IEndpointRouteBuilder endpoints)` in `CommitVersionEndpoints`: the route and `AllowAnonymous()`, with no logic
  - `internal CommitVersionResponse GetCommitVersionHandler.Handle()`: writes the log entry, reads the API assembly's version and returns the response
  - `internal static string GetCommitVersionHandler.FromInformationalVersion(string? informationalVersion)`
  - `internal sealed record CommitVersionResponse(string Commit)`, beside the handler
  - `dotnet publish src/apps/operations-portal/api -c Release -p:SourceRevisionId=<commit> -p:DeploymentZip=<absolute path>`, which also writes the published files to that ZIP

- **Step 1: Write the failing tests.**

| Test                                            | Asserts                                                                                                           |
| ----------------------------------------------- | ----------------------------------------------------------------------------------------------------------------- |
| `FromInformationalVersion_ReturnsCommit`        | `1.0.0+abc123` gives `abc123`. `1.0.0`, `1.0.0+`, an empty string and `null` each give `unknown`                  |
| `CommitVersion_WithoutSignIn_ReturnsCommit`     | 200, and `commit` equals `FromInformationalVersion` of the API assembly's `AssemblyInformationalVersionAttribute` |
| `CommitVersion_LogsEntryAtDebug_AndNeverTheUrl` | Same pattern as the greeting test, with the entry `Getting commit version`                                        |

- **Step 2: Run** `dotnet test`. Expected: the new tests fail.
- **Step 3: Implement.** .NET adds `SourceRevisionId` to the informational version after a `+`. `Program.cs` only registers the handler as a singleton and calls `app.MapCommitVersionEndpoints()`. The endpoint gets the handler from dependency injection. Use a plain class, with no mediator library or handler interface. Move `CapturingLoggerProvider` to its own file, because two test classes now use it.
- **Step 4: Add the ZIP target** to the `.csproj`. It works the same on Windows and Linux, so no `zip` tool is needed:

  ```xml
  <Target Name="ZipForDeployment" AfterTargets="Publish" Condition="'$(DeploymentZip)' != ''">
    <ZipDirectory SourceDirectory="$(PublishDir)" DestinationFile="$(DeploymentZip)" Overwrite="true" />
  </Target>
  ```

- **Step 5: Add this row** to the Decisions table in `project-context.md`, after "API address": "API endpoints" | "Thin minimal APIs, mapped in their own files and not in `Program.cs`. Each passes its work to a handler class. `GET /api/greeting` is the one exception: it is temporary and will be removed".
- **Step 6: Run** `dotnet build` and `dotnet test`. Expected: zero warnings, all pass. Publish with `SourceRevisionId=abc123`, extract the ZIP, run it with `PortalOrigin` set, and check that the endpoint returns `abc123`.
- **Step 7: Format, stage and stop for review.** Commit: `#16 feature: Add commit version endpoint and deployment ZIP`

### Task 2: "Loading…" and the 60-second limit

**Files:**

- Modify in `src/apps/operations-portal/web/src/`: `App.tsx`, `greetingApi.ts`, `App.test.tsx`, `greetingApi.test.ts`

**Interfaces:**

- Consumes and produces: `fetchGreeting(): Promise<string>`, unchanged, but it now rejects after 60 seconds

- **Step 1: Write the failing `greetingApi` tests.** Spy on `AbortSignal.timeout` so it returns a signal the test controls:
  - `AbortSignal.timeout` is called with `60_000`, and `fetch` receives that signal.
  - When the signal aborts before a response, it rejects.
  - When the response has arrived but its body never finishes, it rejects once the signal aborts.
- **Step 2: Write the failing `App` tests.**
  - Before the first answer: an element with role `status` shows `Loading…`, with no alert or button.
  - After the greeting or a failure: `Loading…` is gone.
  - A `TimeoutError` shows the exact friendly message and **Try again**.
  - Replace "keeps the message, and sends one request, while trying again" with "shows Loading… while trying again": after one click the alert and button are gone, `Loading…` shows and `fetch` has been called twice in total. When that retry fails, the message and button return.
- **Step 3: Run** `npm test`. Expected: the new tests fail.
- **Step 4: Implement.** Pass the signal to `fetch`. In `App`, one `isLoading` state, starting as `true`, replaces `isRetrying`.
- **Step 5: Run** `npm test` and `npm run build`. Expected: all pass. With only the Operations web running, check "Loading…" and the message in a browser 375 pixels wide.
- **Step 6: Format, stage and stop for review.** Commit: `#16 feature: Show Loading and give up after 60 seconds`

### Task 3: Terraform for the hosting

**Files:**

- Create in `infrastructure/`: `versions.tf`, `variables.tf`, `main.tf`, `outputs.tf`, `.terraform.lock.hcl`
- Test: `infrastructure/tests/hosting.tftest.hcl`
- Modify: `.gitignore` (`.terraform/`, `*.tfstate*`, `*.tfplan`)

**Interfaces:**

- Produces:
  - Variables: `resource_group_name` (string), `budget_alert_email` (string, sensitive)
  - Outputs: `operations_api_name`, `operations_api_url`, `operations_web_name`, `operations_web_url`. URLs start with `https://` and have no trailing slash
  - Backend settings passed at `terraform init`: `-backend-config=storage_account_name=…` and `-backend-config=container_name=…`

- **Step 1: The owner installs Terraform 1.17.3 and `jq` 1.8.2.** The agent never installs tools on the owner's computer. It gives these commands and waits for the owner to confirm:

  ```powershell
  winget install --id Hashicorp.Terraform --exact --version 1.17.3 --source winget
  winget install --id jqlang.jq --exact --version 1.8.2 --source winget
  ```

  The owner then restarts VS Code, so that the agent's terminal finds the new tools. Check with `terraform version` and `jq --version`.

- **Step 2: Write the failing test** with `mock_provider "azurerm"`, so it needs no Azure access. Assert:
  - every resource name in the design's "Terraform creates" table, with location `westus2` and the supplied resource group
  - the plan is Linux `F1`. The API has HTTPS only on, Always On off, both basic publishing settings off, .NET `10.0`, and `WEBSITE_RUN_FROM_PACKAGE` set to `1`
  - `PortalOrigin` equals `https://dmd-downs-ops-wus2-web-ca.<mock environment domain>`, and `API_BASE_URL` equals the API's `https://` address
  - the Operations web has 0 to 1 copies, 0.25 CPU, `0.5Gi`, port 8080, external access on and insecure connections off
  - the environment has no log destination
  - the budget is 5, monthly, with one `Actual` notification at 100 percent, `GreaterThanOrEqualTo`, sent to the supplied address
- **Step 3: Run** `terraform init -backend=false`, then `terraform test`, in `infrastructure/`. Expected: FAIL.
- **Step 4: Implement**, using the 5.16.0 provider docs for argument names. The choices that aren't obvious:
  - Backend `azurerm` with `use_azuread_auth = true` and `key = "downs.tfstate"`. Leave out OIDC settings: workflows set `ARM_USE_OIDC`, and the owner uses their Azure CLI sign-in.
  - Provider: `resource_provider_registrations = "none"` and `storage_use_azuread = true`. The subscription comes from `ARM_SUBSCRIPTION_ID`.
  - The first image is `ghcr.io/davidderf/downs-operations-web:setup`. Ignore later changes to the Operations web's image and to the API's `commit` tag.
  - Budget start date: the first day of the current month from `plantimestamp()`, with changes to `time_period` ignored. Azure refuses a start date in a past month, so a fixed date would break a later destroy and apply.
- **Step 5: Lock the provider** for the owner's computer and GitHub: `terraform providers lock -platform=windows_amd64 -platform=linux_amd64`
- **Step 6: Run** `terraform fmt -check -recursive`, `terraform validate` and `terraform test`. Expected: all pass.
- **Step 7: Stage and stop for review.** Commit: `#16 feature: Add Terraform for the Operations Portal hosting`

### Task 4: Preview and resource list text

**Files:**

- Create in `.github/scripts/`: `plan-summary.sh`, `plan-summary.test.sh`, `resource-list.sh`, `resource-list.test.sh`

**Interfaces:**

- Produces:
  - `terraform show -json <plan file> | plan-summary.sh` prints Markdown
  - `terraform show -json | resource-list.sh` prints a Markdown table with the columns Terraform name, Type and Region

- **Step 1: Write the failing tests** with small JSON samples. Every sample also holds `pat@example.com` and `00000000-0000-0000-0000-000000000000` in resource values, variables and outputs, and every case asserts that neither is printed.

| Case                                              | Expected                                                                                    |
| ------------------------------------------------- | ------------------------------------------------------------------------------------------- |
| One created, one updated, one deleted             | `**1 to add, 1 to change, 1 to destroy**`, then a table with each Terraform name and action |
| Replaced, in either order                         | `1 to add, 0 to change, 1 to destroy`, with the action `replace`                            |
| Only unchanged resources and data lookups         | `No changes to Azure resources.`                                                            |
| Resource list with an app, budget and data lookup | The app shows `westus2`, the budget shows `Whole subscription`, and the lookup is left out  |
| Resource list with nothing in the state           | `Terraform manages no resources.`                                                           |
| Input that isn't JSON, for both scripts           | Exits 1 with one line on stderr that doesn't repeat the input                               |

- **Step 2: Run both tests.** Expected: FAIL.
- **Step 3: Implement** with `jq`, choosing only the allowed fields.
- **Step 4: Run both tests.** Expected: PASS.
- **Step 5: Stage and stop for review.** Commit: `#16 feature: Add public text for Terraform changes and resources`

### Task 5: Deploy decision

**Files:**

- Create in `.github/scripts/`: `needs-deploy.sh`, `needs-deploy.test.sh`

**Interfaces:**

- Consumes: `needs-build.sh`
- Produces: `needs-deploy.sh <live API commit> <live web commit> <this commit>` prints `true` or `false`, with a one-line reason on stderr. An unknown commit is passed as an empty string or `setup`

- **Step 1: Write the failing tests** in a temporary git repo with real commits:

| Case                                                             | Expected |
| ---------------------------------------------------------------- | -------- |
| Either live commit is empty, `setup` or not in the repo          | `true`   |
| The live commits differ, and neither is newer than this one      | `true`   |
| Code changed since the live commit                               | `true`   |
| Code changed, then a later commit changed only documentation     | `true`   |
| Only documentation changed, including `infrastructure/README.md` | `false`  |
| Both live commits are this commit                                | `false`  |
| Either live commit is newer than this one                        | `false`  |

- **Step 2: Run the test.** Expected: FAIL.
- **Step 3: Implement.** Check "newer" before "differ", using `git merge-base --is-ancestor`. Compare files with `git diff --name-only --no-renames`.
- **Step 4: Run the test.** Expected: PASS.
- **Step 5: Stage and stop for review.** Commit: `#16 feature: Add check for whether main needs deploying`

### Task 6: Deploy and restore script

**Files:**

- Create in `.github/scripts/`: `deploy-apps.sh`, `deploy-apps.test.sh`

**Interfaces:**

- Consumes: `/api/commit-version` and the publish command (Task 1)
- Produces: three commands. All read `RESOURCE_GROUP`, `API_NAME`, `API_URL`, `WEB_NAME` and `WEB_URL` from the environment.
  - `deploy-apps.sh live` prints `api_commit=…` and `web_image=…`. A value is empty when that app doesn't exist
  - `deploy-apps.sh deploy <commit> <API ZIP> <web image>`
  - `deploy-apps.sh restore <previous API commit> <previous web image>`
  - Time limits, which tests shorten: `API_WAIT_SECONDS` (default 600), `WEB_WAIT_SECONDS` (default 300)

**Behavior:**

- `deploy`: upload the ZIP with `az webapp deploy --type zip --async true`, then poll until the API returns the new commit. Then `az containerapp update --image`, poll until the latest revision is the latest ready one, and check that `WEB_URL` answers 200. Last, set the API's `commit` tag. Setting it only at the end means a failure at any point leaves the previous commit recorded.
- `restore`: skip an app that already runs its previous version. Rebuild the API's ZIP from its previous commit in a temporary `git worktree`. Always try both apps, even if one fails.
- `live` exits 1 if Azure can't be read for any reason other than a missing app, so a sign-in problem is never mistaken for "nothing is live".

- **Step 1: Write the failing tests** with fake `az`, `curl`, `dotnet` and `sleep`:

| Case                                                      | Expected                                                                                          |
| --------------------------------------------------------- | ------------------------------------------------------------------------------------------------- |
| `deploy` works                                            | API, then web, then tag. Exits 0                                                                  |
| The API still returns the old commit, then the new one    | Keeps waiting, then continues                                                                     |
| The API never returns the new commit                      | Exits 1. The web and the tag are not changed                                                      |
| The API returns 403                                       | Exits 1, and the message suggests checking F1's daily CPU minutes                                 |
| The web revision is never ready                           | Exits 1. The tag is not changed                                                                   |
| `restore` after the web failed                            | The API's ZIP is built from the previous commit, both apps are put back and checked. Exits 0      |
| `restore` when neither app changed                        | Nothing is uploaded or switched. Exits 0                                                          |
| `restore` when the API can't be put back                  | The web is still put back. Exits 1 with `Could not put back the previous Operations API.`         |
| `restore` with no previous version                        | Exits 1 with `There is no previous version to put back.`                                          |
| `live` with both apps, neither app, and a sign-in failure | Both values, two empty values, and exit 1                                                         |
| Every case                                                | Output from the fake `az` that contains `00000000-0000-0000-0000-000000000000` is never on stdout |

- **Step 2: Run the test.** Expected: FAIL.
- **Step 3: Implement.**
- **Step 4: Run the test.** Expected: PASS, in Git Bash and in a Linux container.
- **Step 5: Stage and stop for review.** Commit: `#16 feature: Add script to deploy and restore the Operations Portal`

### Task 7: Workflows

**Files:**

- Create in `.github/workflows/`: `deploy.yml`, `infrastructure-preview.yml`
- Modify: `.github/workflows/build-and-test.yml`, `src/apps/operations-portal/web/Dockerfile` (label `org.opencontainers.image.source`, which links the image to this repo)

**Interfaces:**

- Consumes: everything from Tasks 1 and 3 to 6
- Produces, for the setup guide:
  - Secrets: `AZURE_SUBSCRIPTION_ID`, `AZURE_TENANT_ID`, `AZURE_PREVIEW_CLIENT_ID`, `AZURE_DEPLOY_CLIENT_ID`, `BUDGET_ALERT_EMAIL`
  - Variables: `AZURE_RESOURCE_GROUP`, `TFSTATE_STORAGE_ACCOUNT`, `TFSTATE_CONTAINER`

- **Step 1: Change `build-and-test`.**
  - Run every new `.test.sh`, and `terraform fmt -check -recursive`, `validate` and `test`.
  - On a push only: publish the API ZIP with this commit, save the tested Operations web image, and upload both as one artifact kept for 1 day.
  - Add a `deploy` job that needs `build-and-test`, runs only on a push, calls `deploy.yml` with `secrets: inherit`, and is the only job with `id-token: write` and `packages: write`. The `build-and-test` job keeps its name and read-only access.
- **Step 2: Create `deploy.yml`** (`workflow_call`) with one job: concurrency group `deploy`, never cancelled halfway, 60-minute limit. In order:
  1. Check out the full history and download the artifact.
  2. Sign in to Azure as the deploy identity, and run `terraform init`.
  3. Read the app names from `terraform output`, then `deploy-apps.sh live`. With no outputs yet, nothing is live. Run `needs-deploy.sh`. Every later step is skipped when it prints `false`.
  4. Push the image to GitHub Container Registry, tagged with the commit.
  5. Run `terraform plan -out` with its output discarded, print `plan-summary.sh`, then apply that plan with standard output discarded. Errors go to stderr and are shown.
  6. Sign in to Azure again, because the first sign-in may have expired, then `deploy-apps.sh deploy`.
  7. If step 4, 5 or 6 failed: sign in again, then `deploy-apps.sh restore`.
  8. If everything worked: add `resource-list.sh` and both live addresses to the job summary.
- **Step 3: Create `infrastructure-preview.yml`.**
  - Runs on pull requests that change `infrastructure/**` except Markdown, this workflow or `plan-summary.sh`. Skipped when the pull request comes from a fork.
  - Access: `contents: read`, `id-token: write`, `pull-requests: write`.
  - Signs in as the preview identity, then `terraform init` and `terraform plan -lock=false -out` with output discarded.
  - Posts with `gh pr comment --edit-last --create-if-none`. If the plan fails, the comment says that the preview failed and links to the run, so an old preview is never left looking current.
- **Step 4: Check both workflows** with `actionlint` in Docker (`rhysd/actionlint`, pinned). Expected: no findings.
- **Step 5: Format, stage and stop for review.** Commit: `#16 feature: Add deploy and infrastructure preview workflows`
- **Step 6: After the commit is pushed,** nothing runs yet: `build-and-test` needs a pull request, which Task 9 opens.

### Task 8: Setup guide

**Files:**

- Create: `infrastructure/README.md`

**Interfaces:**

- Consumes: the names from Tasks 3, 6 and 7

- **Step 1: Write the guide** in the design's order. Every step has the parts #16 asks for: where, the exact clicks or command, why, and how to check it. Each GitHub term is explained where it first appears. The decisions it must follow:
  - Use one terminal throughout, Git Bash, and start with `export MSYS_NO_PATHCONV=1`. Without it, Git Bash changes Azure IDs that start with `/` into Windows paths.
  - Read IDs into shell variables with `az account show` and `az identity show`, and pass them straight to `gh secret set`. The owner never copies an ID or pastes one into a chat. `gh secret set BUDGET_ALERT_EMAIL` asks for the value itself.
  - Register `Microsoft.App`, `Microsoft.Web`, `Microsoft.ManagedIdentity`, `Microsoft.Storage` and `Microsoft.Consumption`.
  - Storage account: Standard LRS, public access off, storage keys off, versioning on, blob and container soft delete at 30 days, and a `CanNotDelete` lock.
  - Wait up to 10 minutes after giving the owner access to the container, because Azure role changes aren't instant.
  - Read the start of the GitHub trust subject with `gh api repos/{owner}/{repo}/actions/oidc/customization/sub --jq .sub_claim_prefix`, then add `:pull_request` for the preview identity or `:ref:refs/heads/main` for the deploy identity.
  - Custom role `DOWNS Terraform Preview`, starting with only `Microsoft.Web/sites/config/list/action`.
  - Sign Docker in with `gh auth refresh --scopes write:packages`, then `gh auth token | docker login ghcr.io --username <your GitHub username> --password-stdin`.
- **Step 2: Write the troubleshooting table**, with the error text, the cause and the fix for:
  - the Azure trust doesn't match the repo (`AADSTS70021` or `AADSTS700213`)
  - a role hasn't taken effect, or is missing (`AuthorizationPermissionMismatch`, `AuthorizationFailed`)
  - the preview ran before the state file existed
  - the resource group name is wrong
  - the Operations web image is still private
  - a resource provider isn't registered
  - an app name is taken
  - the state is still locked by a stopped run
  - the API answers 403 because F1's daily CPU minutes ran out
- **Step 3: Write "Remove everything"**: `terraform destroy`, then the lock, storage account, identities, role assignments, custom role, GitHub settings and package. Say that the next merge to `main` deploys the site again unless the GitHub settings are removed too, and that the Operations web's address changes when it is recreated.
- **Step 4: Check** every command's options against its `--help`, every link, and that a search for the owner's email address and for GUIDs finds nothing.
- **Step 5: Format, stage and stop for review.** Commit: `#16 task: Add one-time setup guide for Azure and GitHub`

### Task 9: Setup and trial run with the owner

The owner runs every step that signs in to Azure or changes it. The agent watches GitHub, explains, and fixes the guide or code when a step is unclear or wrong. Each fix is its own reviewed commit, with a failing test first when it is a code bug.

- **Step 1:** The owner follows the guide up to its final check.
- **Step 2:** The owner applies Terraform, then runs `deploy-apps.sh deploy`, both from the branch. Expected: the live Operations web shows `Hello from the DOWNS API`. Both `http://` addresses redirect to HTTPS or are refused. A call with `Origin: https://other.example.com` gets no `Access-Control-Allow-Origin` header. The state file's address is refused without signing in.
- **Step 3:** After the owner agrees, open a **draft** pull request with `Closes #16` and the `## Commits` section. Expected: `build-and-test` passes, and the preview comment says `No changes to Azure resources.` If the preview is denied an action, add that action to the custom role and the guide, then re-run it.
- **Step 4:** The owner deploys a ZIP that holds only a text file, with `API_WAIT_SECONDS=120`. Expected: it fails, and `deploy-apps.sh restore` brings the previous version back.
- **Step 5:** The owner turns on the API's managed identity and checks for a token as the guide describes, then turns it off.
- **Step 6:** After at least 30 idle minutes, time the first answer from the API. Repeat twice.
- **Step 7:** The owner destroys, checks that the resource group, storage account and identities remain, applies and deploys again straight away, then destroys again. Expected: no name is refused.
- **Step 8:** Raise with the owner before continuing: managed identity not working, any wake-up over 60 seconds, or a refused name.

### Task 10: Project context

**Files:**

- Modify: `docs/references/project-context.md`

- **Step 1: Make the five changes** in the design's "Existing files" list.
- **Step 2: Record the trial results:** whether F1 supports managed identity, how long the API takes to wake up, and that names can be reused straight away.
- **Step 3: Check** the whole file for `HCP`, for API images and for the old allowance reminder. Expected: none left. Check that West US 2 supports the planned Azure SQL free offer and Flex Consumption, using Microsoft's pages, and tell the owner if either doesn't.
- **Step 4: Format, stage and stop for review.** Commit: `#16 task: Record Azure hosting decisions in the project context`

## Closing checks

Before the reviews:

- `dotnet clean`, `dotnet build` and `dotnet test`: zero warnings, all pass
- `npm test` and `npm run build` in the Operations web, every `.test.sh`, and `terraform fmt -check`, `validate` and `test`: all pass
- `docker compose up` still shows the greeting locally
- The draft pull request's comment and workflow logs contain no subscription ID, tenant ID, client ID or email address

After the merge, record each result in a comment on #16:

- The merge deployed from nothing with no manual step, and the run lists the live resources
- The live site shows the greeting, and "Loading…" first after an idle period
- The Azure settings match the design: tiers, scale, resource group, roles and budget
- A later documentation-only merge deploys nothing
