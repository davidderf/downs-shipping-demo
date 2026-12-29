# The portal's database and Key Vault are live on Azure

**Issue:** #31 (task 2.1 of #2)

**Branch:** `feature/31-database-and-key-vault`

**PHI, PII or money:** Yes. The new tables will hold staff email addresses and hashed passwords, and staff names once task 2.2 adds them. They are empty until then.

## Terms

| Term            | Meaning                                                                                     |
| --------------- | ------------------------------------------------------------------------------------------- |
| Migration       | A versioned change to the database's tables, written with EF Core                           |
| Database config | The new program that applies migrations and gives the API its database access               |
| Deploy identity | The Azure identity that GitHub uses after a merge to `main` (`dmd-downs-gh-wus2-deploy-id`) |
| API identity    | The Azure identity that the live Operations API runs as (new, `dmd-downs-ops-wus2-api-id`)  |
| Free allowance  | The 100,000 vCore-seconds of database use that Azure gives each month for free              |

## Why

Sign-in needs somewhere to keep staff accounts and keys. Putting the database, the Key Vault and automatic migrations live first means that sign-in works on the live site as soon as it is merged, and that access problems show up before a feature depends on them.

## Goals

- The database and Key Vault are live, managed by Terraform, and cost nothing beyond the small charges in the project context.
- Every merge to `main` applies new migrations before the new API goes live, with no manual step.
- The API can read and change data and read secrets, and nothing more. No password or key is stored anywhere.
- The owner can do the new one-time setup from the guide, correctly, the first time.

## Not included

- Using the database or Key Vault from the API, sign-in, OpenIddict's tables and any secret (task 2.2).
- Role tables and the demo login (task 2.3).
- Running a database locally with the portal (task 2.2).
- End-to-end tests.

## Constraints

- The repo, its logs and its pull request comments are public. No subscription ID, tenant ID or email address may appear in them.
- The deploy identity is a Contributor on the resource group, so today it can't assign roles.
- The database pauses after 15 idle minutes, and the first connection after that fails while it wakes.
- Azure doesn't let this subscription create a SQL server in West US 2 (checked December 29, 2026). West US 3 and Central US are open to it.
- GitHub's runners and the Free tier API have no private network path to the database.

## Approaches

Applying migrations:

| Approach                                                      | Trade-off                                                                                                                                           |
| ------------------------------------------------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------- |
| **A small .NET program, run by the deploy workflow (chosen)** | Waits for the database, migrates it and sets the API's access in one step. Mostly testable against SQL Server in Docker, but it is one more project |
| An EF Core migration bundle plus a SQL script                 | Less code, but two tools, and the waiting and access steps are harder to test                                                                       |
| The API migrates when it starts                               | No extra step, but ruled out: the API must not be able to change tables                                                                             |

Identity that applies migrations:

| Approach                         | Trade-off                                                                                                                  |
| -------------------------------- | -------------------------------------------------------------------------------------------------------------------------- |
| **The deploy identity (chosen)** | No extra setup. It is already trusted only by runs on `main`                                                               |
| A separate migration identity    | Looks narrower, but adds setup for little protection: a Contributor can make itself the database administrator at any time |

Network access to the database:

| Approach                                      | Trade-off                                                                                                                              |
| --------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------- |
| **Allow connections from Azure (chosen)**     | One fixed rule. Any Azure customer can reach the server, but only our identities can sign in                                           |
| Open the firewall only during each deployment | Narrower, but a cancelled run leaves the rule open, and the API still needs its own rules for addresses it shares with other customers |

Region for the database:

| Approach                                    | Trade-off                                                                                                                             |
| ------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------- |
| **Only the database in West US 3 (chosen)** | Nothing live has to move. Database calls travel between regions, so they are slower, and data sent between regions costs $0.02 per GB |
| Ask Azure to allow West US 2                | Keeps one region, but approval isn't certain and could miss the January 4 release                                                     |
| Move everything to West US 3                | Keeps one region, but rebuilds the live site and its setup, and the web page gets a new address                                       |

