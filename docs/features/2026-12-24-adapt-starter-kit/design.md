# Adapt the starter kit to DOWNS

**Issue:** #14 (task 1.1 of #1)

**Branch:** `chore/14-adapt-starter-kit`

**PHI, PII or money:** No. This changes documentation, labels and repository settings. All example data is synthetic.

## Why

Developers and AI agents follow `CLAUDE.md` on every task. It should describe a shipping company's customer data before any application code is written, and GitHub should block secrets before the repo gets busy.

## Goals

- `CLAUDE.md` and the project context describe DOWNS and agree with each other.
- A visitor understands the repo from its README.
- The repo is public, with secret scanning and push protection on.

## Not included

- Health examples in `.claude/skills/` and `.claude/agents/`.
- Build, test and deploy workflows, and Azure resources.
- The full README with a diagram, screenshots and live link (#6).
- Application code.

## Constraints

- The exact text `PHI, PII or money` stays wherever it appears, because the Adversarial Review rules and the `brainstorming` skill use it. It is the only place health terms remain in `CLAUDE.md`.
- Rules keep their meaning. Only the kind of data and the examples change, except for the testing changes below.
- Both `LICENSE` files stay.

## Approaches

| Approach                        | Trade-off                                                                                   |
| ------------------------------- | ------------------------------------------------------------------------------------------- |
| **Edit by hand, one PR (pick)** | Each rule is read in context, and one review covers the whole change                        |
| Find and replace health terms   | Faster, but breaks the exact text above and leaves examples that make no sense for shipping |
| Separate PRs for docs and setup | Smaller reviews, but the setup list in the project context would need two rounds of edits   |

## Changes

### `CLAUDE.md`

- **Security and logging rules:** PHI becomes customer PII. A sensitive identifier example becomes an email address or phone number.
- **Logging examples:** use shipments, customers and delivery notifications, such as `"Getting shipment {ShipmentId}"`. The rejected example becomes `"Saved shipment for Pat Example, pat@example.com"`.
- **Branch and commit examples:** use shipping features instead of patients and visits.
- **Adversarial Review:** the list of data to look for names customer data, meaning senders and recipients, instead of patient data.
- **Testing:**
  - Every feature needs unit and integration tests. It needs end-to-end tests only when the issue asks for them.
  - Integration tests use SQL Server in Docker (Testcontainers) and fake API clients.
  - End-to-end tests use Playwright, live in `/tests/e2e`, and still run only in the post-deploy pipeline.

### Project context

- **Hosting:** the React frontend runs on Azure Container Apps, the .NET API on Azure App Service (Free F1 tier), and the tracking processor on Azure Functions.
- **Cost limits:** add F1's limits (60 CPU minutes a day, 1 GB of memory, no Always On). Container Apps usage covers the frontend only.
- **Settled decisions:** move C# project names and the decision record location from Open decisions to Decisions, as #1 settled them.
- **Setup list:** only the build-and-test and deploy workflow item remains.

### README

A short page that covers:

- what DOWNS is, and that its companies, people and shipments are synthetic
- what the first release will include, and that it is in progress
- links to the project context and `CLAUDE.md`
- credits: the AI-Assisted Development Starter Kit by David Derf, and [superpowers](https://github.com/obra/superpowers) by Jesse Vincent, with links to both licenses

### GitHub

- Create the `spike` and `tech debt` labels.
- Make the repo public and turn on secret scanning and push protection, in the order below.

## Going public

1. Scan the full git history with gitleaks, and check issues and pull requests for secrets, Azure IDs and personal details.
2. Check that every author and committer email on `main` and this branch is a GitHub no-reply address.
3. If either check finds a problem, the repo stays private until the owner decides how to handle it.
4. The owner makes the repo public.
5. Turn on secret scanning and push protection, and confirm both are on.
6. Confirm the repo opens without signing in.
7. Merge the pull request. It waits until this point because it removes secret scanning from the setup list.

The owner also confirms that GitHub's "Keep my email addresses private" and "Block command line pushes that expose my email" settings are on.

## How it is checked

There is no application code, so there are no automated tests to add. The checks are:

- a search of `CLAUDE.md` for health terms finds only the exact text above
- `CLAUDE.md` and the project context are read side by side for testing and hosting
- every link in the README and project context works
- Prettier passes on the changed files
- each acceptance criterion in #14 is checked off with evidence

## Left to the builder

Exact wording, the label colors and descriptions, and the order of the edits.
