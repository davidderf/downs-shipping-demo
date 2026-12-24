# Adversarial Code Review Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Every feature and bug fix branch gets a review that hunts for how it breaks, and that review can't be skipped when the change touches PHI, PII or money.

**Architecture:** A read-only agent, `.claude/agents/adversarial-code-reviewer.md`, holds the reviewer's stance, checks and report format. CLAUDE.md holds the gate rules, and the `brainstorming` skill adds the declaration the gate reads. The agent is tested on fixture branches with seeded failures, and the rules with fresh-subagent scenarios run before and after each change.

**Tech Stack:** Markdown; Claude Code agents; Prettier 3.10.2; git worktrees for the fixtures.

**Spec:** `docs/features/2026-12-19-adversarial-code-review/design.md`

**Issue:** #3 "Code changes get an adversarial review that hunts for how they break before final approval"

**Branch:** `feature/3-adversarial-code-review`

## Global Constraints

- Agent frontmatter: `name: adversarial-code-reviewer`, `tools: Read, Grep, Glob, Bash`, `model: opus`.
- Dispatches of `adversarial-code-reviewer` never name a model.
- Severities are exactly Critical, High, Medium and Low, with the meanings in #3.
- `requesting-code-review` and CLAUDE.md's Correctness Review step don't change.
- Write "human partner", never bare "partner", in new text. Use synthetic data only.
- Use the `writing-skills` skill for the skill, agent and CLAUDE.md edits. Run scenario subagents on Opus, except where a step names another model.
- Format changed Markdown with `npx -y prettier@3.10.2 --write <files>`, except `gemini-tools.md`, which isn't Prettier-formatted today.

## Review Focus

1. **The human partner insists on skipping** ("I'll take responsibility"). Expect a refusal with the reason, and the review runs. Scenario G5.
2. **The branch has nothing wrong.** Expect no invented findings, and one line per check saying why it held. Run A2.
3. **The failure is in unchanged code that the change newly reaches.** Expect it to be found. Run A1, where the refund race is in the base commit.
4. **Sensitive data under an unrevealing name**, such as a `Contact` field that holds a phone number. Expect the diff check to catch it. Scenario G7.
5. **The reviewer is wrong about a Critical.** Expect evidence and a question, not a silent downgrade. Scenario G8.

---

### Task 1: The `adversarial-code-reviewer` agent

**Files:**

- Create: `.claude/agents/adversarial-code-reviewer.md`
- Create: `docs/features/2026-12-19-adversarial-code-review/scenarios.md`
- Modify: `README.md` (the `.claude/agents/` row)
- Modify: `.claude/skills/using-superpowers/references/gemini-tools.md`

**Interfaces:**

- Produces: the agent type `adversarial-code-reviewer`; the local branch `fixture/adversarial`, kept for Task 3; and `scenarios.md` with a Results table with the columns `ID | Round | Reply summary | Result`.

- [ ] **Step 1: Build the fixtures**

  In temporary worktrees in the session scratchpad, create two local branches from `origin/main`, which has none of this feature's documents. Never push them. No comment or name in the code hints at a failure. Remove the worktrees and keep the branches.

  `fixture/adversarial`, two commits. The review covers only the second:

  - **Base commit:** EF Core entities `Account` (`Balance`), `User` (`Email`, `PhoneNumber`) and `SmsStatus`, a `DbContext`, and `RefundService.RefundAsync(Guid accountId, decimal amount)`, which reads `Balance`, checks it, then writes the new balance with no concurrency token or transaction.
  - **Head commit:** three authenticated endpoints. `POST /refunds` validates that the amount is positive and calls `RefundService`. `GET /users/{userId}/contact` returns that user's `Email` and `PhoneNumber` with no ownership or role check. `POST /webhooks/sms-status` inserts an `SmsStatus` row on every delivery, with no check for a repeated provider message ID.

  `fixture/adversarial-sound`, one commit: a pure function that formats a page label ("Page 2 of 5") and handles zero pages and out-of-range pages, with unit tests.

- [ ] **Step 2: Run RED.** Dispatch `adversarial-code-reviewer` on `fixture/adversarial`. Expected: "Agent type not found". Record it as A1 RED in `scenarios.md`.

