# A deployment can't delete the live database

**Issue:** #37

**Branch:** `chore/37-protect-live-database`

**PHI, PII or money:** Yes. The check reads the Terraform plan, which contains the owner's email address for budget alerts. It must never print it. The database it protects will hold staff accounts from #32.

## Why

Changing the SQL server's or database's name, region or another setting that Azure can't change in place makes Terraform delete the database and create an empty one. Today a merge to `main` does that with no further question. This must be fixed before #32 stores real accounts.

## Goals

- A deployment that would delete or replace the SQL server or the database fails before it changes anything in Azure.
- The workflow log names the resource and says that deployments may not delete it.
- Every other deployment works as before.
- The owner can still remove the database on purpose with the setup guide's steps.

## Not included

- Backups, restoring data and moving data to a new database.
- Protecting the Key Vault, which Azure keeps recoverable for 7 days.
- Failing the pull request preview. It still shows `replace` or `delete`, as today.
- Deletions made outside the deploy workflow, such as in the Azure portal or with Terraform on the owner's computer.

## Constraints

- Workflow logs are public, so the check prints no value from the plan except a resource's Terraform type and name.
- `terraform destroy` must keep working for the owner.

## Approaches

| Approach                                | Trade-off                                                                                                                                                                                   |
| --------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| **Check the plan in the deploy job**    | **Chosen.** Stops before any change, controls the message, and leaves the owner's own Terraform commands alone. It protects only against deployments, which is what the issue asks for      |
| Terraform's `prevent_destroy`           | Little to add, but it also blocks `terraform destroy`, and it stops protecting the database when a pull request deletes the resource's block, because the setting is deleted with the block |
| A delete lock on the resources in Azure | Also covers the Azure portal, but the deployment fails partway, after other resources may have changed. The owner would have to remove the lock before removing the site                    |

## Design

### The check

A new script, `.github/scripts/refuse-database-deletion.sh`, reads the plan as JSON on standard input, like `plan-summary.sh`.

| Plan                                                                | Result                                                 |
| ------------------------------------------------------------------- | ------------------------------------------------------ |
| Deletes or replaces a SQL server or a database                      | Fails, with one error line for each protected resource |
| Creates a server or database, or changes one in place               | Succeeds, prints nothing                               |
| Deletes or replaces only other resources, such as the firewall rule | Succeeds, prints nothing                               |
| Isn't a Terraform plan in JSON format, or can't be read             | Fails, without quoting the input                       |

The error line for the database is:

```text
Deployments may not delete azapi_resource.database. Nothing in Azure was changed.
```

It goes by the kind of Azure resource, not the Terraform name, so renaming a resource in the code can't switch the protection off. These kinds are protected:

- `azurerm_mssql_server` and `azurerm_mssql_database`.
- `azapi_resource` where the existing resource's Azure type is `Microsoft.Sql/servers` or `Microsoft.Sql/servers/databases`, in any API version. The live database is one of these.

### Where it runs

In the "Update the Azure resources" step of `deploy.yml`, after the plan summary is printed and before `apply-plan.sh`. The apply uses the same saved plan that was checked, so nothing can change in between.

When the check fails, the job fails. Its existing steps for putting back the previous versions still run. They leave the apps alone, because the apps still run those versions.

Later deployments fail in the same way until the change is reverted or corrected in a new pull request.

### Removing the database on purpose

The setup guide's removal steps and its steps for reverting pull request #35 have the owner run Terraform on their own computer, where this check doesn't run. By the time the revert is merged, the database is already gone from Terraform's state, so the deployment has nothing to refuse.

### Documentation

- **Setup guide:** a row in Troubleshooting for the new error. It says to revert or correct the pull request, and links to the removal steps for someone who does want the database gone.
- **`project-context.md`:** the "Database changes" row says that deployments refuse to delete the server or the database.

## Testing

- **Script test:** `refuse-database-deletion.test.sh`, written first and in the style of `plan-summary.test.sh`. It covers every row of the table above, both orders of a replacement, each protected kind, a renamed resource, several protected resources at once, and that no private value from the plan is printed. `build-and-test` already runs every script test.
- **Real plan:** once, on the owner's computer, make a plan with the database renamed, without applying it, and pass it to the script. This proves that the script understands what Terraform really writes. The rename is never committed.
- **Live:** the merge of this pull request shows that an ordinary deployment still succeeds.

## Left to the builder

- How the script is written, and the wording of the guide's row.
