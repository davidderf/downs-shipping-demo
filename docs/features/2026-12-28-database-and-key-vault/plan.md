# Database and Key Vault Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use executing-plans to implement this plan task-by-task.

**Goal:** The Operations Portal has a live Azure SQL database and Key Vault, and every merge to `main` applies new migrations before the new API goes live.

**Architecture:** Terraform creates the database, the vault and an identity for the API. A `Users` module owns the first tables. A console program, the database config, waits for the database, applies migrations and gives the API its access. The deploy workflow runs it between Terraform and the app deployments.

**Tech Stack:** Terraform 1.17.3, `azurerm` 5.16.0, `azapi` 2.14.0, .NET 10, EF Core and ASP.NET Core Identity 10.0.16, Azure.Identity 1.21.0, Testcontainers.MsSql 4.17.0, GitHub Actions

**Spec:** [design.md](design.md)

**Issue:** #31 "The portal's database and Key Vault are live on Azure"

**Branch:** `feature/31-database-and-key-vault`

## Global Constraints

- The SQL server and database are in `westus3`. Everything else is in `westus2`. All of it is in the supplied resource group, with exactly the names in the design's "Azure resources" table.
- The database uses the free offer (`useFreeLimit` true, `freeLimitExhaustionBehavior` `AutoPause`). Never `BillOverUsage`.
- No subscription ID, tenant ID, client ID, email address, secret or token in the repo, a workflow log, an artifact or a pull request comment. A value in a step's `env` is printed in the log, so read the API identity's client ID inside the step that uses it and mask it first.
- Never print or upload a Terraform plan or state.
- Log an error's type, SQL error number, source file and line. Never its message, its stack trace or a connection string.
- The API gets no new settings, packages or project references.
- Pin exact versions. In jobs that sign in to Azure, pin every action to a commit SHA with its version in a comment.
- Test data is obviously fake, such as `pat@example.com`.
- Zero warnings. Format only changed files.
- The agent never installs tools on the owner's computer or runs commands that change Azure. It gives the command and waits.

## Review Focus

1. The first merge creates the firewall rule moments before the program connects, and Azure can take 5 minutes to apply it: the program keeps trying instead of failing (Task 4).
2. The database name is wrong or the database is missing: the program fails and doesn't create one, because EF Core would create it on a paid tier (Task 4).
3. The API identity was recreated under the same name: its old database user is replaced, so the API isn't locked out (Tasks 5 and 9).
4. An error message holds a server name, an address or an ID: the public log doesn't show it (Task 5).
5. Someone gave the API's database user an extra role by hand: the next deployment removes it (Task 5).

---

### Task 1: Check that the region accepts the database

