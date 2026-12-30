# Protect the Live Database Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use executing-plans to implement this plan task-by-task.

**Goal:** A deployment that would delete or replace the live SQL server or database fails before it changes anything in Azure.

**Architecture:** A Bash script reads the saved Terraform plan as JSON and fails when it deletes a protected resource. The deploy workflow runs it between the plan summary and the apply, on the same plan file.

**Tech Stack:** Bash, jq, Terraform 1.17.3, GitHub Actions

**Spec:** [design.md](design.md)

**Issue:** #37 "A deployment can't delete the live database"

**Branch:** `chore/37-protect-live-database`

## Global Constraints

- Workflow logs are public. Print nothing from the plan except a resource's Terraform type and name: no address, ID, email address or jq error text.
- The exact message, one line for each resource, on stderr: `Deployments may not delete <type>.<name>. Nothing in Azure was changed.`
- If the script can't tell whether a plan is safe, it fails.
- `terraform destroy` on the owner's computer keeps working. Don't use `prevent_destroy`, and don't change any `.tf` file.
- Match the style of `plan-summary.sh` and `plan-summary.test.sh`, including removing the Windows line endings that jq writes.
- Test data is obviously fake, such as `pat@example.com`.
- Format only changed files. The agent never runs commands that change Azure or install tools.

## Review Focus

All five are tested in Task 1.

1. Someone renames the database's Terraform resource while replacing it: it is still refused, because the check goes by the kind of resource.
2. Someone changes the Azure API version, or writes the type in different letter case: it is still refused.
3. A resource's address includes a private value, such as `["pat@example.com"]`: the message leaves it out.
4. The plan deletes an `azapi_resource` without saying what kind it is: the script fails, because it may be the database.
5. A `removed` block makes Terraform stop managing the database without deleting it (the action `forget`): this is allowed, because the data stays.

---

### Task 1: Script that refuses to delete the database

**Files:**

- Create: `.github/scripts/refuse-database-deletion.sh`
- Test: `.github/scripts/refuse-database-deletion.test.sh`

**Interfaces:**

- Produces: `terraform show -json <plan file> | refuse-database-deletion.sh`. Exits 0 and prints nothing when the plan is allowed. Exits 1 with the message on stderr when it isn't.

Steps:

- **Step 1: Write the failing test.** Reuse the shape of `plan-summary.test.sh`: a `change` helper, a `plan` helper, and a `check` that compares the exit code, stdout and stderr exactly and fails if the output contains `pat@example.com` or `00000000-0000`. Here `change` also takes the Azure type, which it puts in `change.before.type`. Every change has an address, `before` and `after` that hold private values.

  | Test                                             | Plan                                                                                                                                                                       | Exit | Resources named in stderr                      |
  | ------------------------------------------------ | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ---- | ---------------------------------------------- |
  | `delete-database`                                | `azapi_resource.database`, `Microsoft.Sql/servers/databases@2023-08-01`, `["delete"]`                                                                                      | 1    | `azapi_resource.database`                      |
  | `replace-database`, once for each order          | Same, `["delete", "create"]` and `["create", "delete"]`                                                                                                                    | 1    | `azapi_resource.database`                      |
  | `delete-each-kind`                               | `azurerm_mssql_server.downs`, `azurerm_mssql_database.downs` and an `azapi_resource.server` of type `Microsoft.Sql/servers@2023-08-01`                                     | 1    | All three, in plan order                       |
  | `renamed-resource`                               | `azapi_resource.other` of the database type, `["delete"]`, and `azapi_resource.database`, `["create"]`                                                                     | 1    | `azapi_resource.other`                         |
  | `other-version-and-case`                         | `azapi_resource.database`, `microsoft.sql/Servers/Databases@2030-01-01`, `["delete"]`                                                                                      | 1    | `azapi_resource.database`                      |
  | `create-update-forget`                           | The server with `["update"]`, then the database with `["create"]`, `["update"]`, `["no-op"]` and `["forget"]`                                                              | 0    | None                                           |
  | `delete-other-resources`                         | `azurerm_mssql_firewall_rule.azure_services`, `azurerm_key_vault.downs` and an `azapi_resource` of type `Microsoft.Sql/servers/firewallRules@2023-08-01`, all `["delete"]` | 0    | None                                           |
  | `no-resources`                                   | `{"format_version": "1.2"}`                                                                                                                                                | 0    | None                                           |
  | `unknown-azapi-kind`                             | `azapi_resource.database`, `["delete"]`, with no type in `before`                                                                                                          | 1    | None. The message for unreadable input instead |
  | `not-json`, `broken-json`, `other-json`, `empty` | The same inputs as in `plan-summary.test.sh`                                                                                                                               | 1    | None. The message for unreadable input instead |

  The message for unreadable input is `The Terraform plan could not be checked for database deletions. Nothing in Azure was changed.`

- **Step 2: Run it to see it fail.** Run `bash .github/scripts/refuse-database-deletion.test.sh`. Expected: every test prints `FAIL`, because the script doesn't exist.

- **Step 3: Write the script.** One jq program lists the `<type>.<name>` of each managed resource in `.resource_changes[]?` whose `.change.actions` includes `delete` and whose kind is protected:
  - `type` is `azurerm_mssql_server` or `azurerm_mssql_database`, or
  - `type` is `azapi_resource`, and `.change.before.type`, in lower case and without the `@` and API version, is `microsoft.sql/servers` or `microsoft.sql/servers/databases`. A missing type is an error, so the script fails.