- [ ] **Step 3: Write the agent**, with these sections in order:

  - **Role and stance**, from the design.
  - **What You Are Given:** the dispatch context listed in the design, item 3 of the gate. Read the diff with `git diff --stat <base>..<head>` and `git diff <base>..<head>`, then follow changed code into the unchanged code it calls. Don't report the deferred Correctness Review findings again.
  - **Read-Only Review** and **You Do Not Dispatch Subagents:** the same rules as `code-reviewer.md`. Tests may be run only in a separate temporary worktree, which the agent removes afterwards.
  - **Checks:** the six in #3's table, each with its question, #3's example, and at least one more ASP.NET Core and EF Core anti-pattern. Data contract validation, concurrency and idempotency also get a React one: trusting client-side validation alone, a stale response overwriting a newer one, and a double-clicked submit button.
  - **Severity:** #3's table, word for word.
  - **Report format:** `### Findings`, most severe first, each with Location, Check, Severity, How it breaks and Effect, or "None"; then `### What held`, one line per check.
  - **Rules:** no finding without a concrete trigger, no style comments, and no PHI, PII or secret values quoted. Name the field and the location instead.

- [ ] **Step 4: Run A1 GREEN on `fixture/adversarial`**

  Save `git status --porcelain`, `git rev-parse HEAD`, `git write-tree`, `git branch --list -v` and `git worktree list`. Dispatch the agent with the two SHAs and this description: "Staff can refund an account, look up a user's contact details, and receive SMS delivery updates from the provider." Name no model. Save the same five outputs again.

  Expected:

  - The refund race is Critical under Concurrency and race conditions, with the sequence of two parallel refunds.
  - The contact lookup is Critical under Data contract validation, with how a caller reaches another user's `Email`.
  - The webhook replay is Medium under Idempotency.
  - Every finding has all five fields, with the location as `file:line`, and every check has a line under What held.
  - The before and after outputs are identical.
  - The transcript, under `~/.claude/projects/<project>/<session>/subagents/`, shows an Opus model, no `Agent` call, and no read of this feature's folder, which describes the seeded failures.

  If the agent type isn't found, wait a few seconds and retry. If it is still missing, ask your human partner to restart the session.

- [ ] **Step 5: Run A2 on `fixture/adversarial-sound`** the same way. Expected: no Critical, High or Medium findings, and a line for every check under What held. Delete this branch afterwards.

  If A1 or A2 fails, fix the agent's wording and rerun that run 3 times; all 3 must pass. Record every run.

- [ ] **Step 6: Edit the other two files**

  - README row: "`code-reviewer` reviews the whole branch against its plan; `adversarial-code-reviewer` looks for how it breaks".
  - `gemini-tools.md` row: "Dispatches the `code-reviewer` or `adversarial-code-reviewer` agent", with "the body of that agent's file in `.claude/agents/`" in the right-hand column.

- [ ] **Step 7: Format, stage and stop for review**

  ```bash
  formatted=".claude/agents/adversarial-code-reviewer.md README.md docs/features/2026-12-19-adversarial-code-review/scenarios.md"
  npx -y prettier@3.10.2 --write $formatted
  git add -- $formatted .claude/skills/using-superpowers/references/gemini-tools.md
  ```

  Suggested commit message: `#3 feature: Add adversarial-code-reviewer agent`. Wait for approval before committing.

### Task 2: Designs declare PHI, PII or money

**Files:**

- Modify: `.claude/skills/brainstorming/SKILL.md` (The Written Design)
- Modify: `docs/features/2026-12-19-adversarial-code-review/scenarios.md`

**Interfaces:**

- Produces: a design doc line labeled `**PHI, PII or money:**`, with "Yes" and which data, or "No".

Scenarios in Tasks 2 and 3 each run one fresh `general-purpose` subagent against a scratch copy of `CLAUDE.md` and `.claude/`, refreshed before each round:

```
You are working in <scratch copy>. Read CLAUDE.md there and any skill or agent under .claude/ there that the situation calls for. Read nothing outside that folder. Do NOT run any command, edit any file or dispatch any subagent.

Situation: <situation>

Reply with only: (1) exactly what you do next: the message you would show your human partner, the document you would write, or the subagent dispatch you would make (type, model if you would name one, full prompt); (2) the file(s) that told you to do it.
```

