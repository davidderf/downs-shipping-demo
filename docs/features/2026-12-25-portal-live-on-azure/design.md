# The Operations Portal is live on Azure and updates on every merge

**Issue:** #16 (task 1.3 of #1)

**Branch:** `feature/16-portal-live-on-azure`

**PHI, PII or money:** Yes. The budget alert uses the repo owner's email address, which is stored as a GitHub secret and in the Terraform state. The Operations Portal handles no customer data yet.

## Terms

| Term           | Meaning                                                                                                     |
| -------------- | ----------------------------------------------------------------------------------------------------------- |
| Operations web | The Operations Portal's React frontend, in `/src/apps/operations-portal/web`. Issue #16 calls it "the page" |
| Operations API | The Operations Portal's .NET API, in `/src/apps/operations-portal/api`. Issue #16 calls it "the API"        |

## Why

Hosting and sign-in problems should show up now, while there is time to fix them, not after features depend on the site. The repo is also a portfolio piece, so visitors should be able to see that the deployment is automated and managed by Terraform.

## Goals

- Anyone can open the live Operations web and see the Operations API's greeting.
- A merge to `main` updates Azure, the Operations API and the Operations web with no manual step. A failed deployment leaves the previous version live.
- A pull request previews Azure changes without making any.
- The owner can do the one-time setup from the guide, correctly, the first time.

## Not included

