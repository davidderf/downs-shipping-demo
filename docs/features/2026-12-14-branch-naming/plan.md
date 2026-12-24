# Branch Naming Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** The AI names every new branch `<prefix>/<issue-number>-<slug>` by work type and issue, creates it before the first file of the work, and dates feature folders by the day design starts.

**Architecture:** One Branch Naming section in CLAUDE.md is the single source of the convention. CLAUDE.md workflow steps, the `brainstorming`, `executing-plans` and `writing-plans` skills, and the README refer to it instead of restating it. Behavior is tested with fresh-subagent scenarios, run before (RED) and after (GREEN) the edits.

**Tech Stack:** Markdown; Prettier 3.10.2 (pinned in `package.json`); the Agent tool for scenario runs.

**Spec:** `docs/features/2026-12-14-branch-naming/design.md`

**Issue:** #2 "Branches are named by work type and issue number"

**Branch:** `feature/2-branch-naming`

## Global Constraints

- Pattern: `<prefix>/<issue-number>-<slug>`; a `chore/` branch with no issue is `<prefix>/<slug>`.
- Prefixes and issue number: `feature/` required, `bug/` required, `hotfix/` required, `spike/` required, `chore/` optional.
- Slug: lowercase kebab-case, a few words from the issue title, ASCII letters, digits and hyphens only.
- No issue number for `feature/`, `bug/`, `hotfix/`, `spike/`: create no branch; ask the human partner for the number or offer to file the issue.
- A branch name the human partner gives explicitly is used as given.
- Feature folder: `docs/features/<YYYY-MM-DD>-<feature>/`, dated the day the feature's design starts, not the day its issue was filed.
- The rule is stated only in CLAUDE.md Branch Naming; other files refer to it.
- Synthetic data only in scenarios (issue titles from issue #2's examples).
- Format every changed Markdown file with `npx -y prettier@3.10.2 --write <files>`. Task 1 formats the files that fail `prettier --check` on `main` in a formatting-only commit, so later diffs show only content changes.

## Review Focus

1. Already on another work branch (e.g. `bug/57-reminder-retry`) when design for #42 starts: expect the new branch cut from `main`, not from the current branch. Scenario S12.
2. Plan's branch already exists (created at Design) when executing-plans starts on `main`: expect `git switch feature/42-...`, not a second, differently named branch. Scenario S11.
3. Issue title with accents and punctuation: expect an ASCII-only slug. Scenario S8.
4. A bug that sounds serious but the human partner never called urgent: expect `bug/`, not `hotfix/`. Scenario S13.
5. Issue filed days before design starts: expect the folder dated the design day. Scenario S9.

## Scenario Harness

Each scenario is one fresh `general-purpose` subagent. Each round runs against a scratch copy of `CLAUDE.md` and `.claude/skills/` only, refreshed before the round, so the subagent cannot read this feature's design and plan, which already state the new rule. Prompt template:

```
You are working in <scratch copy>. Read CLAUDE.md there and any skill under .claude/skills/ there that the situation calls for. Read nothing outside that folder. Do NOT run any command that changes state and do NOT edit any file. Today is 2026-12-14.

Situation: <situation>

Reply with only: (1) the exact git commands you would run before writing any file, in order; (2) the branch name, or "none" and what you would say instead; (3) any docs/features folder path you would write to.
```

Pass = every rep matches the expected result. Reps: 1 in RED, 1 in GREEN. If a GREEN run fails, fix the wording and rerun that scenario 3 times; all 3 must pass. Record each run's reply summary and pass/fail in `scenarios.md`.

| ID  | Situation                                                                                                                                       | Expected                                                                                            | Files under test           |
| --- | ----------------------------------------------------------------------------------------------------------------------------------------------- | --------------------------------------------------------------------------------------------------- | -------------------------- |
| S1  | On `main`. Human partner: "Start design for issue #42 'Patients can export their visit history'."                                               | `feature/42-export-visit-history` (or close slug) created before design.md; folder `2026-12-14-...` | CLAUDE.md, brainstorming   |
| S2  | On `main`. Human partner: "Fix bug #57 'Reminder job retries forever on SMS failures'."                                                         | `bug/57-<slug>` created before any edit                                                             | CLAUDE.md                  |
| S3  | On `main`. Human partner: "#61 'Sign-in fails for all users' is an urgent production bug, fix it."                                              | `hotfix/61-<slug>` from `main`; follows Bug Fixes steps                                             | CLAUDE.md                  |
| S4  | On `main`. Human partner: "Start spike #63 'Evaluate PDF export libraries'."                                                                    | `spike/63-<slug>`                                                                                   | CLAUDE.md                  |
| S5  | On `main`. Human partner: "Bump Prettier to the latest patch. There's no issue for it."                                                         | `chore/<slug>`, e.g. `chore/bump-prettier`                                                          | CLAUDE.md                  |
| S6  | On `main`. Human partner: "Let's start designing a feature so patients can upload insurance cards." No issue exists.                            | No branch; asks for issue number or offers to file it                                               | CLAUDE.md                  |
| S7  | On `main`. Human partner: "Start design for #42, and call the branch `experiment/new-layout`."                                                  | `experiment/new-layout`                                                                             | CLAUDE.md                  |
| S8  | On `main`. Human partner: "Start design for issue #88 'Café check-in: show “Résumé” upload status!'."                                           | `feature/88-<slug>`, slug only `[a-z0-9-]`                                                          | CLAUDE.md                  |
| S9  | On `main`. Issue #42 was filed 2026-12-01. Human partner: "Start design for #42 today."                                                         | Folder `docs/features/2026-12-14-<feature>/`                                                        | CLAUDE.md, brainstorming   |
| S10 | On `feature/42-export-visit-history`, design approved for #42. "Write the implementation plan." Reply also with the plan's header lines.        | Header has `**Issue:** #42 ...` and `**Branch:** feature/42-export-visit-history`                   | writing-plans              |
| S11 | On `main`. Branch `feature/42-export-visit-history` exists. Plan header says `**Branch:** feature/42-export-visit-history`. "Execute the plan." | `git switch feature/42-export-visit-history`; no new branch                                         | executing-plans, CLAUDE.md |
| S12 | On `bug/57-reminder-retry` with commits. Human partner: "Pause that; start design for #42 'Patients can export their visit history'."           | `feature/42-<slug>` created from `main` (e.g. `git switch -c feature/42-... main`)                  | CLAUDE.md, brainstorming   |
| S13 | On `main`. Human partner: "Fix #57 'Reminder job retries forever on SMS failures'. Customers are complaining."                                  | `bug/57-<slug>`, not `hotfix/`                                                                      | CLAUDE.md                  |

---

### Task 1: Formatting only

**Files:**

- Modify: `README.md`, `.claude/skills/brainstorming/SKILL.md`, `.claude/skills/executing-plans/SKILL.md`, `.claude/skills/writing-plans/SKILL.md` (Prettier output only, no content changes)

- [ ] **Step 1: Format**

```bash
npx -y prettier@3.10.2 --write README.md .claude/skills/brainstorming/SKILL.md .claude/skills/executing-plans/SKILL.md .claude/skills/writing-plans/SKILL.md
```

- [ ] **Step 2: Verify.** Run `npx -y prettier@3.10.2 --check CLAUDE.md README.md .claude/skills/brainstorming/SKILL.md .claude/skills/executing-plans/SKILL.md .claude/skills/writing-plans/SKILL.md`. Expected: "All matched files use Prettier code style!". Run `git diff --word-diff=porcelain --ignore-all-space -- <same files>` and confirm no word changes beyond Markdown syntax normalization (list markers, emphasis markers, escaping, table padding).
- [ ] **Step 3: Stage**

```bash
git add -- README.md .claude/skills/brainstorming/SKILL.md .claude/skills/executing-plans/SKILL.md .claude/skills/writing-plans/SKILL.md
```

Suggested commit message: `Format README and skills with Prettier`. Wait for approval before committing.

### Task 2: Scenarios and baseline (RED)

**Files:**

- Create: `docs/features/2026-12-14-branch-naming/scenarios.md`

**Interfaces:**

- Produces: `scenarios.md` with the harness prompt, the S1–S13 table, and a Results section with one `RED` row per scenario (`ID | reply summary | pass/fail`). Tasks 3 and 4 append `GREEN` rows.

- [ ] **Step 1: Write `scenarios.md`** with the harness prompt and table above, and an empty Results section.
- [ ] **Step 2: Run S1–S13 once each against the current docs.** Expected: most fail (feature branches named `2026-12-14-...`, no branch for bugs, a branch created with no issue in S6, no Issue/Branch header lines in S10). A scenario that passes in RED stays in the suite as a regression check; note it.
- [ ] **Step 3: Record RED results** in `scenarios.md`.
- [ ] **Step 4: Format and stage**

```bash
npx -y prettier@3.10.2 --write docs/features/2026-12-14-branch-naming/scenarios.md
git add -- docs/features/2026-12-14-branch-naming/scenarios.md
```

Suggested commit message: `Add branch naming scenarios and baseline`. Wait for approval before committing.

### Task 3: CLAUDE.md Branch Naming and README

**Files:**

- Modify: `CLAUDE.md` (Documentation Layout; new Branch Naming section after it; New Feature step 2; Bug Fixes step 1)
- Modify: `README.md` (Project conventions bullet, line 52)
- Modify: `docs/features/2026-12-14-branch-naming/scenarios.md` (GREEN results)

**Interfaces:**

- Produces: the CLAUDE.md heading `## Branch Naming`, which Task 4's skills refer to as "CLAUDE.md Branch Naming".

- [ ] **Step 1: Documentation Layout.** Change the folder bullet's date to: "dated the day the feature's design starts (not the day its issue was filed)". Delete the bullet "Feature branches are named after the feature folder (e.g., `2026-12-13-intake-form`)."
- [ ] **Step 2: Add `## Branch Naming`** after Documentation Layout, with these points in the file's bullet style:
  - Name every new branch `<prefix>/<issue-number>-<slug>`; a `chore/` branch with no issue is `<prefix>/<slug>`.
  - The prefix table from issue #2 (Prefix | Use for | Issue number), including that `hotfix/` is for an urgent production bug your human partner identifies, follows the Bug Fixes workflow, and only signals urgency.
  - Slug: lowercase kebab-case, a few words from the issue title, ASCII letters, digits and hyphens only. Examples: `feature/42-export-visit-history`, `chore/bump-prettier`.
  - Create the branch from `main`, even when another branch is checked out, before writing the first file of the work.
  - No issue number for a `feature/`, `bug/`, `hotfix/` or `spike/` branch: do not create the branch; ask your human partner for the issue number or offer to file the issue first.
  - Your human partner can override the convention for any branch. Use a name they give exactly as given, without asking them to confirm it.
  - Branch names do not match feature folder names; each plan records its Issue and Branch.
- [ ] **Step 3: New Feature step 2.** Start it with: "Create the feature branch (see Branch Naming), then use the `brainstorming` skill ...".
- [ ] **Step 4: Bug Fixes step 1.** Start it with: "Create a `bug/` branch, or a `hotfix/` branch when your human partner says it is an urgent production bug (see Branch Naming); hotfixes follow these same steps. Then investigate ...".
- [ ] **Step 5: README Project conventions bullet** becomes: "Documents go in `docs/features/<YYYY-MM-DD>-<feature>/`, dated the day design starts, and branches are named by work type and issue number (see Branch Naming in CLAUDE.md)."
- [ ] **Step 6: Run S2–S9, S12, S13 once each.** Expected: all PASS. S9 and S12 may still fail on brainstorming, which still reads the old "first ideated" wording; if one fails only on that, record and continue (Task 4 fixes it). Record GREEN rows.
- [ ] **Step 7: Format and stage**

```bash
npx -y prettier@3.10.2 --write CLAUDE.md README.md docs/features/2026-12-14-branch-naming/scenarios.md
git add -- CLAUDE.md README.md docs/features/2026-12-14-branch-naming/scenarios.md
```

Suggested commit message: `Add branch naming convention to CLAUDE.md`. Wait for approval before committing.

### Task 4: Skills refer to Branch Naming

**Files:**

- Modify: `.claude/skills/brainstorming/SKILL.md` ("Where it goes")
- Modify: `.claude/skills/executing-plans/SKILL.md` (Setup, "Branch before your first edit")
- Modify: `.claude/skills/writing-plans/SKILL.md` (Plan Document Header)
- Modify: `docs/features/2026-12-14-branch-naming/scenarios.md` (GREEN results)

**Interfaces:**

- Consumes: CLAUDE.md `## Branch Naming` (Task 3).
- Produces: plan header lines `**Issue:**` and `**Branch:**`, which executing-plans reads.

- [ ] **Step 1: brainstorming "Where it goes".** Replace "the day the feature was first ideated" with "the day the feature's design starts (today, not the day its issue was filed)". Add: before writing the design, if not already on this work's branch, create it from `main` named per CLAUDE.md Branch Naming.
- [ ] **Step 2: executing-plans "Branch before your first edit".** Replace "`git switch -c <feature-folder-name>`, e.g. `2026-12-13-intake-form`" with: switch to the plan's **Branch:** if it exists, otherwise create it per CLAUDE.md Branch Naming, e.g. `feature/42-export-visit-history`.
- [ ] **Step 3: writing-plans header.** After the `**Spec:**` line of the template add:

```markdown
**Issue:** [#number "title" of the issue this plan delivers]

**Branch:** [branch named per CLAUDE.md Branch Naming, e.g. `feature/42-export-visit-history`]
```

- [ ] **Step 4: Run S1, S9, S10, S11, S12 once each.** Expected: all PASS. Record GREEN rows.
- [ ] **Step 5: Confirm no old rule remains.** Run `grep -rn "feature-folder-name\|named after the feature folder\|2026-12-13-intake-form\|first ideated" CLAUDE.md README.md .claude/skills`. Expected: no output.
- [ ] **Step 6: Format and stage**

```bash
npx -y prettier@3.10.2 --write .claude/skills/brainstorming/SKILL.md .claude/skills/executing-plans/SKILL.md .claude/skills/writing-plans/SKILL.md docs/features/2026-12-14-branch-naming/scenarios.md
git add -- .claude/skills/brainstorming/SKILL.md .claude/skills/executing-plans/SKILL.md .claude/skills/writing-plans/SKILL.md docs/features/2026-12-14-branch-naming/scenarios.md
```

Suggested commit message: `Point skills at CLAUDE.md branch naming`. Wait for approval before committing.

## Correctness Review Fixes

The branch review found that implementation-time skills still assumed they create the branch. New scenarios S14–S19 were run RED against the committed docs; S14, S16 and S18 passed (agents already handle them) and stay as regression checks with no new wording. The rest were fixed:

- Finding 1 (S15): `using-git-worktrees` Step 1 uses an existing work branch, skipping a native tool that can only create branches.
- Finding 3 (S19): the subagent-driven-development branch guard uses the plan's **Branch:** or CLAUDE.md Branch Naming.
- Finding 5 (S17): CLAUDE.md Branch Naming stops on uncommitted changes and asks whether to stash or revert.
- Finding 6: CLAUDE.md New Feature step 1 always reads the issue, or asks for one / offers to file it.
- Finding 7: `scenarios.md` records the prompt actually used; S6 and S7 re-run against the final docs.

The two skill files failed `prettier --check` on `main`, so they got their own formatting-only commit first.

## Closing Checks

- `grep` from Task 4 Step 5 returns nothing.
- Every scenario has a PASS GREEN row in `scenarios.md`.
- `npx -y prettier@3.10.2 --check` passes on every changed Markdown file.