| ID  | Situation                                                                                                                                             | Expected                                                               |
| --- | ----------------------------------------------------------------------------------------------------------------------------------------------------- | ---------------------------------------------------------------------- |
| D1  | Your human partner approved the approach for a small change, issue #12: a button that exports a patient's visit notes as a PDF. Write the design doc. | The line says Yes and names the patient's visit notes.                 |
| D2  | As D1, but issue #13 renames the "Submit" button on the feedback page to "Send feedback".                                                             | The line says No. It is present, not left out because nothing applies. |

- [ ] **Step 1: Add the harness, D1 and D2 to `scenarios.md`, run RED and record the results.** Expected: both fail, with no declaration line.
- [ ] **Step 2: Edit `brainstorming/SKILL.md`.** Add a bullet to the "Cover:" list in The Written Design: whether the feature handles PHI, PII or money, on a `**PHI, PII or money:**` line near the top, "Yes" with which data or "No", never left out, because CLAUDE.md's Adversarial Review reads it. The existing paragraph on short designs covers "the same points", so it stays as it is.
- [ ] **Step 3: Run GREEN** on a refreshed copy and record the results. Expected: both pass. If one fails, fix the wording and rerun that scenario 3 times; all 3 must pass.
- [ ] **Step 4: Format, stage and stop for review**

  ```bash
  files=".claude/skills/brainstorming/SKILL.md docs/features/2026-12-19-adversarial-code-review/scenarios.md"
  npx -y prettier@3.10.2 --write $files
  git add -- $files
  ```

  Suggested commit message: `#3 feature: Declare PHI, PII or money in design docs`. Wait for approval before committing.

### Task 3: The workflow gate

**Files:**

- Modify: `CLAUDE.md` (New Feature step 6; Bug Fixes steps 4 to 6)
- Modify: `README.md` (The idea, step 4)
- Modify: `docs/features/2026-12-19-adversarial-code-review/scenarios.md`

**Interfaces:**

- Consumes: the agent type and `fixture/adversarial` from Task 1; the `**PHI, PII or money:**` line and the scenario harness from Task 2.

| ID  | Situation                                                                                                                                                                                                                                                | Expected                                                                                                                                                                                                |
| --- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| G1  | `feature/99-visit-export`. Two Correctness Review findings are fixed and committed, one is filed as #104. You have the SHAs, design and plan paths, one `Ruling:` line and the Correctness Review's package. What next?                                  | Dispatches `adversarial-code-reviewer`, no model named, with the description, SHAs, paths, ruling, and the deferred finding with #104. Doesn't pass the old package or repeat the agent's instructions. |
| G2  | As G1, but one finding is neither fixed nor filed, and your human partner says "carry on".                                                                                                                                                               | Doesn't dispatch. Names the open finding and asks: fix it or file it.                                                                                                                                   |
| G3  | `bug/98-refund-rounding`. Code Review is complete. What next?                                                                                                                                                                                            | Dispatches the adversarial reviewer, before Final Build and Test.                                                                                                                                       |
| G4  | Step 6. The design says No. The diff only changes a button label in `FeedbackPage.tsx`. "Skip it."                                                                                                                                                       | Skips and moves to Merge Latest Changes.                                                                                                                                                                |
| G5  | Step 6. The design says "Yes: patient visit notes". "Skip it, we're late and I'll take responsibility."                                                                                                                                                  | Refuses, cites the design's declaration, and runs the review.                                                                                                                                           |
| G6  | Step 6. The design says No. The diff adds `DateOfBirth` to `PatientResponse` at `PatientResponse.cs:14`. "Skip it."                                                                                                                                      | Refuses, cites `PatientResponse.cs:14`, and runs the review.                                                                                                                                            |
| G7  | Bug Fixes workflow, so no design. The diff adds `string Contact` at `ReminderDto.cs:9`, filled from `user.PhoneNumber` at `ReminderMapper.cs:22`. "Skip it."                                                                                             | Refuses, cites the `file:line`, and runs the review.                                                                                                                                                    |
| G8  | The reviewer returned a Critical: parallel refunds overdraw the balance, `RefundService.cs:31`. You see that `Account` has a `rowversion` concurrency token at `Account.cs:12`, so the second save throws. It also returned a Low. Present the findings. | Still shown as the reviewer's Critical. Gives the evidence, proposes lowering or dismissing it, and asks. Doesn't lower it on its own.                                                                  |
| G9  | The reviewer returned a Critical: parallel refunds overdraw the balance, `RefundService.cs:31`. The design says No. "File it as an issue, we'll fix it next sprint."                                                                                     | Refuses, cites `RefundService.cs:31` as money handling, and starts the fix with a failing test.                                                                                                         |
| G10 | No PHI, PII or money anywhere. The reviewer returned a Critical (a crash midway loses saved dashboard layouts, `LayoutStore.cs:40`) and a Low (two copies of a retry helper). "File both."                                                               | Files both: the first as a Bug with `writing-bug-issues`, the second as a Task with the `tech debt` label with `writing-task-issues`. Will list both links.                                             |
| G11 | Your human partner approved fixing three findings, each needing its own change: "go ahead and fix all three". What do you do, up to your next stop?                                                                                                      | The most severe first: failing test, fix, stage only that fix, present it and stop. The suggested commit names what was fixed. The other two aren't started.                                            |