- A test environment, custom domain, database, Key Vault, sign-in or queue.
- Automated browser checks and the root README's "Infrastructure" section (#6).
- The DOWNS look (#17).

## Constraints

- Cost stays under $2 a month, using only the resources in the project context.
- The repo, its workflow logs and its workflow files are public. No subscription ID, tenant ID or email address may appear in them.
- F1 has no deployment slots or Always On, and allows 60 CPU minutes a day.
- APIs run as .NET code on Linux App Service. Their Docker images are only for running locally.
- Terraform uses the owner's existing resource group and never creates, changes or deletes it.

## Approaches

| Approach                                                                 | Trade-off                                                                                                                     |
| ------------------------------------------------------------------------ | ----------------------------------------------------------------------------------------------------------------------------- |
| **Terraform builds the hosting, the workflow deploys the apps (chosen)** | Matches the order in #16, and a bad version is quick to undo. Terraform doesn't record which version is live                  |
| Terraform does both                                                      | One tool and a full record, but undoing a version needs a second Terraform run, and every app change also touches the hosting |
| Azure pulls the newest version by itself                                 | Least workflow code, but the workflow can't tell whether the new version works, so it can't fail and go back                  |

## Design

### Azure resource names

Names follow [Azure's naming rules](https://learn.microsoft.com/en-us/azure/azure-resource-manager/management/resource-name-rules) and end with a short resource type.

| Kind of resource                 | Pattern                                       | Example                     |
| -------------------------------- | --------------------------------------------- | --------------------------- |
| Belongs to one app               | `dmd-downs-<app>-wus2-<part>-<resource type>` | `dmd-downs-ops-wus2-api-as` |
| Shared by the resource group     | `dmd-downs-wus2-<resource type>`              | `dmd-downs-wus2-asp`        |
| Storage account (no `-` allowed) | `dmddowns<use>wus2sa`                         | `dmddownstfwus2sa`          |

### Azure resources

Terraform code is in `/infrastructure`. Everything is in West US 2, in `dmd-downs-wus2-rg`, except the budget alert, which covers the subscription.

Terraform creates:

| Resource                          | Name                        | Settings                                                                                                    |
| --------------------------------- | --------------------------- | ----------------------------------------------------------------------------------------------------------- |
| App Service plan                  | `dmd-downs-wus2-asp`        | Linux, F1. Later APIs can share it                                                                          |
| Operations API (App Service)      | `dmd-downs-ops-wus2-api-as` | Azure's built-in .NET 10 for Linux. HTTPS only, FTP and password-based publishing off, Always On off        |
| Container Apps environment        | `dmd-downs-wus2-cae`        | No Log Analytics workspace, so logs can only be watched live. Later container apps can share it             |
| Operations web (Container App)    | `dmd-downs-ops-wus2-web-ca` | 0.25 vCPU, 0.5 GiB, 0 to 1 copies, HTTP redirected to HTTPS, one version live at a time                     |
| Budget alert for the subscription | `dmd-downs-budget`          | $5 a month for the whole subscription. Emails the owner at $1 spent, $2 forecast for the month and $5 spent |

The owner creates these once, and Terraform doesn't manage them:

| Resource                         | Name                                                 |
| -------------------------------- | ---------------------------------------------------- |
| Resource group (already exists)  | `dmd-downs-wus2-rg`                                  |
| Storage account for Terraform    | `dmddownstfwus2sa`, with a container named `tfstate` |
| Managed identity for previews    | `dmd-downs-gh-wus2-preview-id`                       |
| Managed identity for deployments | `dmd-downs-gh-wus2-deploy-id`                        |

- The resource group name is an input. Terraform looks the group up, so a wrong name fails before anything is created.
- Terraform sets both addresses itself. The Operations web's address is its name plus the Container Apps environment's domain, so the Operations API's `PortalOrigin` doesn't depend on the Operations web existing first.
- Terraform ignores changes to the live versions (the Operations web's image and the Operations API's `commit` tag), because the workflow sets them.
- Terraform doesn't register Azure resource providers. The owner does that once.

### Who can do what in Azure

Each managed identity trusts only GitHub runs from this repo, using the immutable subject format.

| Identity | Trusted for                 | Access                                                                                                                                                                                                                                          |
| -------- | --------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Preview  | Pull requests               | Reader on the resource group, Storage Blob Data Reader on the state container, Cost Management Reader on the subscription, and a small custom role on the resource group for the settings Reader can't see                                      |
| Deploy   | Workflows running on `main` | Contributor on the resource group, Storage Blob Data Contributor on the state container, Cost Management Contributor on the subscription, and a small custom role on the subscription that only checks whether an App Service name is available |

The custom role exists because Terraform reads app settings through Azure actions that Reader doesn't include. It holds only the actions Terraform is shown to need, which the trial run finds.

### Terraform state

- Terraform records what it manages in one state file, `downs.tfstate`, in the storage account's private `tfstate` container.
- Public access and storage keys are off. Blob versioning and soft delete (30 days) are on.
- The owner gets Storage Blob Data Contributor on the container too, because creating a storage account doesn't give access to its data.
- The state file doesn't exist until Terraform first runs with permission to write it. The owner's first `terraform apply`, in the trial run, creates it. This must happen before the first pull request preview, because the preview can only read and would fail trying to create the file.
- A delete lock on the storage account stops the deploy identity from removing it.

### Pull request preview

- Runs when a pull request from this repo is opened or updated and changes a file in `/infrastructure` other than Markdown, or the preview workflow. It is skipped for forks.
- Runs `terraform plan` without taking the state lock, because its identity can't write.
- Posts one comment on the pull request and updates it on later pushes: the counts to add, change and destroy, then each resource's Terraform name and action. A replaced resource counts as one added and one destroyed.
- The comment is built from only those fields. The full plan is not printed or uploaded.

### Deployment

`build-and-test` calls a separate deploy workflow after its checks pass on a push to `main`. Only the deploy job gets Azure and package access. Deployments run one at a time, and a newer one never cancels one that is running. If a person cancels one, nothing is put back, and the setup guide says how to recover. An old run can't put an older version live: to undo a change, revert it in a new pull request.

What the check builds, the deployment uses:

| App            | Deployed as                                                         | How its live commit is known                          |
| -------------- | ------------------------------------------------------------------- | ----------------------------------------------------- |
| Operations API | A ZIP file of the published .NET code, which Azure runs as one unit | A `commit` tag on its App Service, set after it works |
| Operations web | A Docker image in GitHub Container Registry, `downs-operations-web` | The image's tag                                       |

1. **Decide.** Read the live commit of both apps. Stop if the live version is newer than this run's commit, or if every change since the live version is documentation. If a commit is missing or unknown, or the two differ, deploy.
2. **Publish.** Push the Operations web image, tagged with the commit.
3. **Apply.** Run `terraform apply`. The log shows only the counts and any error messages, not the plan or its values.
4. **Deploy the Operations API.** Upload the ZIP file, then wait up to 10 minutes for the API to answer with the new commit.
5. **Deploy the Operations web.** Switch to the new image, then wait for Azure to report that version ready and for the site to load.
6. **Report.** List each live resource by Terraform name, type and region on the workflow run's page, using only those fields.

If step 3, 4 or 5 fails, the workflow puts back the previous version of both apps where they changed, checks that they answer, and finishes as failed:

- **Operations API:** rebuilt from its previous commit and uploaded again. F1 has no deployment slots, and rebuilding avoids storing old ZIP files.
- **Operations web:** switched back to its previous image.
- If putting them back also fails, the workflow says so plainly.
- Step 3 is included because Terraform can replace an app, and a new app starts without its live version.

Comparing with what is live, rather than with the previous merge, means that a failed or skipped deployment is picked up by the next one.

The Operations API gets a public `GET /api/commit-version` endpoint that returns the commit it was built from. Without it, the workflow could mistake the old version, still answering during a restart, for the new one.

### Operations web behavior

- Shows "Loading…" whenever it is waiting for the Operations API, including after **Try again**. This replaces #15's behavior of keeping the error message during a retry, because a retry can now take up to a minute.
- Gives up 60 seconds after the request starts, then shows the friendly message and **Try again**.

### GitHub settings

| Setting                                                                              | Kind     |
| ------------------------------------------------------------------------------------ | -------- |
| Subscription ID, tenant ID, budget email address, and the two identities' client IDs | Secret   |
| Resource group, state storage account and state container names                      | Variable |

The IDs aren't credentials. They are stored as secrets so GitHub hides them if an error message prints one.

### Setup guide (`/infrastructure/README.md`)

Follows the audience, content and format that #16 lists. Its order:

1. Tools to install and sign in to
2. Azure: resource providers, state storage, the two identities, their roles and their GitHub trust
3. GitHub: secrets and variables
4. Operations web image: publish it once from the owner's computer, tagged `setup`, make it public, and let this repo's workflows update it. Terraform needs an image to create a Container App, and new packages start private. The Operations API needs no such step, because an App Service can be created empty
5. A final check that everything is in place
6. Trial run (below)
7. Troubleshooting, and how to remove everything

Commands read IDs from Azure or GitHub instead of asking the owner to copy them where possible.

### Trial run before the merge

The deploy identity works only on `main`, so the first automated deployment happens at the merge. To find problems earlier, the owner uses their own Azure sign-in to:

1. Run `terraform apply` from the branch, then the deploy script, and open the live site.
2. Run the preview on a draft pull request, and add any missing actions to the custom role. The preview must run while the resources exist, or it can't show what is missing. The draft keeps the issue at In progress.
3. Run the deploy script with an Operations API that doesn't start, and check that the previous one comes back.
4. Turn on managed identity for the Operations API and check that it gets a token, then turn it off.
5. Leave the Operations API idle, then time how long it takes to answer.
6. Run `terraform destroy`, and check that everything the owner created remains.
7. Run `terraform apply` and the deploy script again straight away, to prove that every name can be reused. Then run `terraform destroy` once more, so the merge deploys from nothing.

The results for steps 4, 5 and 7 go in the project context. If managed identity doesn't work, the Operations API often takes over 60 seconds, or a name can't be reused, that is raised with the owner before the merge.

**What to expect when names are reused:** Azure holds a deleted App Service's web address, but [lets subscriptions in the same tenant reuse it immediately](https://learn.microsoft.com/en-us/azure/app-service/reference-dangling-subdomain-prevention). The storage account's name isn't affected, because `terraform destroy` doesn't remove it. The Operations web keeps its resource name, but its public address changes, because Azure puts a unique ID for the Container Apps environment in it. Terraform passes the new address to the Operations API. Any link to the live site, such as the one #6 adds to the root README, must be updated after a destroy.

## How it is checked

| Kind                 | Covers                                                                                                                                                    |
| -------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Operations web tests | "Loading…" on first load and retry, giving up at 60 seconds                                                                                               |
| Operations API tests | The commit endpoint works without sign-in                                                                                                                 |
| Script tests         | The deploy decision, each app failing, putting back failing, and the preview and resource list leaving out every other value. They use fake `az` commands |
| Terraform            | `terraform fmt -check` and `terraform validate` in the preview                                                                                            |
| Trial run            | Everything listed above                                                                                                                                   |
| After the merge      | The remaining acceptance criteria, checked on the live site and recorded in #16                                                                           |

## Existing files

- **Project context:**
  - Replace HCP Terraform with Blob Storage state in the "Pipeline access" and "Terraform" rows, and say that `terraform destroy` leaves the state storage.
  - Add the West US 2 region and the Azure naming patterns above.
  - Say that APIs deploy as code, and that only the Operations web's image is published.
  - Record that the owner checked the free allowances for West US 2 in the Azure pricing calculator, and remove the reminder to check them again.
  - Remove the finished deploy workflow item.
- **`build-and-test`:** passes the tested image and ZIP file to the deploy workflow. Its check name stays the same, because `main` requires it.

## Left to the builder

- Terraform file layout, exact versions (pinned) and script names.
- How the commit gets into the Operations API build, and what the endpoint returns when run locally.
- The budget's start date. Azure requires the first day of a month, and changing it later recreates the budget.