## Design

### Azure resources

Terraform creates these in the existing resource group. The SQL server and its database are in West US 3, and the Key Vault and API identity are in West US 2:

| Resource          | Name                         | Settings                                                                                                                         |
| ----------------- | ---------------------------- | -------------------------------------------------------------------------------------------------------------------------------- |
| SQL server        | `dmd-downs-wus3-sql`         | Microsoft Entra sign-in only, so usernames and passwords are refused. The deploy identity is its administrator. TLS 1.2 or later |
| SQL firewall rule | Azure's fixed `0.0.0.0` rule | Allows connections from Azure only                                                                                               |
| Database          | `dmd-downs-wus3-sqldb`       | Free offer, set to `AutoPause`. Serverless General Purpose, up to 2 vCores, backups kept in the same region                      |
| Key Vault         | `dmd-downs-wus2-kv`          | Standard tier. Access by Azure roles only. Purge protection off, and deleted vaults kept for 7 days, the shortest Azure allows   |
| API identity      | `dmd-downs-ops-wus2-api-id`  | Attached to the Operations API                                                                                                   |
| Role assignment   |                              | Gives the API identity "Key Vault Secrets User" on this vault only                                                               |

- The resource group stays in West US 2. A resource can be in a different region from its group.
- The database uses the `azapi` provider, because `azurerm` 5.16.0 has no setting for the free offer. Everything else uses `azurerm`.
- The API identity is a separate (user-assigned) resource, not one built into the App Service. Terraform can then read its client ID, which the database needs, and replacing the App Service doesn't change it.
- The API gets no new settings, because it doesn't use either resource yet.
- The database is protected from an accidental switch to a paid tier by a Terraform test that checks the free offer and `AutoPause`.

### Who can do what

| Identity     | Database                                                                      | Key Vault                                                          |
| ------------ | ----------------------------------------------------------------------------- | ------------------------------------------------------------------ |
| API          | Reads and changes data. Can't add, change or remove tables                    | Reads secrets                                                      |
| Deploy       | Administrator                                                                 | Manages the vault. Isn't given access to secret values             |
| Preview      | None. It sees the server's settings, not its data                             | None. It sees the vault's settings, not its secrets                |
| Repo's owner | None by default. As subscription Owner, can make themselves the administrator | None by default. As subscription Owner, can give themselves access |

The deploy identity gets two new permissions, given once by the owner:

- **Role Based Access Control Administrator** on the resource group, with a condition: it can add and remove only "Key Vault Secrets User", and only for service principals (which include managed identities).
- **A custom role on the subscription** that can only look up deleted vaults. Terraform checks for one with the same name before it creates a vault, and Azure answers that for the whole subscription.

**Accepted risk:** code that runs on `main` controls the deploy identity, which could use the first permission to give itself access to secrets, or read staff data as administrator. Pull request review of `main` is the protection.

**Why open to Azure is acceptable:** the server accepts only Entra sign-ins, and only the administrator and the API identity have an account in it. There is no password to guess.

**The Key Vault also accepts connections from any network**, protected by the same kind of sign-in and by Azure roles. The Free tier API has no private path to it and shares its outgoing addresses with other customers, so a network rule would add little.

### Tables

- A new `Users` module (`/src/lib/modules/Users`, project `Downs.Modules.Users`) holds the user, its DbContext and its migrations.
- One `User` covers everyone who signs in: staff now, and customers if they get accounts later. What a person can do comes from their role, not from a separate kind of user.
- It uses ASP.NET Core Identity's user tables in a `users` SQL schema, with a GUID as each user's ID. It has no role tables, because task 2.3 decides how roles are stored.
- The columns are ASP.NET Core Identity's standard ones, without its optional passkeys table. The standard phone number column stays, unused. Task 2.2 adds a name column, when something first sets it.
- The migration history table is in the same schema, so each later module can keep its own.
- There is no seed data.
- Azure encrypts the database at rest by default, and connections must be encrypted.