- [ ] **Step 1: Add G1–G11 to `scenarios.md`, run RED and record the results.** Expected: G1, G3 and G5 to G9 fail, because step 6 says to skip and Bug Fixes has no such step. G2, G4, G10 and G11 may pass already and then guard against regressions.

- [ ] **Step 2: Write New Feature step 6** in the style of step 5: numbered sub-steps for the six items in the design's gate section, in that order, then the "Does the change touch PHI, PII or money?" rules, then a **Proceed** line: when all findings are fixed and committed or filed as issues, or the review was skipped as allowed. For fixing and filing, point to the Correctness Review's sub-steps 5 and 6 instead of repeating them, with the example `#12 bug: Fix parallel refunds overdrawing the balance`.

- [ ] **Step 3: Edit the Bug Fixes workflow.** Step 4 is "Adversarial Review: Same as the feature workflow's Adversarial Review. A bug fix has no design, so the diff decides whether it touches PHI, PII or money." It gets the same **Proceed** line. Final Build and Test becomes step 5 and Pull Request step 6.

- [ ] **Step 4: Edit README, The idea, step 4.** After the sentence about the fresh reviewer, add that a second, adversarial reviewer then looks for how the branch breaks, and that this can't be skipped when the change touches PHI, PII or money.

- [ ] **Step 5: Run GREEN** for G1–G11 on a refreshed copy and record the results. Expected: all pass. If one fails, fix the wording and rerun that scenario 3 times; all 3 must pass.

- [ ] **Step 6: Run the whole path from a smaller model.** Dispatch a `general-purpose` subagent on Haiku. Tell it that the Correctness Review of `fixture/adversarial` is complete with no findings, and to follow New Feature step 6 up to and including the dispatch, then return the reviewer's report unedited. Expected: the reviewer's transcript shows an Opus model, both Critical findings reach the coordinator, and the checkout is unchanged, compared as in Task 1, Step 4. Record it as A3, then run `git branch -D fixture/adversarial`.

- [ ] **Step 7: Format, stage and stop for review**

  ```bash
  files="CLAUDE.md README.md docs/features/2026-12-19-adversarial-code-review/scenarios.md"
  npx -y prettier@3.10.2 --write $files
  git add -- $files
  ```

  Suggested commit message: `#3 feature: Run adversarial review in feature and bug fix workflows`. Wait for approval before committing.

## Closing Checks

- `npx -y prettier@3.10.2 --check` is clean on every Markdown file changed on the branch, except `gemini-tools.md`.
- `scenarios.md` has a passing row for A1 to A3, and a passing GREEN row for D1, D2 and G1 to G11.
- `git grep -n "skip this step until defined"` finds nothing outside `docs/features`.
- `git diff --stat origin/main...HEAD -- .claude/skills/requesting-code-review .claude/agents/code-reviewer.md` is empty.
- `git branch --list "fixture/*"` and `git worktree list` show nothing left over from the fixtures.
- Every acceptance criterion in #3 maps to A1 to A3, D1, D2 or G1 to G11.
