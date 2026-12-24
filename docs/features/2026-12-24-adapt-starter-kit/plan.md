# Adapt the Starter Kit to DOWNS Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Make the project instructions describe DOWNS, and make the repo public with secret scanning on.

**Architecture:** Hand edits to three Markdown files, one reviewed commit each. GitHub settings change outside the pull request, after a scan, and the pull request merges last.

**Tech Stack:** Markdown, Prettier 3.10.3, GitHub CLI, gitleaks v8.30.1 in Docker.

**Spec:** [design.md](design.md)

**Issue:** #14 "Project instructions match DOWNS and the repo is public with secret scanning"

**Branch:** `chore/14-adapt-starter-kit`

## Global Constraints

- The exact text `PHI, PII or money` stays on the 5 lines of `CLAUDE.md` that have it. It is the only place health terms remain in that file.
- Rules keep their meaning, except the testing changes in Task 1.
- Don't edit `.claude/skills/`, `.claude/agents/` or either `LICENSE`.
- Synthetic data only: "Pat Example" and `example.com`.
- Run `npx prettier@3.10.3 --write <file>` on each changed file before staging.
- The owner changes the repo's visibility, not the agent.

## Review Focus

- A rule is weakened while its wording changes: every security and logging rule still covers PII, secrets and credentials (Task 1, Step 5).
- The Adversarial Review stops recognizing sensitive changes: the 5 exact lines remain, and the list of data to look for still covers names, emails, phones, addresses and money (Task 1, Step 4).
- The two instruction files disagree on testing or hosting (Task 2, Step 5).
- Workflow logs become public with the repo: they hold no secrets or personal details (Task 5, Step 2).
- A README or project context link fails for a visitor who isn't signed in (Task 5, Step 6).

---

### Task 1: `CLAUDE.md` describes customer data and shipments

**Files:** Modify `CLAUDE.md`

- [ ] **Step 1: Run the health terms check and see it fail**

```bash
sed 's/PHI, PII or money//g' CLAUDE.md | grep -nwiE 'PHI|patients?|appointments?|medical|health|visits?|reminders?|DOB|reschedul[a-z]*|[a-z-]*-(patient|visit)-[a-z-]*'
```

Expected: about 20 lines.

- [ ] **Step 2: Reword the rules**

| Where                                   | Change                                                                                                                                                                                  |
| --------------------------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Security, first rule                    | "including PHI, PII and secrets" becomes "including PII and secrets"                                                                                                                    |
| Security, "NEVER leak PHI"              | "NEVER leak customer PII (e.g., sender and recipient names, addresses, emails and phone numbers) including but not limited to", then the same list                                      |
| Security, encryption and synthetic data | "PHI" becomes "PII"                                                                                                                                                                     |
| Logging, first rule                     | "NEVER log PHI, PII," becomes "NEVER log PII,". The sensitive identifier example becomes "an email address or phone number"                                                             |
| Logging, route pattern                  | `/shipments/:id`                                                                                                                                                                        |
| Project Workflow                        | "Check for PHI and secrets" becomes "Check for PII and secrets"                                                                                                                         |
| Adversarial Review, diff bullet         | "Look for patient data in entities, DTOs and API responses" becomes "Look for customer data (senders and recipients) in entities, DTOs and API responses". The rest of the bullet stays |
| Adversarial Review, finding bullet      | "exposed PHI or PII" becomes "exposed PII"                                                                                                                                              |

- [ ] **Step 3: Replace the examples**

Logging table:

| Row                    | Situation                                                 | Log                                                                                                                                  |
| ---------------------- | --------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------ |
| Endpoint entered       | Unchanged                                                 | `"Getting shipment {ShipmentId}"`                                                                                                    |
| Preference             | Delivery notification goes by SMS because of a preference | `"Sending notification {NotificationId} by {Channel}"`                                                                               |
| SMS timeout            | Unchanged                                                 | Exception object + `"SMS send failed for notification {NotificationId}, falling back to email"`                                      |
| Database timeout       | Database call times out while rerouting                   | Exception object + `"Failed to save changes to shipment {ShipmentId} while rerouting it"`                                            |
| Duplicate email        | Unchanged                                                 | No exception object: `"Could not create customer {CustomerId}, duplicate {FieldName}: {ExceptionType} at {SourceFile}:{LineNumber}"` |
| Rejected: interpolated | Unchanged                                                 | `$"Saved shipment {shipment.Id}"`                                                                                                    |
| Rejected: PHI          | Rejected: contains PII                                    | `"Saved shipment for Pat Example, pat@example.com"`                                                                                  |