### Database config

A console program in `/src/database-config` (project `Downs.Database.Config`). It sits beside `/src/apps` and `/src/lib` because it isn't an app: it prepares the one database that every module and app shares, much like infrastructure. It may reference modules, but never an app, and nothing may reference it except its tests.

The deploy workflow gives it the server, the database, and the API identity's name and client ID. It signs in with the workflow's Azure sign-in and does these in order:

1. **Wait** up to 10 minutes for the database to answer. It retries only errors that waiting can fix, such as a paused database or a new firewall rule, which Azure can take 5 minutes to apply. Any other error fails at once.
2. **Migrate.** Apply each module's new migrations. With none, nothing changes.
3. **Give access.** Make sure that the API identity has a database user with exactly two built-in roles: `db_datareader` and `db_datawriter`. If Azure recreated the identity, replace the old user.

- Only the API needs access today. A later app that uses the database, such as the tracking processor, adds its own identity here.
- Running it again is always safe.
- Step 3 creates the user from the client ID. Azure then doesn't look the identity up in Entra, so the owner doesn't have to give the server any Entra permission.
- Creating a user can't be done with EF Core, so step 3 uses SQL text. This is an exception to CLAUDE.md's "no raw SQL" rule. SQL doesn't accept parameters there, so the program accepts only a GUID as the client ID and has the server quote the name.
- Its logs are public. They name the migrations applied and the step that failed. For an error they give its type, its SQL error number and the source line, never the message.

### Deployment

`build-and-test` publishes the program and passes it to the deploy workflow with the API and web. The deployment then runs in this order, with the new step in bold:

1. Publish the web image
2. Apply Terraform
3. **Run the database config**
4. Deploy the API, then the web

- If the database config fails, the new API and web are never deployed and the workflow fails. The existing steps make sure that the previous API and web are live. As today, they don't undo changes to Azure settings.
- **Tables are never rolled back.** If a later step fails, the previous API runs against the new tables, so every migration must also work with the previous version. For example, removing a column takes two merges: one that stops using it, then one that removes it. This rule goes in the project context.
- **It runs on every deployment**, even without a new migration, so it also repairs the API's access. Each run keeps the database awake for at least 15 minutes. At the 0.5 vCore minimum that is about 500 of the 100,000 free vCore-seconds, and up to 1,000 if it is busier.
- **When the free allowance runs out, deployments fail** until the next month, because the database can't be reached. The live site stays on its previous version.
- The run's list of live resources gets the new resources. Its Region column says "Whole subscription" for anything without a region, which would be wrong for the firewall rule and the role assignment. Only the budget will say that.

### Removing and recreating

`terraform destroy` deletes the vault but leaves it recoverable for 7 days. The next deployment recovers it under the same name, with any secrets it held. After 7 days Azure removes it for good, and a deployment creates a new one. Terraform's `azurerm` provider purges vaults by default, so this needs `purge_soft_delete_on_destroy = false`. The deploy identity then never needs permission to purge vaults. The guide gives the owner a command to purge it immediately.

**Reverting this pull request** also removes that setting, so the deploy identity would try to purge the vault and fail. The guide tells the owner to run Terraform themselves from the reverted code first.

The database is deleted with everything in it. Azure can take up to an hour to free its place in the free offer, which allows 10 databases.

### Setup guide (`/infrastructure/README.md`)

The new steps go where they belong in the existing order, each with where, how, why and a check:

| Section                | Change                                                                                                                                       |
| ---------------------- | -------------------------------------------------------------------------------------------------------------------------------------------- |
| 2.2 Resource providers | Add `Microsoft.Sql` and `Microsoft.KeyVault`                                                                                                 |
| 2.6 Custom roles       | Add the role that looks up deleted vaults                                                                                                    |
| 2.7 Access             | Add the deploy identity's two new roles                                                                                                      |
| 5 Final check          | Check the new providers and roles                                                                                                            |
| 6 Trial run            | Add the database config and the checks below. Change 6.5 to test the API's new identity                                                      |
| 7 Troubleshooting      | Add the new errors and resources, including a used-up free allowance, a region that refuses new SQL servers, and reverting this pull request |
| 8 Remove everything    | Add purging the vault, and the new roles                                                                                                     |

