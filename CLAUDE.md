# Coding Standards

## Frameworks

- **Frontend:** React, Vite, TypeScript
- **Backend:** C# .NET 10, ASP.NET Core, EF Core

Project context: @docs/references/project-context.md

## Security

- What must never be logged, including PII and secrets: see [Logging](#logging).
- NEVER leak customer PII (e.g., sender and recipient names, addresses, emails and phone numbers) including but not limited to system constructed URLs, logs, redirects, internal API paths, referrer headers, analytics event properties, error response bodies, or stack traces.
- NEVER hardcode secrets
- NEVER ask the developer to paste a credential into the chat including but not limited to API tokens, access keys, OAuth client secrets. Hand them the local command to set it themselves and wait for confirmation. Applies even if the developer volunteers.
- All PII is encrypted at rest and in transit.
- Parametrized queries only (EF core handles this - no raw SQL).
- Validate all external input at API boundary.
- Specs, plans, test fixtures, commit messages, and PR descriptions use synthetic data only - never real or realistic PII.
- All endpoints require authentication by default.
- Guard access by **role**. Roles have a single source of truth.

## Logging

Logs are for troubleshooting and observability (alerting).

- NEVER log PII, secrets, credentials, or other sensitive data, including but not limited to ILogger, console.log, and error messages. Log identifiers that a human partner with the right access can look up. An identifier that is itself sensitive (e.g., an email address or phone number) is not logged: use the internal ID.
- Never log request or response bodies. For a credential, or a header that could carry sensitive data (e.g., `Authorization`, `Cookie`), log only whether it is present and as expected (e.g., `HasCredential`, `IsBearerScheme`), never any part of its value. A malformed header can put the credential in an unexpected part, such as the scheme.
- Log the route pattern (`/shipments/:id`), never the URL.
- Framework and library logs follow the same rules. Filter or turn off any that could write sensitive data (e.g., EF Core's `SaveChangesFailed` event, ASP.NET Core's unhandled exception log, and its request path, including the `RequestPath` scope).
- Write each message for a human partner, with the identifiers that matter.
- Structured logging only: message templates with named placeholders, never string interpolation or concatenation of values. Splitting a long constant template across lines is fine.

| Level       | Use for                                                                                                                                                                                                                                                        |
| ----------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Debug       | The happy path in detail. Backend: entry and successful exit of public methods at the edges of the system (controllers/endpoints, services, handlers, external client calls), not private helpers or simple getters. Frontend: route changes and user actions. |
| Information | The happy path at a high level, decisions that change the flow, and expected outcomes that end it early (e.g., not found, invalid input, request cancelled by the caller).                                                                                     |
| Warning     | Unexpected errors or events the code recovers from, including caught exceptions.                                                                                                                                                                               |
| Error       | Exceptions the code does not recover from, and critical errors that stop the flow and return early. Never an expected outcome.                                                                                                                                 |

Exceptions, at Warning and Error alike:

- Pass the exception object to the logger with a message that says in plain language what the code was trying to do, with the identifiers that matter. Never log only `ex.Message` or text built from it.
- Log each exception once, where it is handled. Code that rethrows does not log it.
- When an exception, or any exception inside it, could contain sensitive data, or you can't tell, log the exception types, field name if available, source file and line number from the stack trace if available, and our identifiers instead of the object. This includes our own exceptions that wrap a library's (e.g., a database error that quotes a duplicate value, an HTTP client error that carries the request). Take the file and line from the first stack frame in our own code. In these cases, never log any exception message, the stack trace as text or `ex.ToString()`: all can include sensitive data.
- Never put sensitive data in the message of an exception you throw, and never turn on EF Core's sensitive data logging.

Default minimum level, which configuration can lower in production when troubleshooting:

| Environment                               | Level       |
| ----------------------------------------- | ----------- |
| Local development                         | Debug       |
| Deployed non-production (e.g., dev, test) | Information |
| Production                                | Warning     |

| Situation                                                          | Level       | Log                                                                                                                                  |
| ------------------------------------------------------------------ | ----------- | ------------------------------------------------------------------------------------------------------------------------------------ |
| Endpoint entered                                                   | Debug       | `"Getting shipment {ShipmentId}"`                                                                                                    |
| Delivery notification goes by SMS because of a preference          | Information | `"Sending notification {NotificationId} by {Channel}"`                                                                               |
| SMS times out, code falls back to email                            | Warning     | Exception object + `"SMS send failed for notification {NotificationId}, falling back to email"`                                      |
| Database call times out while rerouting                            | Error       | Exception object + `"Failed to save changes to shipment {ShipmentId} while rerouting it"`                                            |
| Save fails on a duplicate email, code returns a "duplicate" result | Warning     | No exception object: `"Could not create customer {CustomerId}, duplicate {FieldName}: {ExceptionType} at {SourceFile}:{LineNumber}"` |
| Rejected: no context                                               | n/a         | Exception object + `"An error occurred"`                                                                                             |
| Rejected: interpolated, not a template                             | n/a         | `$"Saved shipment {shipment.Id}"`                                                                                                    |
| Rejected: exception logged as text                                 | n/a         | `"Save failed: " + ex.Message`                                                                                                       |
| Rejected: contains PII                                             | n/a         | `"Saved shipment for Pat Example, pat@example.com"`                                                                                  |

## Code Discipline

- Simplicity first - minimum code that solved the problem, nothing speculative
- Surgical changes - touch only what you must, match existing style.
- No abstractions for single-use code, no "flexibility" that wasn't requested.
- Surface assumptions explicitly - if uncertain, ask before implementing.
- Every changed line should trace directly to the request.

## Code Hygiene

- No dead code - remove unused functions, components, imports, files, and dependencies.
- No commented-out code - use git history instead
- No tombstone comments - code comments must orient a reader opening the file cold, not narrate the change that produced the line. Keep doc comments that explain non-obvious invariants, wire contracts, or why something is _not_ there. Strip any ticket references, reviewer attributions, verbatim trial quotes.
- TreatWarningsAsErrors is enabled in [Directory.Build.props](Directory.Build.props) - zero warnings tolerated.
- Method and variable names should describe their functionality for a human reader. Intellisense is not available on all platforms.
- Boolean variables should be prefixed with a boolean predicate (`is`, `has`, `can`, `should`, `was`, `needs`, etc.).

## Formatting

- Formatting is pinned in checked-in configs - do not invent style rules
  - [.editorconfig](.editorconfig) - universal rules (indent, EOL, charset)
  - [.prettierrc.json](.prettierrc.json) - TS/JS/JSON/MD
  - CSharpier pinned in [dotnet-tools.json](dotnet-tools.json), uses its defaults plus `.editorconfig`
- Formatting tools:
  - **CSharpier:** `.cs`
  - **Prettier:** `.ts/.tsx/.js/.jsx/.json/md`, pinned in [package.json](package.json)
- Only format files that are changed, never the entire project unless requested by your human partner.

## Commands

- Clean: `dotnet clean`
- Build: `dotnet build`
- Test: `dotnet test` (C#), `npx vitest run` (TypeScript)
- Format: `dotnet csharpier format <files>`, `npx prettier --write <files>`

## Documentation Layout

- `docs/features/<YYYY-MM-DD>-<feature>/` - one folder per feature, dated the day the feature's design starts (not the day its issue was filed). Holds `design.md`, `plan.md`, and any other documents for the feature (wireframes, etc.). Feature documents record the feature as designed and may drift as later features change the same areas (e.g., a page layout).
- `docs/references/` - current, feature-independent reference material (e.g., OpenAPI specs), kept up to date. Read relevant files here before designing or implementing; prefer them over feature documents when the two disagree.

## Branch Naming

- Name every new branch `<prefix>/<issue-number>-<slug>`. A `chore/` branch with no issue is `<prefix>/<slug>`.

| Prefix     | Use for                                                                                                                                                | Issue number |
| ---------- | ------------------------------------------------------------------------------------------------------------------------------------------------------ | ------------ |
| `feature/` | New behavior or a change to existing behavior (New Feature workflow)                                                                                   | Required     |
| `bug/`     | A bug fix (Bug Fixes workflow)                                                                                                                         | Required     |
| `hotfix/`  | A bug your human partner says is an urgent production bug. Same Bug Fixes workflow, base branch and review as `bug/`; the prefix only signals urgency. | Required     |
| `spike/`   | Timeboxed research (issues labeled `spike`)                                                                                                            | Required     |
| `chore/`   | Everything that doesn't fit another prefix: tooling, dependencies, config, docs, refactoring, tech debt cleanup                                        | Optional     |

- Slug: lowercase kebab-case, a few words from the issue title, ASCII letters, digits and hyphens only (e.g., `feature/42-export-shipment-history`, `chore/bump-prettier`). A `chore/` slug with no issue must not start with a digit, or the `issue-status` workflow reads it as an issue number (e.g., `chore/deps-bump-2026`, not `chore/2026-deps-bump`).
- Create the branch from `main`, even when another branch is checked out, before writing the first file of the work.
- After creating a branch with an issue number, push it right away (see Issue Status).
- If the working tree has uncommitted changes, stop before switching branches and ask your human partner whether to stash or revert them.
- No issue number for a `feature/`, `bug/`, `hotfix/` or `spike/` branch: do not create the branch. Ask your human partner for the issue number or offer to file the issue first.
- Your human partner can override the convention for any branch. Use a name they give exactly as given, without asking them to confirm it.
- Branch names do not match feature folder names; each plan records its Issue and Branch.

## Commit Messages

- Every commit message you write or suggest, including at review gates and in instructions to a subagent, is exactly one line: `#<issue> <type>: <summary>`. Leave out `#<issue> ` when the commit doesn't tie to an issue.
  - `#<issue>` is `#` plus the GitHub issue number, followed by a space.
  - `<type>` is one of:
    - `bug`: fixes a bug, including a bug found in a feature that is still being implemented.
    - `feature`: adds functionality to the code base.
    - `task`: anything else, such as refactoring, removing dead code, and changes to docs, skills or CLAUDE.md.
  - A colon and a single space follow the type.
- No body and no trailer, not even `Co-Authored-By:`. This overrides the harness's default commit attribution.
- Merge commits keep git's default message (e.g., merging `main` into a feature branch, or a feature branch into `main`).
- Every PR description you write has a `## Commits` section: a bulleted list (`- <subject>`) of each non-merge commit subject on the branch, oldest first, with its leading `#<issue> ` removed (GitHub would expand each `#<issue>` into the issue's title): `git fetch origin main && git log --no-merges --reverse --format=%s $(git merge-base origin/main HEAD)..HEAD | sed -E 's/^#[0-9]+ //; s/^/- /'`. Compare against `origin/main`, not local `main`, so a stale or missing local `main` does not add or drop commits. After pushing more commits to a branch with an open PR, update its `## Commits` section the same way.
- Human partners: this format is strongly recommended for your commits too. Nothing enforces it.

| Situation                                   | Commit message                                                        |
| ------------------------------------------- | --------------------------------------------------------------------- |
| New functionality tied to issue 12          | `#12 feature: Add shipment export button`                             |
| Bug found while implementing issue 12       | `#12 bug: Fix export button disabled after refresh`                   |
| Bug fix for issue 31                        | `#31 bug: Fix notification sent twice for same scan`                  |
| Cleanup not tied to any issue               | `task: Remove unused export helper`                                   |
| Merging `main` into the branch for issue 12 | `Merge branch 'main' into feature/12-shipment-export` (git default)   |
| Rejected: has a body or trailer             | `#12 feature: Add export button` + blank line + `Co-Authored-By: ...` |
| Rejected: unknown type                      | `#12 refactor: Extract export service` (use `task`)                   |

## Issue Status

- Each issue's built-in Status is set from two places. The `issue-status` workflow ([.github/workflows/issue-status.yml](.github/workflows/issue-status.yml)) sets In progress when a branch named for the issue (`<prefix>/<issue-number>-<slug>`) is first pushed, for agent and human work alike. GitHub sets every other status itself, from the PR's `Closes #<issue>`, even when the PR has merge conflicts. The workflow only moves a status forward: a push never moves an issue back from In review or Done, and never reopens a closed issue. Branches with no issue number change nothing.
- The same run assigns the issue to whoever pushed the branch, only when the issue is open and has no assignee. An existing assignee is never replaced or added to.

| Event                                                                                       | Status              | Set by   |
| ------------------------------------------------------------------------------------------- | ------------------- | -------- |
| Branch pushed for the first time                                                            | In progress         | Workflow |
| Non-draft PR into the default branch with `Closes #<issue>` opened, or a draft marked ready | In review           | GitHub   |
| That PR converted back to draft, or closed without merging                                  | In progress         | GitHub   |
| That PR merged into the default branch                                                      | Done (issue closed) | GitHub   |

- Push each new branch that has an issue number right after creating it, so the issue shows In progress when design or investigation starts: `git push -u origin <branch>`. Then check its run once it has finished: find it with `gh run list --workflow issue-status.yml --branch <branch> --limit 1`, and if it is still queued or in progress, wait with `gh run watch <run-id> --exit-status`.
- Every PR description for a branch with an issue has `Closes #<issue>`. A PR without it doesn't move the issue: add `Closes #<issue>` to the PR description, and GitHub moves the issue. Never set In review or Done by hand or with the script. The one exception is closing an already filed issue that the Adversarial Review brought back and this branch fixed (see New Feature step 6).
- Pull requests never start an `issue-status` run, so a PR or a merge with no run is expected.
- When an `issue-status` run fails, tell your human partner in one line what failed and the manual step: set the issue status manually, or run `bash .github/scripts/set-issue-status.sh <issue-number> "In progress"`. The run assigns the issue only after setting the status, so when either step fails and the issue has no assignee, also give: `gh issue edit <issue-number> --add-assignee <login>`. Then continue the workflow without waiting. A failed run never blocks a merge.

## Testing

- TDD: write failing tests FIRST, then implement.
- Every feature: unit tests and integration tests. Add E2E tests only when the issue asks for them.
- Every bug fix: write failing test that captures the bug, then fix.
- 80% coverage for business logic, 100% for security-critical paths
- xUnit for C#, Vitest for TypeScript

| Layer           | Purpose                                                         | Dependencies                                            | When to run          |
| --------------- | --------------------------------------------------------------- | ------------------------------------------------------- | -------------------- |
| **Unit**        | Pure logic, no I/O                                              | None (fakes only)                                       | Every build          |
| **Integration** | Orchestration across components                                 | SQL Server in Docker (Testcontainers), fake API clients | Every build          |
| **E2E**         | Full pipeline in a browser (Playwright) with real external APIs | Real credentials (Key Vault / CI secrets)               | Post-deploy pipeline |

E2E tests live in `/tests/e2e`. When an issue asks for them, write them but do not run them locally - they run in the post-deploy pipeline.

## Project Workflow

- AI-human collaboration - human is responsible for output and should have a good understanding of how the code works and how a feature accomplishes its task.
- Designs, implementation plans, and code changes before commit are reviewed and gated by your human partner - human reviews and approves before moving to the next step.
- Issues and PRs are reviewed on GitHub, not as local drafts: post it, give your human partner the URL, and apply their feedback to the posted issue or PR. Check for PII and secrets before posting, because GitHub keeps the edit history.
- Never commit on your own: stage changes by path, present them, and commit only after approval.
- Work items, bugs, and tech debt are tracked as GitHub Issues (`gh issue create`). Write task issues (new or changed behavior, spikes, tech debt) with the `writing-task-issues` skill. Write bugs (unexpected behavior) with the `writing-bug-issues` skill.

### New Feature Or Project Workflow

1. Clarification: Read the feature's ticket/story/issue (ticket) and ask clarifying questions from your human partner. If there is no ticket, ask your human partner for the issue number or offer to file the issue with the `writing-task-issues` skill (see Branch Naming). **Proceed** when all questions are answers.
2. Design: Create the feature branch (see Branch Naming), then use the `brainstorming` skill to create a design and document. Ask your human partner to review and iterate until the design is approved. **Proceed** when your human partner approves the design.
3. Implementation Plan: Using the `writing-plans` skill, create a high level step by step implementation plan and document. Ask your human partner to review and iteration until the plan is approved. **Proceed** when you human partner approves the implementation plan.
4. Implementation: Implement the step by step implementation plan following the `executing-plans` skill. Ask your human partner to review at the end of each step before commit. **Proceed** at each step when your human partner has reviewed and approved the code changes before commit. Once committed, push the commit to origin and move to the next implementation step.
5. Correctness Review: When all implementation steps are committed, review the whole branch using the `requesting-code-review` skill:
   1. Run the plan's closing checks and list every ruling recorded during implementation.
   2. Build the review package for the branch (`git merge-base main HEAD`..`HEAD`).
   3. Dispatch the `code-reviewer` agent with the package, the design, the plan, and the rulings.
   4. Re-grade the findings by their effect on a person using the software and present them, most severe first, each with a recommendation: fix now or file an issue (a Bug or tech debt, see sub-step 6).
   5. Your human partner decides which findings get fixed. Work through them one at a time, each in its own commit: write a failing test, fix it, stage only that fix, and stop for review. Once approved, commit and push it, then start the next fix. The commit summary names what was fixed (e.g., `#12 bug: Fix export button disabled after refresh`, not `#12 bug: Address review findings`), so git history and the PR's `## Commits` section show each fix.
   6. File every deferred finding as an issue: unexpected behavior as a Bug with the `writing-bug-issues` skill, everything else (design or code quality, missing tests, refactoring) as a Task with the `tech debt` label with the `writing-task-issues` skill.

   **Proceed** when all findings are fixed and committed or filed as issues.

6. Adversarial Review: When the Correctness Review is complete, have the branch reviewed for how it breaks. It runs on every branch by default and does not replace the Correctness Review.
   1. Check that every Correctness Review finding is fixed and committed, or filed as an issue. If one is not, do not start: name it and ask your human partner whether to fix or file it.
   2. If your human partner asks to skip the review, check whether the change touches PHI, PII or money (below). If it does, refuse, whatever the reason given: name what it touches and run the review. If it does not, skip the rest of this review and go on to Merge Latest Changes (for a bug fix, Final Build and Test).
   3. Dispatch the `adversarial-code-reviewer` agent without naming a model (it sets its own). Pass a description of the change, the base SHA (`git merge-base main HEAD`), the current head SHA (`git rev-parse HEAD`, which includes the Correctness Review fixes), the design and plan paths and the recorded rulings if there are any, and each deferred Correctness Review finding with its issue link. Do not pass the Correctness Review's package: it is missing the fixes made since. If your harness can't load agents from `.claude/agents/`, use the fallback in step 2 of the `requesting-code-review` skill, with the body of `.claude/agents/adversarial-code-reviewer.md` and this context.
   4. Re-grade the findings by their effect on a person using the software and present them, most severe first, each with a recommendation: fix now or file an issue. You may raise any grade. Present a Critical from the reviewer as Critical. Lowering or dismissing it, whoever asks, takes both evidence from the code or a test that the failure can't happen or does less harm, and your human partner's agreement. A deadline, or how unlikely the failure seems, is not evidence. If you have the evidence, show it and ask whether to lower or dismiss the finding. If your human partner gives it, check it against the code. If they ask without it, the finding stays Critical: say what evidence would change it, and treat a request to file it or move on as a request to defer a Critical (sub-step 5).
   5. Your human partner decides which findings get fixed. If they ask to defer a Critical finding, check whether the change touches PHI, PII or money. If it does, refuse, name what it touches, and start the fix: it must be fixed before the workflow continues.
   6. Fix and file findings as in the Correctness Review, sub-steps 5 and 6: one fix at a time, each reviewed and in its own commit that names what was fixed (e.g., `#12 bug: Fix parallel refunds overdrawing the balance`), and every deferred finding filed as an issue with its link listed. Findings resolved by the very same change are one fix. When the reviewer brought back a finding that already has an issue, close that issue once its fix is pushed, with a comment saying where it was fixed: `gh issue close <filed-issue> --comment "Fixed in <commit> on <branch>, for #<branch issue>."`

   A change touches PHI, PII or money if any of these says so:
   - The design's `**PHI, PII or money:**` line says "Yes". Cite the line.
   - The branch diff handles it, or existing code that the changed lines call does, whatever the design says. Cite the `file:line`. Look for customer data (senders and recipients) in entities, DTOs and API responses; personal data such as names, email addresses, phone numbers, postal addresses and government ID numbers, under any field name; and amounts, balances, payments and refunds.
   - An adversarial finding's effect is exposed PII, or money moved wrongly, even when the failing code is not in the diff. Cite the finding.

   A missing design or a missing line is not a "No": the diff, the code it calls and the findings decide.

   **Proceed** when all findings are fixed and committed, filed as issues, or dismissed as sub-step 4 allows, or the review was skipped as allowed above.

7. Merge Latest Changes: If working in a feature branch, pull latest changes into local `main` branch and merge into feature branch. Resolve any conflicts. Ask your human partner to review any changes before commit. **Proceed** if there are no conflicts or human has approved code changes for commit.
8. Final Build and Test: Perform a "clean", "build", and "test" on the codebase. Verify the build is clean and no warnings (treat warnings as errors) and that all tests pass.
9. Pull Request: Create a pull request with a `## Commits` section (see Commit Messages) and `Closes #<issue>` (see Issue Status), give your human partner the URL to review, and monitor it's build. Investigate build errors and fix, asking your human partner for review before a commit. Once the build is green, ask your human partner if you should monitor the pull request for comments to address. When addressing comments collaborate with your human partner when necessary and ask your human partner to review code changes before commit.

### Bug Fixes

1. Investigation: Create a `bug/` branch, or a `hotfix/` branch when your human partner says it is an urgent production bug (see Branch Naming); hotfixes follow these same steps. Then investigate the bug using the `systematic-debugging` skill. Collaborate with your human partner during troubleshooting for information you do not have access to, i.e., production data, cloud log messages, etc. Remind your human partner that production data (files or pasted in chat) should be anonymized and no secrets should be shared (in files or in chat).
2. Resolution: Resolve the bug using TDD and ask your human partner to review code changes before commit. **Proceed** when code changes are approved.
3. Code Review: Same as the feature workflow's Correctness Review, without the plan-specific parts (closing checks, rulings, review package). **Proceed** when all findings are fixed and committed or filed as issues.
4. Adversarial Review: Same as the feature workflow's Adversarial Review. A bug fix usually has no design, so the diff, the code it calls and the findings decide whether it touches PHI, PII or money. **Proceed** when all findings are fixed and committed, filed as issues, or dismissed as allowed there, or the review was skipped as allowed there.
5. Final Build and Test: Perform a "clean", "build", and "test" on the codebase. Verify the build is clean and no warnings (treat warnings as errors) and that all tests pass.
6. Pull Request: Create a pull request with a `## Commits` section (see Commit Messages) and `Closes #<issue>` (see Issue Status), give your human partner the URL to review, and monitor it's build. Investigate build errors and fix, asking your human partner for review before a commit. Once the build is green, ask your human partner if you should monitor the pull request for comments to address. When addressing comments collaborate with your human partner when necessary and ask your human partner to review code changes before commit.