Nothing is built until this passes, because a refusal would change the design. The owner runs these in Git Bash, after step 1.3 of the [setup guide](../../../infrastructure/README.md#13-set-the-names).

- **Step 1: The owner registers the two providers.** This is also the first new setup step:

  ```bash
  for provider in Microsoft.Sql Microsoft.KeyVault; do
    az provider register --namespace "$provider" --wait
  done
  ```

- **Step 2: The agent checks the region**, read-only:

  ```bash
  az sql db list-editions --location westus3 --edition GeneralPurpose --service-objective GP_S_Gen5_2 --available --output table
  ```

  Expected: a row for `GP_S_Gen5_2`. If it is empty or an error, stop and decide with the owner. This can't prove that a server will be accepted. Task 9 does. West US 2 was checked first, on December 29, 2026, and refused, so the design moved the database.

No files change, so there is no commit.

### Task 2: Users module

**Files:**

- Create in `src/lib/modules/Users/`: `Downs.Modules.Users.csproj`, `Database/UsersDbContext.cs`, `Database/UsersDbContextFactory.cs`, `Database/Models/User.cs`, `Database/Migrations/` (generated). Namespaces follow the folders
- Test: `tests/Downs.Modules.Users.Tests/Downs.Modules.Users.Tests.csproj`, `Integration/UsersMigrationTests.cs`
- Modify: `DOWNS.slnx`, `dotnet-tools.json` (`dotnet-ef` 10.0.16)

**Interfaces:**

- Produces:
  - `public sealed class User : IdentityUser<Guid>`, with no added members
  - `public sealed class UsersDbContext(DbContextOptions<UsersDbContext> options) : IdentityUserContext<User, Guid>(options)`
  - `public const string UsersDbContext.SchemaName = "users"`
  - `public static DbContextOptions<UsersDbContext> UsersDbContext.CreateOptions(DbConnection connection)`: SQL Server with retries on failure, and the history table `__EFMigrationsHistory` in the `users` schema

- **Step 1: The owner runs** `dotnet tool restore` after the agent adds `dotnet-ef` to `dotnet-tools.json`.
- **Step 2: Write the failing tests**, against `mcr.microsoft.com/mssql/server:2022-CU28-GDR1-ubuntu-22.04` through Testcontainers. One container is shared by the test class, and each test uses its own new database.

| Test                                      | Asserts                                                                                                                                                             |
| ----------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `Migrate_EmptyDatabase_CreatesUserTables` | The `users` schema holds exactly `AspNetUsers`, `AspNetUserClaims`, `AspNetUserLogins`, `AspNetUserTokens` and `__EFMigrationsHistory`. No other schema has a table |
| `Migrate_EmptyDatabase_AddsNoRows`        | The four user tables are empty                                                                                                                                      |
| `Migrate_Twice_ChangesNothing`            | The second run leaves one history row and the same tables                                                                                                           |
| `Model_HasNoUnsavedChanges`               | `Database.HasPendingModelChanges()` is false, so a model change without a migration fails the build                                                                 |

- **Step 3: Run** `dotnet test tests/Downs.Modules.Users.Tests`. Expected: FAIL.
- **Step 4: Implement.** `UsersDbContextFactory` implements `IDesignTimeDbContextFactory<UsersDbContext>` for `dotnet ef` only, with a connection string that points nowhere real. Then create the migration:

  ```bash
  dotnet ef migrations add CreateUsers --project src/lib/modules/Users --output-dir Database/Migrations
  ```

  Read the generated file: it must create only the four tables, in `users`, with no seed data.

- **Step 5: Run** the tests again, then `dotnet build`. Expected: all pass, zero warnings.
- **Step 6: Format, stage and stop for review.** Commit: `#31 feature: Add user tables`

### Task 3: Reference rules for the database config

**Files:**

- Create: `src/database-config/Downs.Database.Config.csproj`, `src/database-config/Program.cs` (only `return 0;` for now)
- Modify: `tests/Architecture.Tests/ProjectReferenceRules.cs`, `ProjectReferenceRulesTests.cs`, `DOWNS.slnx`

**Interfaces:**

- Consumes: `ProjectReferenceRules.FindViolations(string repositoryRoot)`, unchanged
- Produces: the console project, which references `Downs.Modules.Users`

- **Step 1: Write the failing tests**, in the style of the existing ones:

| Test                                               | Asserts                                                                |
| -------------------------------------------------- | ---------------------------------------------------------------------- |
| `AppReferencingTheDatabaseConfig_IsAViolation`     | One violation, naming both projects                                    |
| `LibraryReferencingTheDatabaseConfig_IsAViolation` | One violation, naming both projects                                    |
| `DatabaseConfigReferencingAnApp_IsAViolation`      | One violation. The existing rule already covers it, so this one passes |
| `DatabaseConfigReferencingAModule_IsAllowed`       | No violation                                                           |

- **Step 2: Run** `dotnet test tests/Architecture.Tests`. Expected: the first two fail.
- **Step 3: Implement** the rule: no other project in `src` may reference one in `src/database-config/`.
- **Step 4: Run** it again. Expected: all pass, including `ThisRepository_FollowsTheRules`.
- **Step 5: Format, stage and stop for review.** Commit: `#31 task: Add database config project and its reference rules`

### Task 4: Wait for the database and migrate it

**Files:**

- Create in `src/database-config/`: `DatabaseWaiter.cs`, `DatabaseMigrator.cs`
- Test: `tests/Downs.Database.Config.Tests/Downs.Database.Config.Tests.csproj`, `Unit/DatabaseWaiterTests.cs`, `Integration/DatabaseMigratorTests.cs`
- Modify: `DOWNS.slnx`

**Interfaces:**

- Consumes: `UsersDbContext.CreateOptions(DbConnection)`
- Produces:
  - `internal sealed class DatabaseWaiter(TimeProvider timeProvider, ILogger<DatabaseWaiter> logger)`
    - `Task WaitAsync(Func<CancellationToken, Task> connect, CancellationToken cancellationToken)`: tries every 10 seconds for up to 10 minutes, then rethrows the last error
    - `static bool CanWaitingFix(int sqlErrorNumber)`
    - reads the error number through `static int? FindSqlErrorNumber(Exception exception)`, which tests replace by a constructor parameter `Func<Exception, int?>`, because `SqlException` can't be created directly
  - `internal sealed class DatabaseMigrator(ILogger<DatabaseMigrator> logger)`
    - `Task MigrateAsync(SqlConnection connection, CancellationToken cancellationToken)`: every module's context, which is only `UsersDbContext` today

- **Step 1: Write the failing waiter tests** with `FakeTimeProvider` (`Microsoft.Extensions.TimeProvider.Testing` 10.11.1):
  - `CanWaitingFix` is true for `40613` (paused or not available), `40615` (firewall rule not applied yet), `40197`, `40501`, `49918`, `49919`, `49920`, `10053`, `10054`, `10060`, `11001`, `258` (no answer, on GitHub's Linux runners), `0` (refused or dropped, on Linux), `1225` (refused, on Windows) and `-2`. It is false for `18456` (sign-in refused) and `4060` (no such database).
  - Two `40613` errors and then a success: three attempts, and it returns.
  - `18456`, or an error with no SQL number: one attempt, and it throws.
  - `40613` forever: it throws that error after 10 minutes and doesn't try again.
- **Step 2: Write the failing migrator tests** on SQL Server in Docker:
  - An empty database: the `users.AspNetUsers` table exists afterwards, and the log names the `CreateUsers` migration.
  - A second run: it succeeds, and the log says that there are no new migrations.
  - A database that already has a table named `users.AspNetUsers`: it throws, and no migration is recorded.
  - A database name that doesn't exist: opening the connection fails, and afterwards the server still has no such database.
- **Step 3: Run** `dotnet test tests/Downs.Database.Config.Tests`. Expected: FAIL.
- **Step 4: Implement.** `MigrateAsync` opens the connection first and never calls EF Core's create methods on a closed one. That way a missing database fails before EF Core can create it. Log each migration's name at Information before applying them.
- **Step 5: Run** the tests again. Expected: all pass.
- **Step 6: Format, stage and stop for review.** Commit: `#31 feature: Wait for the database and apply migrations`

### Task 5: Give the API its access, and run the program

**Files:**

- Create in `src/database-config/`: `ApiDatabaseAccess.cs`, `DatabaseConfigSettings.cs`, `DatabaseConfigRunner.cs`
- Modify: `src/database-config/Program.cs`
- Test in `tests/Downs.Database.Config.Tests/`: `Integration/ApiDatabaseAccessTests.cs`, `Unit/DatabaseConfigSettingsTests.cs`, `Unit/DatabaseConfigRunnerTests.cs`

**Interfaces:**

- Consumes: `DatabaseWaiter`, `DatabaseMigrator`
- Produces:
  - `internal sealed class ApiDatabaseAccess`
    - `Task EnsureUserAsync(SqlConnection connection, string userName, Guid clientId, CancellationToken cancellationToken)`: replaces a user of that name whose SID differs, and creates a missing one with `SID` set to the client ID's 16 bytes and `TYPE = E`
    - `Task SetRolesAsync(SqlConnection connection, string userName, CancellationToken cancellationToken)`: makes `db_datareader` and `db_datawriter` the user's only roles
  - `internal sealed record DatabaseConfigSettings(string Server, string Database, string ApiIdentityName, Guid ApiIdentityClientId)` with `static DatabaseConfigSettings Read(Func<string, string?> getVariable)`
  - `internal sealed record ConfigStep(string Name, Func<CancellationToken, Task> ExecuteAsync)`
  - `internal sealed class DatabaseConfigRunner(ILogger<DatabaseConfigRunner> logger)` with `Task<int> RunAsync(IReadOnlyList<ConfigStep> steps, CancellationToken cancellationToken)`: 0, or 1 after the first step that fails
  - Environment variables: `DATABASE_SERVER`, `DATABASE_NAME`, `API_IDENTITY_NAME`, `API_IDENTITY_CLIENT_ID`

- **Step 1: Write the failing access tests.** SQL Server in Docker has no Entra, so create the test user `WITHOUT LOGIN` and act as it with `EXECUTE AS USER`:
  - After `SetRolesAsync`, the user can insert, read, update and delete a row in `users.AspNetUsers`.
  - It is refused `CREATE TABLE`, `ALTER TABLE users.AspNetUsers` and `DROP TABLE users.AspNetUsers`.
  - A user already in `db_owner` has only the two roles afterwards, and a second run changes nothing.
  - A user name that contains `]` and `'` works, and runs no other SQL.
- **Step 2: Write the failing unit tests.**
  - Settings: each missing or empty variable throws an error that names the variable. A client ID that isn't a GUID throws an error that doesn't show its value.
  - Runner: steps run in order. A failing step stops the rest and returns 1. Given an exception, with another inside it, whose messages both contain `pat@example.com`, the log holds the step's name, both types and a file and line, and neither message. Cover the SQL error number in the migrator's Docker test for an existing table, by running it through the runner.
- **Step 3: Run** the tests. Expected: FAIL.
- **Step 4: Implement.**
  - User names and SIDs can't be SQL parameters in `CREATE USER`. Pass both as parameters to a fixed batch that builds the statement with `QUOTENAME` and `CONVERT(varchar(34), @sid, 1)`, then runs it with `sp_executesql`. A comment says why this isn't EF Core.
  - `Program.cs` builds the connection string with `Encrypt=Mandatory` and sets `SqlConnection.AccessTokenCallback` from `AzureCliCredential`, for the scope `https://database.windows.net/.default`. Don't use `DefaultAzureCredential`: on a GitHub runner it can try the runner's own Azure identity first.
  - The steps are named "Wait for the database", "Apply migrations" and "Give the API its access". Console logging is at Information.
- **Step 5: Run** the tests, then the program with no variables set. Expected: all pass. The program exits with 1 and names the first missing variable.
- **Step 6: Format, stage and stop for review.** Commit: `#31 feature: Give the API its database access`

### Task 6: Terraform for the database, vault and identity

**Files:**

- Create: `infrastructure/data.tf` (the new resources), `infrastructure/tests/data.tftest.hcl`
- Modify in `infrastructure/`: `versions.tf`, `main.tf` (the API's identity only), `outputs.tf`, `.terraform.lock.hcl`, `tests/hosting.tftest.hcl` (new mocks)
- Modify: `.github/scripts/resource-list.sh`, `resource-list.test.sh`

**Interfaces:**

- Produces:
  - Resources: `azurerm_mssql_server.downs`, `azurerm_mssql_firewall_rule.azure_services`, `azapi_resource.database`, `azurerm_key_vault.downs`, `azurerm_user_assigned_identity.operations_api`, `azurerm_role_assignment.operations_api_reads_secrets`
  - Outputs: `database_server` (full address), `database_name`, `api_identity_name`, `api_identity_client_id` (sensitive)

- **Step 1: Write the failing Terraform tests** with mocked `azurerm` and `azapi`. Assert:
  - every name in the design's table, the supplied resource group, `westus3` for the SQL server and database, and `westus2` for the vault and API identity
  - the server has `azuread_authentication_only` true, no `administrator_login`, TLS `1.2`, and the deploy identity's name and **principal** ID as its administrator
  - the firewall rule runs from `0.0.0.0` to `0.0.0.0`, and is the only one
  - the database is `GP_S_Gen5` with capacity 2, `minCapacity` 0.5, `maxSizeBytes` 34359738368, `requestedBackupStorageRedundancy` `Local`, `useFreeLimit` true and `freeLimitExhaustionBehavior` `AutoPause`
  - the vault is `standard`, with `rbac_authorization_enabled` true, `purge_protection_enabled` false and 7 days' retention
  - the role assignment is "Key Vault Secrets User", scoped to the vault, for the API identity's principal ID, with principal type `ServicePrincipal`
  - the API has only that user-assigned identity, and its `app_settings` are unchanged
- **Step 2: Write the failing script tests.** In the resource list, only `azurerm_consumption_budget_subscription` says `Whole subscription`. Any other resource without a region shows `-`.
- **Step 3: Run** `terraform init -backend=false` and `terraform test` in `infrastructure/`, and `bash .github/scripts/resource-list.test.sh`. Expected: FAIL.
- **Step 4: Implement.**
  - Database type: `Microsoft.Sql/servers/databases@2023-08-01`, with `response_export_values = []` so that the state keeps nothing extra.
  - Look up the deploy identity by its name, `dmd-downs-gh-wus2-deploy-id`, with `data.azurerm_user_assigned_identity`.
  - Set `purge_soft_delete_on_destroy = false` in the `azurerm` provider's `key_vault` features, with a comment that the deploy identity may not purge.
  - Add the lock file's hashes for Windows and Linux: `terraform providers lock -platform=windows_amd64 -platform=linux_amd64`.
- **Step 5: Run** the tests again, with `terraform fmt -check -recursive` and `terraform validate`. Expected: all pass.
- **Step 6: Format, stage and stop for review.** Commit: `#31 feature: Add database and Key Vault to Terraform`

### Task 7: Workflows

**Files:**

- Modify: `.github/workflows/build-and-test.yml`, `.github/workflows/deploy.yml`

**Interfaces:**

- Consumes: Task 5's variables and Task 6's outputs
- Produces: a `database-config` folder in the `deployment` artifact

- **Step 1: Publish the program** in "Prepare the deployment": `dotnet publish src/database-config -c Release --output "$RUNNER_TEMP/deployment/database-config"`. The workflow runs it with `dotnet`, because an artifact loses a file's permission to run.
- **Step 2: Add "Configure the database"** to `deploy.yml`, after "Sign in to Azure again" and before "Deploy the apps", with the same `if` and `timeout-minutes: 15`. Inside the step, read the four Terraform outputs, print `::add-mask::` with the client ID before anything else, set Task 5's variables, and run `dotnet "$RUNNER_TEMP/deployment/database-config/Downs.Database.Config.dll"`. Don't write the client ID to `GITHUB_ENV`.
- **Step 3: Update the comment** at the top of `deploy.yml` with the new order, and that tables are never rolled back.
- **Step 4: Check** the job's time budget: Terraform's 65 minutes, this step's 15 and the apps' 15 still leave 25 of the 120 to put back the previous versions. Check that a failure in the new step starts the existing "Put back the previous versions" steps.
- **Step 5: Run** every `.test.sh`, and the publish command locally. Expected: all pass, and the folder contains `Downs.Database.Config.dll`.
- **Step 6: Format, stage and stop for review.** Commit: `#31 feature: Apply database migrations on every deployment`

### Task 8: Setup guide

**Files:**

- Modify: `infrastructure/README.md`

- **Step 1: Update the guide** as the design's "Setup guide" table says. The decisions it must follow:
  - Step 2.6 adds a custom role, `DOWNS Deleted Vault Lookup`, on the subscription, with only `Microsoft.KeyVault/locations/deletedVaults/read`. Task 9 adds an action only if Azure refuses without it.
  - Step 2.7 gives the deploy identity that role, and "Role Based Access Control Administrator" on the resource group with this condition (version `2.0`). The GUID is Azure's public ID for "Key Vault Secrets User":

    ```text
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
    ```

  - The deploy identity then has six roles. Update the count in steps 2.7 and 5.
  - "Already set up before the database was added?" goes before step 1. It links to the exact new commands in 2.2, 2.6 and 2.7, then to the final check, and says to do them before the pull request is merged.
  - Troubleshooting covers: `ProvisioningDisabled` or a region that refuses SQL servers, a taken server or vault name, SQL errors `40615`, `18456` and `40613`, a used-up free allowance, a failed migration, a refused role assignment, and reverting this pull request.
  - "Remove a resource that Terraform didn't record" gets a command for each new resource.
  - Step 8 adds the optional `az keyvault purge`, and removes the new roles.
- **Step 2: Check** that every command's options match its `--help`, every link works, the role's GUID matches `az role definition list --name "Key Vault Secrets User"`, and a search for the owner's email address and other GUIDs finds nothing.
- **Step 3: Format, stage and stop for review.** Commit: `#31 task: Add database and Key Vault to the setup guide`

### Task 9: Setup and trial run with the owner

The owner runs every step that changes Azure from their own computer. The agent writes the temporary workflow, watches GitHub, and fixes the code or guide when a step is wrong. Each fix is its own reviewed commit, with a failing test first when it is a code bug. Until step 8 is done, nothing else is merged to `main`.

- **Step 1: The owner follows "Already set up before the database was added?"** Expected: every line of the final check says `ok`.
- **Step 2: The owner applies Terraform from the branch.** Expected: only the six new resources are added, and only the API is changed. If the region or a name is refused, stop and decide together.
- **Step 3: The owner prepares the test access:** a federated credential named `trial` on the deploy and API identities, for `ref:refs/heads/feature/31-database-and-key-vault`, and a vault secret `trial` with the value `not-a-secret`.
- **Step 4: Add the temporary workflow** `.github/workflows/trial.yml` and its helper `.github/trial/check-access.cs`, a single-file .NET program. After approval, commit it as `#31 task: Add temporary trial workflow` and push. It runs only on this branch, only when its own files change, in the `deploy` concurrency group, and masks every ID. It runs these parts in order, so that a re-run repeats them:

| Signed in as                    | Does                                                                                                                          | Expected                                             |
| ------------------------------- | ----------------------------------------------------------------------------------------------------------------------------- | ---------------------------------------------------- |
| Deploy identity, first run only | Destroys the SQL server and vault with `-target`, then applies                                                                | Both names are reused, and the vault is recovered    |
| Deploy identity                 | Runs the database config twice                                                                                                | The second run says that there are no new migrations |
| API identity                    | Adds, reads, changes and deletes a `pat@example.com` row. Reads the `trial` secret, and checks its length without printing it | All work                                             |
| API identity                    | Creates a table, and sets a secret                                                                                            | Both are refused                                     |
| Nobody                          | Connects with a made-up username and password                                                                                 | Refused                                              |

- **Step 5: Check waking up.** Wait until Azure shows the database as `Paused`, then re-run the workflow without its first part. Expected: the log shows the wait, then success.
- **Step 6: Check the recreated identity.** The owner deletes the API identity and applies Terraform again, then adds the `trial` credential again. Re-run the workflow. Expected: the API identity still has its access.
- **Step 7: Check the live API and the preview.** The owner checks for a token with the changed step 6.5, and in the same terminal measures the network round trip to the SQL server on port 1433, five times. After the owner agrees, open a **draft** pull request with `Closes #31` and the `## Commits` section. Expected: the preview comment says `No changes to Azure resources.`, and `build-and-test` passes.
- **Step 8: Remove the trial.** Delete the temporary workflow and helper, with the commit `#31 task: Remove temporary trial workflow`. The owner deletes the deploy identity's `trial` credential, then applies Terraform from `main` in a separate worktree, which removes and purges the new resources. Expected: the deploy identity trusts only `main`, the vault isn't in `az keyvault list-deleted`, and the live site shows the greeting.
- **Step 9: Search every trial log** for the subscription, tenant and client IDs and the owner's email address. Expected: none found.

### Task 10: Project context

**Files:**

- Modify: `docs/references/project-context.md`

- **Step 1: Make the changes** in the design's "Existing files" list.
- **Step 2: Record the trial results:** that West US 3 accepts the free offer, the network round trip between the regions, that the Free tier supports the API's new identity, and how long the database took to wake.
- **Step 3: Check** that no sentence still says that `terraform destroy` removes everything at once, or that where user code lives is undecided.
- **Step 4: Format, stage and stop for review.** Commit: `#31 task: Record database and Key Vault decisions in the project context`

## Closing checks

Before the reviews:

- `dotnet clean`, `dotnet build` and `dotnet test`: zero warnings, all pass
- `npm test` and `npm run build` in the Operations web, every `.test.sh`, and `terraform fmt -check`, `validate` and `test`: all pass
- `docker compose up` still shows the greeting locally
- `git grep` finds no trial file, and no ID or email address

After the merge, record each result in a comment on #31:

- The merge created the database and vault with no manual step, and the run lists both
- The user tables exist in the `users` schema and are empty
- The database uses the free offer with `AutoPause`, and allows only Entra sign-in
- The API identity has only its two database roles and one vault role, and the preview identity has neither
- The live site shows the greeting
- A later merge with no new migration succeeds and leaves the tables unchanged
- Checked in the trial instead of on the live site: names reused, waking a paused database, and a refused table change
