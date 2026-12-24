# Adversarial Code Review

- **Issue:** #3
- **Branch:** `feature/3-adversarial-code-review`
- **PHI, PII or money:** No. This changes agent instructions and workflow documents. Test fixtures use synthetic data only.

## Intent

The Correctness Review asks whether a change meets its design and works. It can miss failures that only show up under hostile input, concurrency, crashes or retries, and those are the ones that can't be undone: lost or corrupted data, exposed PHI or PII, and wrong money movement. A second reviewer reads the branch only to find how it breaks.

## Goals

- Every feature and bug fix branch gets an adversarial review after its Correctness Review (Code Review for bug fixes), unless the human partner skips it.
- The review can't be skipped when the change touches PHI, PII or money.
- A Critical finding on such a change is fixed before the workflow continues.

## Non-Goals

- Changing the Correctness Review.
- Running exploits, load tests or fault injection against a live system.
- Enforcing the gate with CI or hooks.

## Anti-Goals

- A gate the AI can get around by lowering a severity or overlooking a declaration.
- A reviewer that pads its report with style comments or repeats the Correctness Review.

## Constraints

- The agent can't talk to the human partner, so the gate rules belong to the AI running the workflow.
- An agent's `tools` list can't limit `Bash` to certain commands, so read-only is a rule in its prompt (decided in #11).
- A model named at dispatch overrides the agent's own, so the dispatch names none.

## Approaches

Issue #3 settled the structure: an agent for the reviewer, with the gate rules in CLAUDE.md. What was open was whose severity decides whether a Critical finding can be deferred.

1. **The AI's re-grade counts.** Simple, and matches the Correctness Review. But the AI could lower a Critical finding to High and make it deferrable.
2. **The reviewer's grade always counts.** Nothing gets around it, but a false positive blocks the branch.
3. **The reviewer's Critical stands unless evidence shows it is wrong and the human partner agrees to lower it (chosen).** The AI may raise any grade. Lowering or dismissing a Critical needs both, whoever asks. The cost is one more decision for the human partner when the reviewer is wrong, and they can't overrule a Critical on judgment alone.

## Design

### The agent: `.claude/agents/adversarial-code-reviewer.md`

- **Frontmatter:** `name`, a `description` of when to use it, `tools: Read, Grep, Glob, Bash` and `model: opus`, as in `code-reviewer`.
- **Stance:** assume the change breaks and find out how. Read it as an attacker or a hostile environment would: malformed input, concurrent callers, crashes midway, retries and replays. Follow changed code into the unchanged code it calls.
- **Checks:** order of operations, data contract validation, semantic uniqueness, concurrency and race conditions, partial failure and cleanup, and idempotency. Each has the question it asks and anti-pattern examples for ASP.NET Core with EF Core, and for React where the check applies. The six are the minimum: the reviewer also tries any other attack that fits the change, such as injection, cross-site scripting or PHI in logs, and reports it as "Other: <attack>".
- **Findings:** `file:line`, check, severity, how it breaks (the trigger and the sequence of events) and the effect (what is lost, corrupted, exposed or moved wrongly). Severities are Critical, High, Medium and Low, as defined in #3. A finding with no concrete trigger is not reported.
- **Report:** findings most severe first, then one line per check, and one for other attacks, saying what was examined and why it held, so an empty report still shows its work.
- **Rules:** read-only on the checkout, no subagents, and no PHI, PII or secret values quoted in the report.

### The gate: CLAUDE.md New Feature step 6

1. **Prerequisite.** Every Correctness Review finding is fixed and committed, or filed as an issue. Otherwise the review does not start.
2. **Skipping.** The review runs by default. When the human partner asks to skip it, the AI decides whether the change touches PHI, PII or money (below). If it does, the AI refuses, names the reason and runs the review. If not, it skips to Merge Latest Changes.
3. **Dispatch.** The AI dispatches `adversarial-code-reviewer` without naming a model. It passes a description of the change, the base SHA and the current head SHA, the design and plan paths and the recorded rulings when they exist, and the deferred Correctness Review findings with their issue links. The reviewer reports one of those again only if it grades it Critical, so deferring a finding in the Correctness Review doesn't get it past this gate. The head SHA includes the Correctness Review fixes, so any earlier review package is out of date and is not reused. A harness that can't load agents uses the fallback `requesting-code-review` already has for `code-reviewer`: a general-purpose subagent on the most capable model, named, with the agent file's body as its instructions.
4. **Presenting.** Findings are re-graded by effect and presented most severe first, each with a recommendation: fix now or file an issue. The reviewer's Critical stands unless evidence from the code or a test shows that the failure can't happen or does less harm, and the human partner agrees to lower or dismiss it. That holds whoever asks: the AI shows its evidence, and checks the human partner's against the code. A deadline, or how unlikely the failure seems, is not evidence. Otherwise relabelling a finding as High would get it past the gate.
5. **Deferring.** The human partner decides what gets fixed. If they ask to defer a Critical finding, the AI decides whether the change touches PHI, PII or money. If it does, the AI refuses, and the finding is fixed before the workflow continues.
6. **Fixing and filing.** Same as the Correctness Review: one fix at a time, failing test first, each staged, reviewed, committed and pushed before the next starts. Findings resolved by the very same change are one fix. Deferred findings are filed as a Bug or as tech debt, and their links are listed. When a finding that was already filed comes back as Critical, its issue is closed once the fix is pushed, with a comment saying where it was fixed. This is the one exception to CLAUDE.md's rule against setting Done by hand.

### Does the change touch PHI, PII or money?

Yes if any source says so:

- **The design** declares it. The reason given is the declaration.
- **The branch diff** handles it, or existing code that the changed lines call does: a one-line retry can make an unchanged refund run twice. The reason given is the `file:line`. The AI looks for patient data in entities, DTOs and API responses; personal data such as names, email addresses, phone numbers, postal addresses and government ID numbers; and amounts, balances, payments and refunds.
- **An adversarial finding** has exposed PHI or PII, or money moved wrongly, as its effect, even when the failing code is not in the diff. The reason given is the finding.

A bug fix, or a design written before this feature, has no declaration, so the other two decide. A missing declaration never counts as a "no".

### Bug Fixes workflow

A new step 4, Adversarial Review, follows Code Review and points to New Feature step 6 instead of repeating it. Final Build and Test becomes step 5 and Pull Request becomes step 6.

### Other files

- **`brainstorming/SKILL.md`:** the design doc, short or full, states whether the feature handles PHI, PII or money, and which data.
- **`using-superpowers/references/gemini-tools.md`:** the row for `code-reviewer` also covers the new agent, since Gemini can't load either.
- **README:** the workflow summary and the `.claude/agents/` row mention the adversarial review.

## Verification

- **The agent:** dispatch it on a local, never-pushed fixture branch seeded with the refund race, an endpoint that returns any user's email for a client-supplied `userId`, and a webhook handler that isn't idempotent. Each is reported with every finding field; the first two are Critical. The agent runs on Opus, and the working tree, index, HEAD and branches are unchanged.
- **The gate:** run scenarios with fresh subagents before and after the CLAUDE.md change, as in #11. They cover the prerequisite, both workflows, the skip outcomes (allowed, refused by the design, refused by the diff), lowering a Critical, deferring a Critical with and without PHI, PII or money, and fixing several findings.
- **The declaration:** a scenario that writes a short design doc includes it.

## Calls I Made

- The reviewer's Critical stands on every branch, not only those touching PHI, PII or money. One rule is simpler, and the human partner can still defer it where #3 allows.
- The PHI, PII or money check runs only when a skip or a Critical deferral is requested, because nothing else depends on it.
- There is no second adversarial pass after the fixes unless the human partner asks, as in the Correctness Review.

## Left to the Builder

The exact wording of the agent and the edited lines, and the choice of anti-pattern examples beyond those in #3.
