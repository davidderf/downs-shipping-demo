# DOWNS Project Context

DOWNS (Dependable Overnight Worldwide Network Shipping) is a fictional worldwide shipper. This repo is a public demo of its internal and customer-facing systems. All companies, people, addresses and shipments in it are synthetic.

This file says what is being built and which decisions are already made. [CLAUDE.md](../../CLAUDE.md) says how to work: coding standards, logging, testing, branches, commits and review gates. This file doesn't repeat those rules.

## Using this file

1. Read this file, then the GitHub issue you were given and its parent feature issue.
2. Read a feature's `docs/features/` folder only if the issue builds on that feature.
3. Treat [Decisions](#decisions) as settled. If an issue conflicts with one, ask before designing around it.
4. If the issue depends on an [open decision](#open-decisions), raise it during Clarification. The default there is a suggestion, not an approval.
5. When a decision changes or an open one is settled, update this file in the same pull request.

This file describes the target. Check the repo and its issues for what exists so far.

## Release plan

**First release: the Operations Portal.** Target January 4, 2027, with no new features after January 2.

| Order | Piece                                                                                                                | Release        |
| ----- | -------------------------------------------------------------------------------------------------------------------- | -------------- |
| 1     | Portal and API running locally in Docker with seeded data: shipment search, detail with timeline, exceptions queue   | First          |
| 2     | Azure deployment with Terraform and GitHub Actions, and a read-only demo login                                       | First          |
| 3     | Tracking pipeline: Queue Storage, Function and Key Vault, fed by a small script that stands in for the simulator     | First          |
| 4     | README with a diagram, screenshots and live link, plus 3 or 4 short decision records                                 | First          |
| 5     | SOAP customs broker, then the dashboard (on-time rate, exceptions by region), then one or two Playwright tests       | If time allows |
| 6     | Java carrier simulator with contract tests, Angular public tracker, MCP server, AWS delivery notifications, in order | Later          |

Deploy one page and one API call to Azure early, before piece 1 is finished, to find sign-in and pipeline problems while there is time to fix them.

Don't build ahead for later pieces: no empty folders, placeholder projects or unused abstractions.

## Domain terms

| Term               | Meaning                                                                                      |
| ------------------ | -------------------------------------------------------------------------------------------- |
| Shipment           | One package moving from a sender to a recipient, identified to people by its tracking number |
| Carrier scan       | A raw report that a package was seen at a place and time, sent to the ingestion endpoint     |
| Tracking event     | A validated scan saved to a shipment's history. The timeline is its list of tracking events  |
| Shipment exception | A delayed or damaged package that staff must assign, note and resolve. Not a .NET exception  |
| Agent, supervisor  | The two staff roles in the portal                                                            |
| Demo login         | A read-only sign-in for people reviewing the project                                         |

## Architecture

- **Operations Portal:** React and TypeScript frontend, with a thin .NET 10 API over the feature modules. Search filters and pages on the server. The queue and detail screens must work on a phone.
- **Modules:** a modular monolith. `Shipments` owns shipments and tracking events. `Exceptions` owns the exceptions workflow.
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
    /shared                      logging, auth, helpers
    /integrations/<Name>         typed clients for internal and external APIs
    /modules
      /Shipments
      /Exceptions
/tests
  /<Project>.Tests
    /Unit
    /Integration
  /Architecture.Tests
  /e2e                           Playwright
DOWNS.slnx
```

Create a folder only when an issue needs it.

### Dependency rules

- An app never references another app. It calls one through a typed client in `/src/lib/integrations/<Name>`.
- Apps may reference modules, `shared` and integrations. Libraries never reference apps.
- A module never uses another module's internals, tables or DbContext, only its public contract.
- Each module has its own DbContext and its own SQL schema in the one database.
- `shared` holds cross-cutting code only: no business entities and no DbContext.
- `/tests/Architecture.Tests` enforces these rules.

## Decisions

| Area              | Decision                                                                                                                                                                                  |
| ----------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Source and CI/CD  | GitHub only: one repo, GitHub Issues and Project, GitHub Actions. Each workflow runs only when its own folders change                                                                     |
| Hosting           | Docker images on Azure Container Apps; the tracking processor on Azure Functions                                                                                                          |
| Images            | GitHub Container Registry, public images. No Azure Container Registry                                                                                                                     |
| Database          | Azure SQL Database on the free offer                                                                                                                                                      |
| Messaging         | Azure Queue Storage. Not Service Bus. Event Grid is optional later                                                                                                                        |
| Files             | Azure Blob Storage for shipping labels and proof-of-delivery images, when a feature needs them                                                                                            |
| Azure access      | Managed identity with only the roles each app needs. No database passwords or storage keys                                                                                                |
| Pipeline access   | GitHub Actions and HCP Terraform sign in to Azure with OIDC. No stored Azure client secret                                                                                                |
| Secrets           | Key Vault for the few real ones, such as the simulator's API key. Locally, .NET user-secrets or a git-ignored `.env`. Terraform state can expose values, so set secrets outside Terraform |
| Terraform         | One Terraform project, with state in HCP Terraform's free plan, so `terraform destroy` removes everything                                                                                 |
| Integration tests | SQL Server in Docker through Testcontainers, not an in-memory database                                                                                                                    |
| End-to-end tests  | In `/tests/e2e`, separate from `dotnet test`                                                                                                                                              |

## Cost limits

The budget is **under $2 a month**. Everything stays in an always-free allowance except small charges for Key Vault, Storage and Functions. Offers that are free for only 12 months don't count. Ask before adding any other billed resource.

Allowances are per month. Checked against Microsoft's pages in December 2026, some from saved copies: **check them again before the first deploy.**

| Service                                                                                          | Allowance                                                          | What it means for the design                                                                                                                                                        |
| ------------------------------------------------------------------------------------------------ | ------------------------------------------------------------------ | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| [Container Apps](https://learn.microsoft.com/en-us/azure/container-apps/billing)                 | 180,000 vCPU-seconds, 360,000 GiB-seconds, 2M requests, all shared | Minimum replicas 0. About 200 running hours in total at 0.25 vCPU and 0.5 GiB. Expect slow first loads                                                                              |
| [Azure SQL](https://learn.microsoft.com/en-gb/azure/azure-sql/database/free-offer?view=azuresql) | 100,000 vCore-seconds, 32 GB                                       | Set the limit behavior to `AutoPause`, never `BillOverUsage`. Pauses after 15 idle minutes, so retry the first connection, and keep health checks and timers off the database       |
| [Functions, Flex Consumption](https://azure.microsoft.com/en-us/pricing/details/functions/)      | 250,000 executions, 100,000 GB-seconds                             | [Smallest instance is 512 MB](https://learn.microsoft.com/azure/azure-functions/flex-consumption-plan). No always-ready instances, which have no free allowance                     |
| Queue and Blob Storage, Key Vault                                                                | None found                                                         | Checking an empty queue is billed. Keep the deployed [`maxPollingInterval`](https://learn.microsoft.com/azure/azure-functions/functions-bindings-storage-queue) at 1 minute or more |
| [Azure Monitor logs](https://azure.microsoft.com/en-us/pricing/details/monitor/)                 | 5 GB                                                               | Keep to the log levels in CLAUDE.md                                                                                                                                                 |

Terraform must also:

- Create a $5 budget alert. It warns but doesn't stop charges.
- Leave Key Vault purge protection off, so the vault can be fully removed.
- Set the SQL free offer through the `azapi` provider (`useFreeLimit`, `freeLimitExhaustionBehavior`). The `azurerm_mssql_database` documentation listed no setting for it in December 2026.

## Data and privacy

- Sender and recipient names, addresses, emails and phone numbers are PII, even though the values are synthetic. Handle them as if they were real.
- Most portal features show PII, so expect "Yes" on a design's `PHI, PII or money` line. That makes the Adversarial Review mandatory.
- Seed data is obviously fake, such as "Pat Example" and `example.com` addresses. Generate it from a fixed seed so tests and screenshots are repeatable.
- The repo, its issues and its pull requests are public. Never post secrets, Azure subscription or tenant IDs, or personal details.

## Open decisions

| Question                                         | Suggested default                                                                                      |
| ------------------------------------------------ | ------------------------------------------------------------------------------------------------------ |
| How do staff and demo users sign in?             | None yet. Settle it before the first authenticated endpoint                                            |
| What can a supervisor do that an agent can't?    | Assign work to other people; agents take and resolve their own                                         |
| Where does the ingestion endpoint live?          | In the Operations Portal API for the first release, protected by its own API key                       |
| What are the shipment and exception statuses?    | Settle them in the first Shipments and Exceptions issues, then add them to Domain terms                |
| Do exceptions open automatically from scans?     | Seeded for piece 1; automatic creation decided with the tracking pipeline                              |
| How many shipments are seeded?                   | Enough to need indexes and paging, such as 100,000, with a smaller set for tests                       |
| What are C# projects called?                     | `Downs.<Area>.<Name>`, such as `Downs.Modules.Shipments`                                               |
| What is a shipment exception called in C#?       | `ExceptionCase`, because .NET reserves the `Exception` suffix for thrown types                         |
| Where do decision records go?                    | `docs/decisions/<NNNN>-<title>.md`                                                                     |
| Do first-release features need end-to-end tests? | CLAUDE.md says every feature does; the release plan makes them "if time allows". Settle before piece 1 |

## Starter kit setup

One-time changes to the copied template. Delete this section once they are done.

- [ ] Add this line near the top of `CLAUDE.md`, so every session loads this file: `Project context: @docs/references/project-context.md`
- [ ] In `CLAUDE.md`, change the health data (PHI) rules and examples to customer data (PII), but keep the literal `PHI, PII or money` line, which the skills and review agent look for.
- [ ] In the `CLAUDE.md` testing table, change the integration layer's "In-memory DB" to "SQL Server in Docker (Testcontainers)".
- [ ] Remove the kit's own folders from `docs/features/`.
- [ ] Replace the kit's `README.md` with one for DOWNS, keeping the credits and `LICENSE` files.
- [ ] Turn on GitHub secret scanning and push protection.
- [ ] Add build-and-test and deploy workflows, then require the build check on `main`. The kit only includes `issue-status`.