- **Step 4: Run it to see it pass.** Run every script test, as `build-and-test` does:

  ```bash
  for test in .github/scripts/*.test.sh; do bash "$test" || echo "FAILED: $test"; done
  ```

  Expected: every line starts with `PASS`, or is a test's own success output, and no line starts with `FAIL`.

- **Step 5: Stage and stop for review.** Stage both files by path. Suggested commit message: `#37 task: Add a check that refuses to delete the live database`

### Task 2: Check the script against a real plan

The tests in Task 1 use made-up plans. This proves that the script understands what Terraform writes for the live database. It only reads from Azure, and nothing is committed.

- **Step 1: The owner prepares Git Bash** from the repo's folder, on this branch: step 1.3 of the [setup guide](../../../infrastructure/README.md#13-set-the-names), then the first terminal block and the `init` command of [step 6.1](../../../infrastructure/README.md#61-create-the-azure-resources). Don't run its `apply`.

- **Step 2: The owner runs the check.** It plans three times: as the code is, with the database renamed, and with the server renamed.

  ```bash
  check_plan() {
    terraform -chdir=infrastructure plan -lock=false -out=.terraform/check.tfplan >/dev/null &&
      terraform -chdir=infrastructure show -json .terraform/check.tfplan |
      bash .github/scripts/refuse-database-deletion.sh
    echo "$1: exit ${PIPESTATUS[*]}"
  }
  check_plan "unchanged"
  sed -i 's/"dmd-downs-wus3-sqldb"/"dmd-downs-wus3-sqldb-check"/' infrastructure/data.tf
  check_plan "database renamed"
  git restore infrastructure/data.tf
  sed -i 's/"dmd-downs-wus3-sql"/"dmd-downs-wus3-sql-check"/' infrastructure/data.tf
  check_plan "server renamed"
  git restore infrastructure/data.tf
  rm infrastructure/.terraform/check.tfplan
  ```

  Expected:

  ```text
  unchanged: exit 0 0
  Deployments may not delete azapi_resource.database. Nothing in Azure was changed.
  database renamed: exit 0 1
  Deployments may not delete azapi_resource.database. Nothing in Azure was changed.
  Deployments may not delete azurerm_mssql_server.downs. Nothing in Azure was changed.
  server renamed: exit 0 1
  ```

  The last two messages can be in either order. If a result differs, stop, add a failing test to Task 1 that shows the difference, and fix the script.

- **Step 3: Check that nothing is left over.** Run `git status --short infrastructure`. Expected: no output.

### Task 3: Run the check in every deployment

**Files:**

- Modify: `.github/workflows/deploy.yml`, step "Update the Azure resources"
- Modify: `infrastructure/README.md`, the table in "7. Troubleshooting"
- Modify: `docs/references/project-context.md`, the "Database changes" row

**Interfaces:**

- Consumes: `refuse-database-deletion.sh` from Task 1.

Steps:

- **Step 1: Add the check to the workflow**, between the plan summary and `apply-plan.sh`, so the summary is in the log when a plan is refused:

  ```bash
  terraform -chdir=infrastructure show -json "$plan" | bash .github/scripts/refuse-database-deletion.sh
  ```

  The step's shell already stops at the first command that fails, including inside a pipe (`shell: bash` in the workflow's `defaults`).

- **Step 2: Add the troubleshooting row**, after the row about the reverted Key Vault pull request:
  - **Error:** `Deployments may not delete ... Nothing in Azure was changed.`
  - **Cause:** A merged pull request changes something that Azure can't change in place, such as the name or region of the SQL server or the database, or removes one of them. Terraform would delete the database with everything in it.
  - **Fix:** Revert that pull request, or correct it in a new one. Every deployment fails until then. To delete the database on purpose, run Terraform yourself: do step 8.1 to remove the whole site, or, when reverting pull request #35, the steps in "Revert the database and Key Vault". Link both.

- **Step 3: Update `project-context.md`.** Add to the "Database changes" row: "A deployment that would delete or replace the SQL server or the database fails before it changes Azure. Only the owner can remove them, with Terraform on their own computer."

- **Step 4: Check it.** Run `npx prettier --check` on the three files, then the script tests again as in Task 1, Step 4. In `git diff`, confirm that the check comes before `apply-plan.sh` and reads the same `$plan`.

- **Step 5: Stage and stop for review.** Stage the three files by path. Suggested commit message: `#37 task: Stop deployments that would delete the live database`

---

## Closing checks

- Each acceptance criterion in #37 has evidence:

  | Criterion                                | Evidence                                                                                            |
  | ---------------------------------------- | --------------------------------------------------------------------------------------------------- |
  | Fails before changing any Azure resource | Tasks 1 and 2, and the order of the commands in Task 3                                              |
  | The log names the resource and says why  | Task 1's exact stderr checks                                                                        |
  | Other deployments succeed as before      | Task 2's unchanged plan, then the deployment of this pull request's merge                           |
  | The owner's removal steps still work     | No `.tf` file changed, and the guide's steps run Terraform directly. `terraform destroy` is not run |

- `git diff --stat origin/main...HEAD` lists only the design, the plan, the two scripts, `deploy.yml`, the setup guide and `project-context.md`.
- After the merge, the `deploy` job succeeds.
