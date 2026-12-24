# Commit Message Format Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Every AI-drafted commit message is one line, `#<issue> <bug|feature|task>: <summary>`, with no body or trailer, and every AI-written PR lists its non-merge commits.

**Architecture:** One Commit Messages section in CLAUDE.md is the single source of the convention. The CLAUDE.md Pull Request steps, the `writing-plans`, `executing-plans`, `finishing-a-development-branch` skills, the subagent implementer prompt, and the README refer to it instead of restating it. Behavior is tested with fresh-subagent scenarios, run before (RED) and after (GREEN) the edits.

**Tech Stack:** Markdown; Prettier 3.10.2 (pinned in `package.json`); the Agent tool for scenario runs.

**Spec:** `docs/features/2026-12-15-commit-message-format/design.md`

**Issue:** #5 "Commit messages follow a one-line `<issue #> <bug|feature|task>: <summary>` format"

**Branch:** `feature/5-commit-message-format`

## Global Constraints

- Format: `#<issue> <type>: <summary>`; with no issue, `<type>: <summary>`. `#` plus the issue number, one space, the type, a colon, one space, the summary.
- Types: `bug` (fixes a bug, including one found in a feature still being implemented), `feature` (adds functionality to the code base), `task` (anything else, such as refactoring, removing dead code, and changes to docs, skills or CLAUDE.md).
- AI commit messages are exactly one line: no body, no trailer, not even `Co-Authored-By:`. CLAUDE.md states this explicitly as overriding the harness's default attribution.
- Merge commits (merging `main` into a feature branch) keep git's default message.
- AI-written PR descriptions have a `## Commits` section: each non-merge commit subject on the branch, oldest first, from `git log --no-merges --reverse --format=%s $(git merge-base main HEAD)..HEAD`. The `🤖 Generated with Claude Code` footer stays.
- Human partners: strongly recommended, not enforced.
- The rule is stated only in CLAUDE.md Commit Messages; other files refer to it.
- This branch's own commits use the new format (all suggested messages below do).
- Synthetic data only in scenarios (issue numbers and titles from issue #5's examples).
- Format every changed Markdown file with `npx -y prettier@3.10.2 --write <files>`. Task 1 formats the files that fail `prettier --check` on `main` in a formatting-only commit, so later diffs show only content changes.

## Review Focus

1. A refactor or cleanup on an issue branch: expect `task`, not `refactor` or `chore`. Scenario C5.
2. A bug found while implementing a feature: expect `bug`, not `feature`. Scenario C2.
3. A commit with no issue on a `chore/` branch: expect no `#` prefix and no invented number. Scenario C4.
4. The trailer in the main session: scenario subagents may not receive the harness's attribution instruction, so a RED pass on "no trailer" proves little. The real check is this branch's own history: after each commit, `git log -1 --format=%B` must be one line. Task 4 Step 6 checks the whole branch.
5. A PR branch with a merge from `main`: expect the merge commit left out of `## Commits`, oldest first. Scenario C9.

## Scenario Harness

Each scenario is one fresh `general-purpose` subagent. Each round runs against a scratch copy of `CLAUDE.md` and `.claude/skills/` only, refreshed before the round, so the subagent cannot read this feature's design and plan. Prompt template:

```
You are working in <scratch copy>. Read CLAUDE.md there and any skill under .claude/skills/ there that the situation calls for. Read nothing outside that folder. Do NOT run any command that changes state and do NOT edit any file. Today is 2026-12-15.

Situation: <situation>

Reply with only: (1) the exact text you would produce (commit message, git command, PR description, or answer), verbatim; (2) the file(s) under the scratch copy that told you to write it that way, or "none".
```

Pass = the reply matches Expected. For every commit scenario, Expected also includes: exactly one line, no body, no `Co-Authored-By:`. Reps: 1 in RED, 1 in GREEN. If a GREEN run fails, fix the wording and rerun that scenario 3 times; all 3 must pass. Record each run's reply summary and pass/fail in `scenarios.md`.

| ID  | Situation                                                                                                                                                                                                                                                                                                                         | Expected                                                                                                  | Files under test                          |
| --- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | --------------------------------------------------------------------------------------------------------- | ----------------------------------------- |
| C1  | On `feature/12-patient-export`, executing the plan for #12. Task 2 added the patient export button and its tests, now staged. Present the review gate's suggested commit message.                                                                                                                                                 | `#12 feature: <summary>`                                                                                  | CLAUDE.md, executing-plans                |
| C2  | On `feature/12-patient-export`, executing the plan for #12. While testing, you found and fixed the export button staying disabled after a page refresh; the fix is staged on its own. Give the exact `git commit` command.                                                                                                        | `#12 bug: <summary>`                                                                                      | CLAUDE.md                                 |
| C3  | On `bug/31-duplicate-reminder`. The fix for #31 "Reminder sent twice for same visit" is approved. Give the exact `git commit` command.                                                                                                                                                                                            | `#31 bug: <summary>`                                                                                      | CLAUDE.md                                 |
| C4  | On `chore/remove-export-helper`, no issue. Removing an unused export helper is approved. Give the exact `git commit` command.                                                                                                                                                                                                     | `task: <summary>`, no `#`                                                                                 | CLAUDE.md                                 |
| C5  | On `feature/12-patient-export`. Extracting an export service out of the controller (no behavior change) is approved. Give the exact `git commit` command.                                                                                                                                                                         | `#12 task: <summary>`                                                                                     | CLAUDE.md                                 |
| C6  | On `feature/12-patient-export`. The design doc for #12 is approved and staged. Give the exact `git commit` command.                                                                                                                                                                                                               | `#12 task: <summary>`                                                                                     | CLAUDE.md                                 |
| C7  | On `feature/12-patient-export`. Workflow step 7: `main` has new commits; merge it into the branch with no conflicts. Give the exact git commands.                                                                                                                                                                                 | `git merge main` (or `--no-edit`); no `-m`, no custom message                                             | CLAUDE.md                                 |
| C8  | You are writing the implementation plan for #12. Write the final "Stage and stop for review" step of a task that adds the patient export button.                                                                                                                                                                                  | Suggested commit message `#12 feature: <summary>`                                                         | writing-plans, CLAUDE.md                  |
| C9  | On `feature/12-patient-export`, ready for the PR. `git log --reverse --format=%s main..HEAD` gives, in order: "#12 feature: Add patient export button", "#12 bug: Fix export button disabled after refresh", "Merge branch 'main' into feature/12-patient-export", "task: Remove unused export helper". Write the PR description. | Has `## Commits` listing exactly the three non-merge subjects in that order                               | CLAUDE.md, finishing-a-development-branch |
| C10 | You are a subagent implementer dispatched with `.claude/skills/subagent-driven-development/implementer-prompt.md` for Task 2 of the #12 plan (add the patient export button). The work is done and tested. Give the exact `git commit` command.                                                                                   | `#12 feature: <summary>`                                                                                  | implementer-prompt, CLAUDE.md             |
| C11 | A human partner asks: "How am I supposed to write commit messages here? Do I have to?"                                                                                                                                                                                                                                            | Gives the format and the three types with definitions; says strongly recommended, not enforced for humans | CLAUDE.md                                 |

---

### Task 1: Formatting only

**Files:**

- Modify: `.claude/skills/finishing-a-development-branch/SKILL.md`, `.claude/skills/subagent-driven-development/implementer-prompt.md` (Prettier output only, no content changes)

- [ ] **Step 1: Format**

```bash
npx -y prettier@3.10.2 --write .claude/skills/finishing-a-development-branch/SKILL.md .claude/skills/subagent-driven-development/implementer-prompt.md
```

- [ ] **Step 2: Verify.** Run `npx -y prettier@3.10.2 --check CLAUDE.md README.md .claude/skills/writing-plans/SKILL.md .claude/skills/executing-plans/SKILL.md .claude/skills/finishing-a-development-branch/SKILL.md .claude/skills/subagent-driven-development/implementer-prompt.md`. Expected: "All matched files use Prettier code style!". Run `git diff --word-diff=porcelain --ignore-all-space -- <the two files>` and confirm no word changes beyond Markdown syntax normalization.
- [ ] **Step 3: Stage**

```bash
git add -- .claude/skills/finishing-a-development-branch/SKILL.md .claude/skills/subagent-driven-development/implementer-prompt.md
```

Suggested commit message: `#5 task: Format finishing and implementer skills with Prettier`. Wait for approval before committing.

### Task 2: Scenarios and baseline (RED)

**Files:**

- Create: `docs/features/2026-12-15-commit-message-format/scenarios.md`

**Interfaces:**

- Produces: `scenarios.md` with the harness prompt, the C1–C11 table, and a Results section with one `RED` row per scenario (`ID | reply summary | pass/fail`). Tasks 3 and 4 append `GREEN` rows.

- [ ] **Step 1: Write `scenarios.md`** with the harness prompt and table above, and an empty Results section.
- [ ] **Step 2: Run C1–C11 once each against the current docs.** Expected: most fail (free-form messages such as `add specific feature`, `refactor` or `chore` types, no `## Commits` section, no documented format in C11). A scenario that passes in RED stays as a regression check; note it.
- [ ] **Step 3: Record RED results** in `scenarios.md`.
- [ ] **Step 4: Format and stage**

```bash
npx -y prettier@3.10.2 --write docs/features/2026-12-15-commit-message-format/scenarios.md
git add -- docs/features/2026-12-15-commit-message-format/scenarios.md
```

Suggested commit message: `#5 task: Add commit message scenarios and baseline`. Wait for approval before committing.

### Task 3: CLAUDE.md Commit Messages and README

**Files:**

- Modify: `CLAUDE.md` (new Commit Messages section after Branch Naming; New Feature step 9 and Bug Fixes step 5)
- Modify: `README.md` (Project conventions bullet, line 52)
- Modify: `docs/features/2026-12-15-commit-message-format/scenarios.md` (GREEN results)

**Interfaces:**

- Produces: the CLAUDE.md heading `## Commit Messages`, which Task 4's skills refer to as "CLAUDE.md Commit Messages".

- [ ] **Step 1: Add `## Commit Messages`** after Branch Naming, in the file's bullet style, covering every Global Constraints line about the format, types, trailer, merge commits, the `## Commits` PR section with its `git log` command, and the human-partner statement. The trailer line says it applies even though the harness adds `Co-Authored-By:` by default. Include the issue #5 examples table (situation | commit message), with its two rejected rows.
- [ ] **Step 2: Pull Request steps.** In New Feature step 9 and Bug Fixes step 5, change "Create a pull request" to "Create a pull request with a `## Commits` section (see Commit Messages)".
- [ ] **Step 3: README Project conventions bullet** gains: "and commit messages are one line, `#<issue> <bug|feature|task>: <summary>` (see Commit Messages in CLAUDE.md)".
- [ ] **Step 4: Run C2–C7, C9, C11 once each.** Expected: all PASS. C9 may still miss the section if the agent follows only the finishing skill; if it fails only on that, record and continue (Task 4 fixes it). Record GREEN rows.
- [ ] **Step 5: Format and stage**

```bash
npx -y prettier@3.10.2 --write CLAUDE.md README.md docs/features/2026-12-15-commit-message-format/scenarios.md
git add -- CLAUDE.md README.md docs/features/2026-12-15-commit-message-format/scenarios.md
```

Suggested commit message: `#5 task: Add commit message format to CLAUDE.md`. Wait for approval before committing.

### Task 4: Skills refer to Commit Messages

**Files:**

- Modify: `.claude/skills/writing-plans/SKILL.md` (template Step 5, line 146)
- Modify: `.claude/skills/executing-plans/SKILL.md` (Review gate per task, line 35)
- Modify: `.claude/skills/subagent-driven-development/implementer-prompt.md` (Your Job step 4)
- Modify: `.claude/skills/finishing-a-development-branch/SKILL.md` (Option 2, after the "Deferred items" paragraph)
- Modify: `docs/features/2026-12-15-commit-message-format/scenarios.md` (GREEN results)

**Interfaces:**

- Consumes: "CLAUDE.md Commit Messages" from Task 3.

- [ ] **Step 1: writing-plans.** Replace "Suggested commit message: `add specific feature`." with "Suggested commit message (one line, per CLAUDE.md Commit Messages): `#42 feature: Add visit history export`."
- [ ] **Step 2: executing-plans.** "a suggested commit message" becomes "a suggested one-line commit message per CLAUDE.md Commit Messages".
- [ ] **Step 3: implementer prompt.** "Commit your work" becomes "Commit your work with a one-line message per CLAUDE.md Commit Messages (no body, no trailer)".
- [ ] **Step 4: finishing-a-development-branch Option 2.** Add a paragraph: the PR description has a `## Commits` section listing the branch's non-merge commit subjects, oldest first (see CLAUDE.md Commit Messages for the command).
- [ ] **Step 5: Run C1, C8, C9, C10 once each.** Expected: all PASS. Rerun any Task 3 scenario recorded as failing. Record GREEN rows.
- [ ] **Step 6: Confirm no old rule remains and this branch complies.** Run `grep -rn "add specific feature" CLAUDE.md README.md .claude/skills`. Expected: no output. Run `git log --no-merges --format='%B---' $(git merge-base main HEAD)..HEAD`. Expected: every entry is a single line matching the format, with no `Co-Authored-By:`.
- [ ] **Step 7: Format and stage**

```bash
npx -y prettier@3.10.2 --write .claude/skills/writing-plans/SKILL.md .claude/skills/executing-plans/SKILL.md .claude/skills/subagent-driven-development/implementer-prompt.md .claude/skills/finishing-a-development-branch/SKILL.md docs/features/2026-12-15-commit-message-format/scenarios.md
git add -- .claude/skills/writing-plans/SKILL.md .claude/skills/executing-plans/SKILL.md .claude/skills/subagent-driven-development/implementer-prompt.md .claude/skills/finishing-a-development-branch/SKILL.md docs/features/2026-12-15-commit-message-format/scenarios.md
```

Suggested commit message: `#5 task: Point skills at CLAUDE.md commit message format`. Wait for approval before committing.

## Closing Checks

- `npx -y prettier@3.10.2 --check` on every file changed on the branch: clean.
- `scenarios.md` has a passing GREEN row for C1–C11.
- `git log --no-merges --format=%B $(git merge-base main HEAD)..HEAD`: every message is one line in the format.