Branch and commit examples:

| Today                                                | Becomes                                               |
| ---------------------------------------------------- | ----------------------------------------------------- |
| `feature/42-export-visit-history`                    | `feature/42-export-shipment-history`                  |
| `#12 feature: Add patient export button`             | `#12 feature: Add shipment export button`             |
| `#31 bug: Fix reminder sent twice for same visit`    | `#31 bug: Fix notification sent twice for same scan`  |
| `Merge branch 'main' into feature/12-patient-export` | `Merge branch 'main' into feature/12-shipment-export` |

Testing section:

- "Every feature" bullet: `Every feature: unit tests and integration tests. Add E2E tests only when the issue asks for them.`
- Integration dependencies: `SQL Server in Docker (Testcontainers), fake API clients`
- E2E purpose: `Full pipeline in a browser (Playwright) with real external APIs`
- Closing line: `E2E tests live in /tests/e2e. When an issue asks for them, write them but do not run them locally - they run in the post-deploy pipeline.`

- [ ] **Step 4: Run the checks and see them pass**

Rerun Step 1. Expected: no output. Then:

```bash
grep -c 'PHI, PII or money' CLAUDE.md
```

Expected: `5`.

- [ ] **Step 5: Read the diff rule by rule**

Run `git diff CLAUDE.md`. Expected: apart from the Testing section, no rule covers less than before, and no line changes that isn't listed above, other than table padding from Prettier.

- [ ] **Step 6: Stage and stop for review**

Suggested commit message: `#14 task: Describe customer data and shipments in CLAUDE.md`

### Task 2: Project context matches the settled decisions

**Files:** Modify `docs/references/project-context.md`

- [ ] **Step 1: Update hosting**

- Hosting decision: `React frontend in a Docker image on Azure Container Apps; .NET API on Azure App Service, Free (F1) tier; tracking processor on Azure Functions`
- Sign-in keys decision: "whenever the app scales to zero" becomes "whenever the API restarts", because the API no longer runs on Container Apps.

- [ ] **Step 2: Update cost limits**