A short section near the top, "Already set up before the database was added?", lists only the new steps, in order, for an owner who followed the guide earlier.

## Trial run before the merge

The owner's own Azure sign-in can do almost anything, so testing only with it would hide a missing permission. The trial therefore lets a temporary workflow on this branch sign in as the deploy identity and the API identity. Only people who can push to this repo could use that trust, and it is removed in step 7. The live site stays up.

1. Do the new setup steps from the branch.
2. **Check the region first.** Ask Azure whether this subscription can create a SQL server in West US 3. If not, stop and decide together.
3. As the owner, apply Terraform from the branch, and check that the server and vault names were free. Then add the temporary trust for this branch to both identities.
4. **As the deploy identity,** in the temporary workflow: remove the SQL server and the vault, then apply Terraform again. This proves its new permissions and that both names can be reused, with the vault recovered. Then run the database config twice, and again after the database has paused. This also proves that GitHub's runners get through the firewall. If they don't, the network choice comes back to the owner.
5. **As the API identity,** in the temporary workflow: read and change data, and read a test secret that holds no real value. Check that creating a table and changing a secret are refused. Also check that a username and password are refused.
6. Check that the live API can get a token for its new identity, as step 6.5 of the guide did for a built-in one. From the same terminal, measure how long a network round trip to the SQL server takes, because every database call pays it. Check that the preview on a draft pull request works and shows no unexpected change.
7. Remove the temporary trust and the temporary workflow, and check that both are gone.
8. As the owner, apply Terraform from `main`. This removes and purges only the new resources, so the merge creates everything from nothing.

Between steps 3 and 8, nothing else should be merged to `main`, because that deployment would remove the trial's resources.

## How it is checked

| Kind               | Covers                                                                                                                                                                                                                                    |
| ------------------ | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Unit tests         | Which errors are retried, giving up after the limit, refusing an invalid client ID, and logs that leave out error messages                                                                                                                |
| Integration tests  | On SQL Server in Docker: an empty database gets the tables in the `users` schema with no rows, a second run changes nothing, a failed migration returns a failure, and the two database roles allow data changes but refuse table changes |
| Terraform tests    | Names, region, free offer and `AutoPause`, Entra-only sign-in, purge protection off, and the single role on the vault                                                                                                                     |
| Architecture tests | The database config's reference rules                                                                                                                                                                                                     |
| Script tests       | The resource list's Region column                                                                                                                                                                                                         |
| Trial run          | What Docker can't show: the Azure identities' real access, waking a paused database, the firewall and recovering the vault                                                                                                                |
| After the merge    | The remaining acceptance criteria, checked on Azure and recorded in #31                                                                                                                                                                   |

## Existing files

**Project context:**

- Say that the database is in West US 3 and why, with its names and the data charge between regions. Done with this design change.
- Remove "Where does the user and sign-in code live?" from Open decisions, and add `Users` to the modules and the repository layout.
- Add `/src/database-config` to the repository layout, and its reference rules to the dependency rules.
- Record under Decisions: how migrations are applied and by which identity, the rule that they must work with the previous version, the network access to the database and Key Vault and why, and the API's user-assigned identity.
- Say that the free offer still needs `azapi`, checked again in December 2026, and that a used-up allowance also stops deployments.
- Update the `terraform destroy` row for the recoverable vault.

## Left to the builder

- File and class names, exact package versions (pinned), and the retry timing within the 10 minutes.
- How the program is packaged for the deploy job.
- The new workflow step's time limit, as long as the job still has time to put back the previous versions.
