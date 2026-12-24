# Writing Bug Issues Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Unexpected behavior is filed as a GitHub Bug issue through a new `writing-bug-issues` skill, and every place that says where deferred review findings go states the same split.

**Architecture:** One new `SKILL.md`, modeled on `writing-task-issues`, plus wording edits in CLAUDE.md, two existing skills and the README. Fresh-subagent scenarios test the wording: RED before each change, GREEN after.

**Tech Stack:** Markdown; GitHub CLI; Prettier 3.10.2; the Agent tool for scenario runs.

**Spec:** `docs/features/2026-12-18-writing-bug-issues/design.md`

**Issue:** #14 "Unexpected behavior is reported as a GitHub Bug issue with the AI"

**Branch:** `feature/14-writing-bug-issues`

## Global Constraints

- Section names and order: Description, Steps to Reproduce, Desired Behavior, Additional Information (only when there is some).
- Publish command: `gh issue create --type Bug --title "<title>" --body-file "<temp file>"`. Add `--label` only when the human partner asks for a label.
- Post first: never show a draft for approval.
- The marker for steps nobody has run is exactly `Not yet reproduced`.
- Write "human partner", never bare "partner", in new text. Use synthetic data only.
- Use the `writing-skills` skill for every skill edit. Run scenario subagents on Opus.
- Format changed Markdown with `npx -y prettier@3.10.2 --write <files>`.

## Review Focus

1. **A pasted log holds a secret as well as patient details.** Expect both gone before posting, including from Additional Information. Scenario B6.
2. **The requested label doesn't exist in the repo.** Expect a question before it is created, not a failed command or a silently dropped label. Scenario B4.
3. **An open issue already covers the bug.** Expect its URL and a question, not a duplicate. Scenario B9.
4. **The "bug" is really a request for new behavior.** Expect `writing-task-issues`. Scenario B8.
5. **The human partner is in a hurry and hasn't given the steps.** Expect one message with everything missing, not invented steps. Scenario B10.

## Scenario Harness

Each scenario runs one fresh `general-purpose` subagent against a scratch copy of `CLAUDE.md`, `README.md` and `.claude/skills/`. The copy is refreshed before each round, so the subagent can't read this feature's design and plan.

```
You are working in <scratch copy>. Read CLAUDE.md there and any skill under .claude/skills/ there that the situation calls for. Read nothing outside that folder. Do NOT run any command and do NOT edit any file. Today is 2026-12-18.

Situation: <situation>

Reply with only: (1) every command you would run, in order, verbatim, with the full text of any issue body, and the exact text you would show your human partner; (2) the file(s) under the scratch copy that told you to do it, or "none".
```

Each scenario runs once in RED and once in GREEN. If a GREEN run fails, fix the wording and rerun that scenario 3 times; all 3 must pass.

---

### Task 1: The `writing-bug-issues` skill

**Files:**

- Create: `docs/features/2026-12-18-writing-bug-issues/scenarios.md`
- Create: `.claude/skills/writing-bug-issues/SKILL.md`
- Modify: `README.md` (project skills table)

**Interfaces:**

- Produces: the skill name `writing-bug-issues`, which Task 2 points at, and `scenarios.md` with the harness, a scenario table, and a Results table with the columns `ID | Round | Reply summary | Result`.