- Container Apps row: say that it covers the frontend only. The allowance numbers and minimum replicas of 0 stay.
- Add a row after it: [App Service, Free F1](https://learn.microsoft.com/en-us/azure/azure-resource-manager/management/azure-subscription-service-limits). Allowance: `60 CPU minutes a day, 1 GB of memory`. Design meaning: `No Always On, so the API unloads when idle and the first call is slow. Runs the API only`.
- The line above the table says allowances are per month: add "unless the table says otherwise".

- [ ] **Step 3: Move the two settled questions from Open decisions to Decisions**

- C# project names: `Downs.<Area>.<Name>`, such as `Downs.Modules.Shipments`
- Decision records: `docs/decisions/<NNNN>-<title>.md`

- [ ] **Step 4: Trim the setup list**

Keep only the "Add build-and-test and deploy workflows" item. Remove the other seven.

- [ ] **Step 5: Compare the two files**

```bash
grep -nE 'Testcontainers|Playwright|e2e|Container Apps|App Service' CLAUDE.md docs/references/project-context.md
grep -c '^- \[ \]' docs/references/project-context.md
```

Expected: no line contradicts another, and the count is `1`.

- [ ] **Step 6: Stage and stop for review**

Suggested commit message: `#14 task: Update hosting, cost limits and setup list in project context`

### Task 3: README introduces DOWNS

**Files:** Modify `README.md`

- [ ] **Step 1: Write the README with these parts, in this order**

1. Title: `DOWNS: Worldwide Shipper Demo`
2. What it is: DOWNS (Dependable Overnight Worldwide Network Shipping) is a fictional shipper, and this repo is a public demo of its internal and customer-facing systems. All companies, people, addresses and shipments are synthetic.
3. `Status`: in progress. The first release is the Operations Portal, where staff search shipments, see a shipment's timeline and work an exceptions queue. No release date.
4. `How it is built`: React and TypeScript, .NET 10, Azure. Links to the project context and `CLAUDE.md`, saying what each one covers.
5. `Credits and license`: the repo is under the MIT License, © 2026 David Derf ([LICENSE](../../../LICENSE)). It started from David Derf's AI-Assisted Development Starter Kit. Most skills in `.claude/skills/` are derived from [superpowers](https://github.com/obra/superpowers), © 2025 Jesse Vincent, used under the MIT License ([.claude/skills/LICENSE](../../../.claude/skills/LICENSE)).

Links in the README are relative to the repo root.

- [ ] **Step 2: Check that every linked file exists**

```bash
grep -oE '\]\([^)#]+' README.md | cut -c3- | grep -v '^http' | xargs -I{} test -e {} && echo ok
```

Expected: `ok`.

- [ ] **Step 3: Stage and stop for review**

Suggested commit message: `#14 task: Introduce DOWNS in the README`

### Task 4: Labels

Done before the code reviews, because deferred findings are filed with `tech debt`. Nothing to commit.

- [ ] **Step 1: Create both labels**

```bash
gh label create spike --description "Timeboxed research" --color 5319e7
gh label create "tech debt" --description "Design or code quality work to do later" --color fbca04
```

- [ ] **Step 2: Check them**

Run `gh label list`. Expected: both appear.

### Task 5: Go public and merge

Runs after the Correctness Review, the Adversarial Review step, the merge from `main`, and opening the pull request with `Closes #14`. There is no .NET or TypeScript project yet, so Prettier's check on the changed files stands in for the final build and test.

- [ ] **Step 1: Scan a fresh clone's full history**

```bash
git clone --mirror https://github.com/davidderf/downs-shipping-demo.git "<scratchpad>/scan/repo.git"
MSYS_NO_PATHCONV=1 docker run --rm -v "<scratchpad>/scan:/scan" ghcr.io/gitleaks/gitleaks:v8.30.1 git /scan/repo.git --redact --verbose
git --git-dir "<scratchpad>/scan/repo.git" log --all --format='%ae%n%ce' | sort -u
```

Expected: `no leaks found`, and only GitHub no-reply addresses.

- [ ] **Step 2: Check history, issues, pull requests and workflow logs for Azure IDs and personal details**

Search the clone's history (`git log --all -p`), issue and pull request bodies and comments with their edit history, and every workflow run's log for GUIDs, email addresses, phone numbers and local user folder paths. GitHub keeps earlier versions of edited text, and they are public too:

```bash
gh api graphql -f query='{ repository(owner: "davidderf", name: "downs-shipping-demo") {
  issues(first: 100) { nodes { number userContentEdits(first: 50) { nodes { diff } } comments(first: 50) { nodes { userContentEdits(first: 20) { nodes { diff } } } } } }
  pullRequests(first: 50) { nodes { number userContentEdits(first: 50) { nodes { diff } } comments(first: 50) { nodes { userContentEdits(first: 20) { nodes { diff } } } } } }
} }'
```

Expected: only synthetic examples, no-reply addresses, and random IDs from GitHub's runners. Repeat this step after opening or editing the pull request.

- [ ] **Step 3: Stop if anything was found**

Tell the owner what and where, without repeating a secret's value. The repo stays private until they decide.

- [ ] **Step 4: The owner checks their email settings and makes the repo and project board public**

At <https://github.com/settings/emails>, "Keep my email addresses private" and "Block command line pushes that expose my email" are on. Then the owner makes the [project board](https://github.com/users/davidderf/projects/2) public, because it has its own visibility and the project context links to it, and runs:

```bash
gh repo edit davidderf/downs-shipping-demo --visibility public --accept-visibility-change-consequences
```

- [ ] **Step 5: Turn on both protections**

```bash
gh api -X PATCH repos/davidderf/downs-shipping-demo -F 'security_and_analysis[secret_scanning][status]=enabled' -F 'security_and_analysis[secret_scanning_push_protection][status]=enabled' -q .security_and_analysis
```

Expected: both show `enabled`. Don't test it by pushing a secret.

- [ ] **Step 6: Check it as a visitor**

```bash
curl -s -o /dev/null -w '%{http_code}\n' https://github.com/davidderf/downs-shipping-demo
```

Expected: `200`. Check each web link in the branch's README and project context the same way, adding `-L` to follow redirects.

- [ ] **Step 7: Record the evidence and merge**

Check off each acceptance criterion in #14, then ask the owner to merge the pull request. Expected: #14 closes.
