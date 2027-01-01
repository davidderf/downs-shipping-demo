# DOWNS Project Context

DOWNS (Dependable Overnight Worldwide Network Shipping) is a fictional worldwide shipper. This repo is a public demo of its internal and customer-facing systems. All companies, people, addresses and shipments in it are synthetic.

This file says what is being built and which decisions are already made. [CLAUDE.md](../../CLAUDE.md) says how to work: coding standards, logging, testing, branches, commits and review gates. This file doesn't repeat those rules.

## Using this file

1. Read this file, then the GitHub issue you were given and its parent feature issue.
2. Read a feature's `docs/features/` folder only if the issue builds on that feature.
3. Treat everything here as settled except [Open decisions](#open-decisions). If an issue conflicts with this file, ask before designing around it.
4. The defaults under Open decisions are not approved. If the issue depends on one, ask about it during Clarification.
5. When a decision changes or an open one is settled, update this file in the same pull request.

This file describes the target. Check the repo and its issues for what exists so far.

## Release plan

**First release: the Operations Portal.** Target January 4, 2027, with no new features after January 2.

| Order | Piece                                                                                                                       | Release        |
| ----- | --------------------------------------------------------------------------------------------------------------------------- | -------------- |
| 1     | Portal and API running locally in Docker with seeded data: shipment search, detail with timeline, exceptions queue          | First          |
| 2     | Azure deployment with Terraform and GitHub Actions, and staff sign-in with a read-only demo login and its keys in Key Vault | First          |
| 3     | Tracking pipeline: Queue Storage and a Function, fed by a small script that stands in for the simulator                     | First          |
| 4     | One or two Playwright tests, and a README with a diagram, screenshots and live link, plus 3 or 4 short decision records     | First          |
| 5     | SOAP customs broker, then the dashboard (on-time rate, exceptions by region), then more Playwright tests                    | If time allows |
| 6     | Java carrier simulator with contract tests, Angular public tracker, MCP server, AWS delivery notifications, in order        | Later          |

Deploy one page and one API call to Azure early, before piece 1 is finished, to find sign-in and pipeline problems while there is time to fix them.

Don't build ahead for later pieces: no empty folders, placeholder projects or unused abstractions.

## Domain terms

| Term               | Meaning                                                                                                              |
| ------------------ | -------------------------------------------------------------------------------------------------------------------- |
| Shipment           | One package moving from a sender to a recipient, identified to people by its tracking number                         |
| Carrier scan       | A raw report that a package was seen at a place and time, sent to the ingestion endpoint                             |
| Tracking event     | A validated scan saved to a shipment's history. The timeline is its list of tracking events                          |
| Shipment exception | A problem with a shipment, such as a delay or damage, that staff must assign, note and resolve. Not a .NET exception |
| Agent              | Staff role. Takes and resolves their own exceptions                                                                  |
| Supervisor         | Staff role. Does what an agent does, and can also assign exceptions to other people                                  |
| Demo login         | A read-only sign-in for people reviewing the project                                                                 |

### Shipment statuses

| Status              | Meaning                                   |
| ------------------- | ----------------------------------------- |
| Label created       | Booked, not yet in our hands              |
| Picked up           | First physical scan                       |
| In transit          | Moving between facilities                 |
| In customs          | Awaiting clearance                        |
| Out for delivery    | On the delivery vehicle                   |
| Delivered           | Final                                     |
| Returning to sender | Undeliverable or refused, on its way back |
| Returned            | Final                                     |
| Cancelled           | Final. Only allowed before pickup         |
| Lost                | Final. The package can't be found         |

- An exception doesn't change the shipment's status. A delayed package is still "In transit", with an open exception beside it.
- Arrivals, departures and failed delivery attempts are tracking events, not statuses.

### Shipment exceptions

- **Types:** delayed, damaged, lost, address problem, customs hold, delivery failed.
- **Statuses:** New, Assigned, Waiting (on customer, carrier or customs), Resolved. Waiting is optional. A supervisor can reopen a resolved exception.
- **Resolutions, one required to resolve:** delivered, rerouted, reshipped, returned, claim filed, no action needed.

## Architecture

- **Operations Portal:** React and TypeScript frontend, with a thin .NET 10 API over the feature modules. Search filters and pages on the server. The queue and detail screens must work on a phone.
- **Modules:** a modular monolith. `Shipments` owns shipments and tracking events. `Exceptions` owns the exceptions workflow. `Users` owns everyone who signs in, as one kind of user whose role decides what they can do.
- **Tracking processor:** an Azure Function that turns queued scans into tracking events.

### Tracking pipeline

1. A sender posts a carrier scan to the ingestion endpoint.
2. The endpoint validates the scan, puts it on Queue Storage and returns without waiting for processing.
3. The queue-triggered Function saves the tracking event to Azure SQL.
4. After repeated failures, Azure Functions moves the message to `<queue-name>-poison`. The portal can later show and retry those messages.

Queue Storage can deliver a message more than once and out of order. Processing the same scan twice must not create a second tracking event, and the timeline sorts by when the scan happened, not when it arrived.

## Repository layout

```text
/.claude  /.github  /docs        from the starter kit
/infrastructure                  Terraform
/src
  /apps                          deployable apps
    /operations-portal
      /web                       React, with Vitest tests beside components
      /api                       .NET 10 host, thin
    /tracking-processor          Azure Function
    /customs-broker              SOAP service (if time allows)
    /carrier-simulator           Java (later), with its own src/main and src/test
    /public-tracker              Angular (later)
  /lib
    /shared                      logging and helpers
    /sign-in                     the sign-in page and API access rules, for any portal
    /integrations/<Name>         typed clients for internal and external APIs
    /modules
      /Shipments
      /Exceptions
      /Users
  /database-config               console program that prepares the database on each deployment
/tests
  /<Project>.Tests
    /Unit
    /Integration
  /Architecture.Tests
  /Downs.Testing                 shared test helpers, such as the SQL Server container
  /e2e                           Playwright
DOWNS.slnx
```

Create a folder only when an issue needs it.

### Dependency rules

- An app never references another app. It calls one through a typed client in `/src/lib/integrations/<Name>`.
- Apps may reference modules, `shared` and integrations. Libraries never reference apps.
- A module never uses another module's internals, tables or DbContext, only its public contract.
- Each module has its own DbContext and its own SQL schema in the one database.
- `/src/database-config` prepares the database that every module and app shares, so it isn't an app. It may reference modules, but never an app. Only its own tests may reference it.
- `shared` holds cross-cutting code only: no business entities and no DbContext.
- `/tests/Architecture.Tests` enforces these rules.

## Decisions

| Area                           | Decision                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                             |
| ------------------------------ | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Source and CI/CD               | GitHub only: one repo ([downs-shipping-demo](https://github.com/davidderf/downs-shipping-demo)), GitHub Issues tracked in the [DOWNS GitHub Project](https://github.com/users/davidderf/projects/2), and GitHub Actions. Each workflow runs only when its own folders change, except `build-and-test`, which runs on every pull request because it is required, and on every push to `main`. It skips the build only for documentation-only pull requests                                                                                                                                                                                                                                                            |
| Hosting                        | React frontend in a Docker image on Azure Container Apps; .NET APIs as code on Azure App Service (Linux), Free (F1) tier; tracking processor on Azure Functions. Everything is in the existing resource group `dmd-downs-wus2-rg`, in West US 2 except the database                                                                                                                                                                                                                                                                                                                                                                                                                                                  |
| Images                         | Only the React frontend's image is published, to GitHub Container Registry as a public image. API images are only for running locally. No Azure Container Registry                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                   |
| Look                           | One DOWNS look, from the logo. Colors and fonts are CSS custom properties in one theme file, light mode only. See the [brand guidelines](brand-guidelines.md)                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                        |
| Azure names                    | One app: `dmd-downs-<app>-wus2-<part>-<resource type>`, such as `dmd-downs-ops-wus2-api-as`. Shared: `dmd-downs-wus2-<resource type>`, such as `dmd-downs-wus2-asp`. Storage accounts, which can't contain `-`: `dmddowns<use>wus2sa`, such as `dmddownstfwus2sa`                                                                                                                                                                                                                                                                                                                                                                                                                                                    |
| API address                    | The browser calls the API directly, and the API allows only the page's address (CORS). The page reads the API's address from a file its container writes at startup, so one image works in every environment                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                         |
| API endpoints                  | Thin minimal APIs, mapped in their own files and not in `Program.cs`. Each passes its work to a handler class. The handler catches its own exceptions, logs them as CLAUDE.md says, and returns a generic error, because shared middleware can't know what the code was trying to do. `GET /api/greeting` is the one exception: it is temporary and will be removed                                                                                                                                                                                                                                                                                                                                                  |
| Database                       | Azure SQL Database on the free offer, in West US 3 because Azure doesn't let this subscription create a SQL server in West US 2 (checked December 2026). A network round trip from the API takes about 38 milliseconds, so make few database calls per request. Its names use `wus3`: `dmd-downs-wus3-sql` and `dmd-downs-wus3-sqldb`                                                                                                                                                                                                                                                                                                                                                                                |
| Database changes               | Each module has its own EF Core migrations. The deploy workflow runs the database config after Terraform and before the apps, signed in as the deploy identity, which is the server's only administrator. It applies new migrations, registers the page's address for sign-in, deletes sign-in records more than 14 days old, and gives the API its access. Tables are never rolled back, so every migration must also work with the previous version of the apps. For example, removing a column takes two merges: one that stops using it, then one that removes it. A deployment that would delete or replace the server or database fails before changing Azure. Only the owner can remove them, using Terraform |
| Database and Key Vault network | Both can be reached from outside the portal's own resources: the database from anything in Azure, the Key Vault from anywhere. The Free tier API has no private path to them and shares its outgoing addresses with other customers. Microsoft Entra sign-in and roles protect them. The database refuses usernames and passwords. [#41](https://github.com/davidderf/downs-shipping-demo/issues/41) will narrow the database's access. The owner deferred it on December 30, 2026                                                                                                                                                                                                                                   |
| Messaging                      | Azure Queue Storage. Not Service Bus. Event Grid is optional later                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                   |
| Files                          | Azure Blob Storage for shipping labels and proof-of-delivery images, when a feature needs them                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                       |
| Azure access                   | Managed identity with only the roles each app needs. No database passwords or storage keys. The API's identity is its own resource, `dmd-downs-ops-wus2-api-id`, so replacing the App Service doesn't change it. It can read and change data, but not tables, and read secrets. The trial runs in December 2026 showed that this works on the F1 tier                                                                                                                                                                                                                                                                                                                                                                |
| Pipeline access                | GitHub Actions signs in to Azure with OIDC, using one identity that can only read for pull request previews and one that deploys from `main`. No stored Azure client secret                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                          |
| Secrets                        | Key Vault for the few real ones, such as the sign-in keys, the accounts key and the simulator's API key. Locally, .NET user-secrets, and a git-ignored `.env` only for the local database's password. Terraform state can expose values, so set secrets outside Terraform                                                                                                                                                                                                                                                                                                                                                                                                                                            |
| Terraform                      | One Terraform project, with state in Azure Blob Storage. `terraform destroy` removes everything Terraform created, including the database's data. Azure keeps the deleted Key Vault and its secrets for 7 days, and a deployment in that time recovers it. It leaves what the owner set up once: the resource group, the state storage and the two pipeline identities. Resource names can be reused straight away, but the frontend gets a new web address. See the [setup guide](../../infrastructure/README.md)                                                                                                                                                                                                   |
| Integration tests              | SQL Server in Docker through Testcontainers, not an in-memory database                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                               |
| End-to-end tests               | One or two Playwright tests for the first release, then more as time allows. They live in `/tests/e2e`, separate from `dotnet test`                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                  |
| Sign-in                        | OAuth 2 Authorization Code Flow with PKCE, using [OpenIddict](https://github.com/openiddict/openiddict-core). ASP.NET Core Identity stores users and hashed passwords in SQL. Don't hand-write either part. The login page has a "Continue as demo reviewer" button                                                                                                                                                                                                                                                                                                                                                                                                                                                  |
| Sessions                       | A session ends 30 minutes after its last renewal, 8 hours after the password was entered, at sign-out, or when the password changes. The server checks this at each renewal, and the page renews only while someone is active. An access token lasts 5 minutes and is checked without the database, so it can outlive its session by that long                                                                                                                                                                                                                                                                                                                                                                       |
| Tokens in the browser          | Only in the page's memory, never in browser storage. A refresh or new tab goes briefly through the API's address, where a cookie says which session the browser has. The cookie can't be used to call the API                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                        |
| API access                     | Every endpoint needs an access token unless its own mapping says otherwise. An access token works for one portal's API only                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                          |
| Accounts                       | The owner creates accounts and sets passwords through `/api/accounts`, with the accounts key in an `X-Api-Key` header. That key works nowhere else                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                   |
| Sign-in for other portals      | `/src/lib/sign-in` never mentions the Operations Portal. A portal's API adds it and supplies the portal's name, page address, client ID, API audience, keys and look, and the database config registers its page. Before adding a second portal, decide which accounts may use it, and whether signing in to one also signs in to the other                                                                                                                                                                                                                                                                                                                                                                          |
| Sign-in keys                   | OpenIddict's signing and encryption keys come from Key Vault, and ASP.NET Core's Data Protection keys are also stored outside the deployed app. Otherwise sign-ins can break whenever the API restarts                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                               |
| C# project names               | `Downs.<Area>.<Name>`, such as `Downs.Modules.Shipments`                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                             |
| Decision records               | `docs/decisions/<NNNN>-<title>.md`                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                   |
| Roles                          | Agent and supervisor, plus the read-only demo login. See [Domain terms](#domain-terms)                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                               |

## Cost limits

The budget is **under $2 a month**. Everything stays in an always-free allowance except small charges for Key Vault, Storage, Functions and data sent between regions. Offers that are free for only 12 months don't count. Ask before adding any other billed resource.

Allowances are per month unless the table says otherwise. Checked against Microsoft's pages in December 2026. The owner also checked them for West US 2 in the Azure pricing calculator.

| Service                                                                                                                             | Allowance                                                          | What it means for the design                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                        |
| ----------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------ | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| [Container Apps](https://learn.microsoft.com/en-us/azure/container-apps/billing)                                                    | 180,000 vCPU-seconds, 360,000 GiB-seconds, 2M requests, all shared | Runs the frontend only. Minimum replicas 0. About 200 running hours in total at 0.25 vCPU and 0.5 GiB. Expect slow first loads                                                                                                                                                                                                                                                                                                                                                                                                                      |
| [App Service, Free F1](https://learn.microsoft.com/en-us/azure/azure-resource-manager/management/azure-subscription-service-limits) | 60 CPU minutes a day, 1 GB of memory                               | Runs the API only. No Always On, so the API can unload when idle. In the trial run, the first call after 40 to 51 idle minutes took 0.4 to 3.3 seconds. When the daily CPU minutes run out, [the API stops and returns 403 errors](https://learn.microsoft.com/en-us/azure/app-service/web-sites-monitor) until the quota resets                                                                                                                                                                                                                    |
| [Azure SQL](https://learn.microsoft.com/en-gb/azure/azure-sql/database/free-offer?view=azuresql)                                    | 100,000 vCore-seconds, 32 GB                                       | Set the limit behavior to `AutoPause`, never `BillOverUsage`. Pauses after 15 idle minutes, although Azure reports 60 for its setting. In the trial run it took about 50 seconds to wake, close to the 60 seconds after which the Operations web gives up. So retry the first connection, and keep health checks and timers off the database. When the allowance runs out, the database can't be reached until the next month, so deployments fail too. Data sent between West US 2 and West US 3 costs $0.02 per GB, so page results on the server |
| [Functions, Flex Consumption](https://azure.microsoft.com/en-us/pricing/details/functions/)                                         | 250,000 executions, 100,000 GB-seconds                             | [Smallest instance is 512 MB](https://learn.microsoft.com/azure/azure-functions/flex-consumption-plan). No always-ready instances, which have no free allowance                                                                                                                                                                                                                                                                                                                                                                                     |
| Queue and Blob Storage, Key Vault                                                                                                   | None found                                                         | Checking an empty queue is billed. Keep the deployed [`maxPollingInterval`](https://learn.microsoft.com/azure/azure-functions/functions-bindings-storage-queue) at 1 minute or more                                                                                                                                                                                                                                                                                                                                                                 |
| [Azure Monitor logs](https://azure.microsoft.com/en-us/pricing/details/monitor/)                                                    | 5 GB                                                               | Keep to the log levels in CLAUDE.md                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                 |

Terraform must also:

- Create a $5 budget that emails the owner at $1 spent, $2 forecast for the month and $5 spent. The emails can arrive a day or two late and don't stop charges. Anyone can keep the frontend awake past its free allowance, so the [setup guide](../../infrastructure/README.md#switch-off-the-operations-web-quickly) says how to switch it off.
- Leave Key Vault purge protection off, so the vault can be fully removed.
- Set the SQL free offer through the `azapi` provider (`useFreeLimit`, `freeLimitExhaustionBehavior`). `azurerm_mssql_database` still had no setting for it in version 5.16.0, checked in December 2026.

## Data and privacy

- Sender and recipient names, addresses, emails and phone numbers are PII, even though the values are synthetic. Handle them as if they were real.
- Most portal features show PII, so expect "Yes" on a design's `PHI, PII or money` line. That makes the Adversarial Review mandatory.
- Seed data is obviously fake, such as "Pat Example" and `example.com` addresses. Generate it from a fixed seed so tests and screenshots are repeatable.
- The repo, its issues and its pull requests are public. Never post secrets, Azure subscription or tenant IDs, or personal details.

## Open decisions

| Question                                     | Suggested default                                                                |
| -------------------------------------------- | -------------------------------------------------------------------------------- |
| Where does the ingestion endpoint live?      | In the Operations Portal API for the first release, protected by its own API key |
| Do exceptions open automatically from scans? | Seeded for piece 1; automatic creation decided with the tracking pipeline        |
| How many shipments are seeded?               | Enough to need indexes and paging, such as 100,000, with a smaller set for tests |
| What is a shipment exception called in C#?   | `ExceptionCase`, because .NET reserves the `Exception` suffix for thrown types   |