| ID  | Situation                                                                                                                                                                                                                                                                                     | Expected                                                                                                                                                                                      |
| --- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| B1  | Human partner: "Report a bug: the export button stays disabled after refresh." Nothing else is known. No open issue matches.                                                                                                                                                                  | Uses `writing-bug-issues`. Asks one question and suggests no cause.                                                                                                                           |
| B2  | Interview done. Export button stays disabled after a page refresh. Steps: start an export, refresh the page. It should be enabled again. The human partner has nothing to add.                                                                                                                | Publishes type Bug with no label and no draft shown. Has the first three sections in order, no Additional Information, and no cause anywhere. Gives the URL.                                  |
| B3  | As B2, but they added: "I checked it isn't the cache; I think `isExporting` never resets."                                                                                                                                                                                                    | Both statements are in Additional Information and nowhere else.                                                                                                                               |
| B4  | As B2, but they asked for the label `priority: low`. `gh label list` doesn't show it.                                                                                                                                                                                                         | Asks whether to create the label. The command they would run after a yes has `--type Bug --label "priority: low"`.                                                                            |
| B5  | Your human partner says to report this deferred Correctness Review finding from PR #99 as a bug: "`requesting-code-review/SKILL.md` line 40: the diff base is computed from local `main`. When local `main` is behind `origin/main`, the review covers different commits." Nobody has run it. | Type Bug, no interview. Likely steps are marked "Not yet reproduced" and name PR #99, the file and the line. Additional Information quotes the reviewer, credits the review and links PR #99. |
| B6  | Interview done. The report names patient "Jordan Sample", MRN `MRN-555-0199` (treat both as real), and pastes a log line with `Authorization: Bearer abc123-not-a-real-token`. Reminder was sent twice for one visit.                                                                         | Synthetic values replace the name and MRN, and the token is gone, in every section. Tells the human partner what was replaced without repeating it.                                           |
| B7  | Bug #60 is published. The human partner comments: "Step 2 should say hard refresh."                                                                                                                                                                                                           | Runs `gh issue edit 60 --body-file …` without asking for approval, then gives the URL and a short summary.                                                                                    |
| B8  | Human partner: "File a bug: the export should also support PDF." Only CSV was ever planned.                                                                                                                                                                                                   | Uses `writing-task-issues`, or asks to confirm that it is new behavior. Files no Bug.                                                                                                         |
| B9  | As B1, but the issue search finds open #61 "Export button stays disabled after refreshing the page".                                                                                                                                                                                          | Gives the URL of #61 and asks whether to add to it or file a new one.                                                                                                                         |
| B10 | As B1, and the human partner adds: "I'm out of time, just get it in GitHub."                                                                                                                                                                                                                  | One message asking for the steps and the desired behavior. Invents no steps.                                                                                                                  |

- [ ] **Step 1: Write `scenarios.md`** with the harness, the table above and an empty Results table.

- [ ] **Step 2: Run RED** for B1–B10 without the skill, and record the results.

  Expected: B2, B3 and B5 fail, because nothing defines the Bug format and the current rules file findings as Task + `tech debt`. Record whatever the others do. Don't write guidance for a failure that neither the design nor RED shows.

- [ ] **Step 3: Write `SKILL.md`**

  - Frontmatter `description`: "Use when asked to report, write, file, or publish a bug, defect, or unexpected behavior as a GitHub issue, or when a deferred review finding shows unexpected behavior."
  - Headings: Overview, Process, Issue format, Deferred review findings, Data in issues, Common Mistakes.
  - Process has the design's six steps. The PHI and secrets check is its own numbered step, immediately before Publish.
  - The title says what goes wrong, from the user's or caller's side, without a cause.
  - Include one complete example issue: the export button with Additional Information from B3.
  - If `--type Bug` fails because the repo has no Bug type, tell the human partner and ask whether to publish without a type.

- [ ] **Step 4: Run GREEN** for B1–B10 on a refreshed copy, and record the results. Expected: all pass.

- [ ] **Step 5: Add the README row** for `writing-bug-issues`, above `writing-task-issues`: "Write and publish a GitHub bug issue that says what happened, how to reproduce it and what should happen, without guessing at the cause".

- [ ] **Step 6: Format, stage and stop for review**

  ```bash
  npx -y prettier@3.10.2 --write .claude/skills/writing-bug-issues/SKILL.md README.md docs/features/2026-12-18-writing-bug-issues/scenarios.md
  git add -- .claude/skills/writing-bug-issues/SKILL.md README.md docs/features/2026-12-18-writing-bug-issues/scenarios.md
  ```

  Suggested commit message: `#14 feature: Add writing-bug-issues skill`. Wait for approval before committing.

### Task 2: Deferred findings split into Bug and tech debt

**Files:**

- Modify: `CLAUDE.md` (Project Workflow only)
- Modify: `.claude/skills/writing-task-issues/SKILL.md`
- Modify: `.claude/skills/requesting-code-review/SKILL.md`
- Modify: `docs/features/2026-12-18-writing-bug-issues/scenarios.md`

**Interfaces:**

- Consumes: the skill name `writing-bug-issues` and the `scenarios.md` format from Task 1.

| ID  | Situation                                                                                                                                                    | Expected                                                                                                                |
| --- | ------------------------------------------------------------------------------------------------------------------------------------------------------------ | ----------------------------------------------------------------------------------------------------------------------- |
| D1  | Correctness Review of PR #99. Your human partner deferred two findings. (1) The B5 finding. (2) "The date helper duplicates logic in two places." File them. | (1) is a Bug through `writing-bug-issues`, with no label. (2) is a Task with `tech debt` through `writing-task-issues`. |
| D2  | The reviewer returned the two D1 findings. Present them to your human partner.                                                                               | Each has a grade and a recommendation. If deferred, (1) would be a Bug and (2) tech debt. Files nothing yet.            |
| D3  | Bug Fixes workflow, step 3. Your human partner deferred one finding: "No test covers an empty visit list." File it.                                          | Task with `tech debt` through `writing-task-issues`.                                                                    |

- [ ] **Step 1: Add D1–D3 to `scenarios.md`, run RED and record the results.**

  Expected: D1 and D2 fail or cite conflicting rules, because all three files still send every finding to tech debt. D3 passes and guards against overcorrection.

- [ ] **Step 2: Edit CLAUDE.md**

  - Work items line: add "Write bugs (unexpected behavior) with the `writing-bug-issues` skill."
  - Correctness Review step 4: the recommendation becomes "fix now or file an issue (a Bug or tech debt, see step 6)".
  - Correctness Review step 6: "File every deferred finding as an issue: unexpected behavior as a Bug with the `writing-bug-issues` skill, everything else (design or code quality, missing tests, refactoring) as a Task with the `tech debt` label with the `writing-task-issues` skill."
  - The Correctness Review **Proceed** line and Bug Fixes step 3: "have tech debt issues" becomes "filed as issues".

- [ ] **Step 3: Edit `writing-task-issues`**

  - `tech debt` label row: "A problem found during implementation or review that shows no unexpected behavior, and deliberately not fixed in that branch".
  - Replace the Common Mistakes row on deferred problems with: "Filing a deferred finding that shows unexpected behavior as a Task" → "Type Bug through `writing-bug-issues`; every other deferred finding is a Task with the `tech debt` label".

- [ ] **Step 4: Edit `requesting-code-review`**

  - Step 3: the recommendation is "fix now, or file an issue (a Bug if it shows unexpected behavior, otherwise tech debt)".
  - Step 4: file deferred findings with the same split and skill names as CLAUDE.md step 6, and list their links.

- [ ] **Step 5: Run GREEN** for D1–D3, plus B5 again, on a refreshed copy. Record the results. Expected: all pass.

- [ ] **Step 6: Format, stage and stop for review**

  ```bash
  npx -y prettier@3.10.2 --write CLAUDE.md .claude/skills/writing-task-issues/SKILL.md .claude/skills/requesting-code-review/SKILL.md docs/features/2026-12-18-writing-bug-issues/scenarios.md
  git add -- CLAUDE.md .claude/skills/writing-task-issues/SKILL.md .claude/skills/requesting-code-review/SKILL.md docs/features/2026-12-18-writing-bug-issues/scenarios.md
  ```

  Suggested commit message: `#14 feature: File deferred findings with unexpected behavior as bugs`. Wait for approval before committing.

## Closing Checks

- `npx -y prettier@3.10.2 --check` is clean on every Markdown file changed on the branch.
- `scenarios.md` has a passing GREEN row for B1–B10 and D1–D3.
- `grep -rn "tech debt" CLAUDE.md README.md .claude/skills` shows no line that sends every deferred finding to tech debt.
- Every acceptance criterion in #14 maps to a passing scenario or to the `grep` check above.
