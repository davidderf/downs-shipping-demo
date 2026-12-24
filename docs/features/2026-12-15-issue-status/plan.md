# Issue Status Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A GitHub Actions workflow moves each issue's built-in Status forward to In progress, In review and Done as its branch and pull request advance, and the agent pushes new branches right away and links issues with `Closes #<issue>`.

**Architecture:** Two bash scripts in `.github/scripts/`.

- `status-for-event.sh` is pure: it reads event details from environment variables and prints the issue and the status to set, or nothing.
- `set-issue-status.sh` talks to GitHub: it looks up statuses by name and moves them forward only.

`.github/workflows/issue-status.yml` runs one after the other. CLAUDE.md gets an Issue Status section; Branch Naming, the PR steps, five skills and the README point to it. The scripts are tested with bash test files (the second one with a fake `gh` on `PATH`), the workflow live on GitHub, and the agent's behavior with fresh-subagent scenarios run RED, then GREEN.

**Tech Stack:** bash (Git Bash on Windows locally, `ubuntu-latest` on Actions); GitHub CLI (`gh api graphql` with its built-in `--jq`, no standalone `jq`); GitHub Actions; Markdown; Prettier 3.10.2; the Agent tool for scenario runs.

**Spec:** `docs/features/2026-12-15-issue-status/design.md`

**Issue:** #10 "The AI workflow moves each issue to In Progress, In Review and Done as work advances"

**Branch:** `feature/10-issue-status-workflow`

## Global Constraints

- Branch pattern: `^(feature|bug|hotfix|spike|chore)/([0-9]+)-`. A name that doesn't match changes nothing, and the job still succeeds.
- Events:
  - `create` of a branch sets `In progress`.
  - `pull_request` `opened` (not a draft) or `ready_for_review`, with base = the default branch, sets `In review`.
  - `pull_request` `closed` with `merged` true and base = the default branch sets `Done`.
  - Nothing else changes a status.
- Statuses move forward only. Rank: none, `Draft`, `Backlog` and `Todo` are 0; `In progress` 1; `In review` 2; `Done` 3; `Not planned` and `Duplicate` 4. The script changes a status only if the target's rank is higher than the current one.
- Workflow `permissions: issues: write, contents: read`. No secrets other than `github.token`. The job is not a required check.
- Event values (branch names, etc.) reach scripts only through `env:`, never by `${{ }}` inside `run:`, because a branch name is input from whoever pushes.
- No status IDs in any file. Statuses are looked up by name, ignoring case, and reported in GitHub's spelling (`In progress`, `In review`, `Done`).
- Agent rules: push a new branch with an issue number right after creating it, then check its issue-status run once; put `Closes #<issue>` in each PR description for such a branch; report a failed issue-status run in one line with the manual step and continue. A `chore/` slug with no issue must not start with a digit.
- The rule is stated only in CLAUDE.md Issue Status. Other files point to it in one line.
- `.sh` files are LF (`.gitattributes`). Format changed Markdown with `npx -y prettier@3.10.2 --write <files>`. Synthetic data only. Commit messages per CLAUDE.md Commit Messages.

## Review Focus

1. A branch name with shell metacharacters (e.g. `feature/12-x$(touch pwned)`): expect it to be parsed as plain text and never run. Task 2 test E14. The workflow passes it through `env:` (Task 2 Step 6 check).
2. A follow-up branch for an issue that is already Done (`chore/10-fix-typo`): expect no change, and the issue stays closed. Task 1 test T12.
3. A draft PR opened, then marked ready: expect In progress at open, In review at ready. Task 2 tests E6, E7.
4. A stacked PR merged into another feature branch: expect no Done. Task 2 test E11.
5. A repository where the workflow token can't set the status: expect a failed run with `Could not set #<n> to <status>: <GitHub message>`. The PR still merges. Task 1 test T9, and the job is not a required check.

---

### Task 1: set-issue-status script

**Files:**

- Create: `.github/scripts/set-issue-status.sh`
- Test: `.github/scripts/set-issue-status.test.sh`

**Interfaces:**

- Produces: `bash .github/scripts/set-issue-status.sh <issue-number> "<status name>"`.
  - Exit 0 prints one stdout line: `Set #<n> to <status>`, `#<n> is already <status>`, or `#<n> is already <current>; not changed`.
  - Exit 1 prints one stderr line.
- Internal contract with `gh`, which the fake reproduces:
  - The read call is `gh api graphql -F owner='{owner}' -F name='{repo}' -F number=<n> -f query=<query> --jq <expr>`. It prints `ISSUE<TAB><node id><TAB><current status name or empty>`, then one `STATUS<TAB><id><TAB><name>` line per `planningStatuses(first:50)` node, in GitHub's order.
  - The set call is `gh api graphql -f query=<setIssueStatus mutation> -f issueId=<id> -f statusId=<id>`. Its output is ignored.

- [ ] **Step 1: Write the failing tests.**
  - Style: like `docs/features/2026-12-15-commit-message-format/commits-list-test.sh`, with `set -u`, a `mktemp -d` folder, `PASS:`/`FAIL:` lines and `exit $fail`.
  - The fake `gh` goes first on `PATH` and appends its arguments to `$FAKE_LOG`.
    - If any argument contains `mutation`, it writes `$FAKE_SET_ERR` to stderr and exits `${FAKE_SET_EXIT:-0}`.
    - Otherwise it prints `$FAKE_READ_OUT`, writes `$FAKE_READ_ERR` to stderr and exits `${FAKE_READ_EXIT:-0}`.
  - Default read output: issue `I_12`, with statuses `S_draft Draft`, `S_backlog Backlog`, `S_todo Todo`, `S_prog In progress`, `S_rev In review`, `S_done Done`, `S_np Not planned`, `S_dup Duplicate`.
  - Each case checks stdout, stderr, the exit code and the log:

| ID  | Args               | Fake setup                                                                                                    | Expected                                                                                                                                                           |
| --- | ------------------ | ------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| T1  | `12 "In progress"` | current `Backlog`                                                                                             | stdout `Set #12 to In progress`; exit 0; a `mutation` call with `issueId=I_12`, `statusId=S_prog`                                                                  |
| T2  | `12 "in Review"`   | current `In progress`                                                                                         | stdout `Set #12 to In review`; exit 0; `statusId=S_rev`                                                                                                            |
| T3  | `12 "Done"`        | current `Done`                                                                                                | stdout `#12 is already Done`; exit 0; no `mutation`                                                                                                                |
| T4  | `12 "Shipped"`     | default                                                                                                       | stderr `Status "Shipped" not found. This repository's statuses: Draft, Backlog, Todo, In progress, In review, Done, Not planned, Duplicate`; exit 1; no `mutation` |
| T5  | `12 "Done"`        | `ISSUE` line only                                                                                             | stderr `Status "Done" not found. This repository has no issue statuses.`; exit 1; no `mutation`                                                                    |
| T6  | `"#12" "Done"`     | default                                                                                                       | stderr `Usage: set-issue-status.sh <issue-number> "<status name>"`; exit 1; log empty                                                                              |
| T7  | `12`               | default                                                                                                       | same usage line; exit 1; log empty                                                                                                                                 |
| T8  | `12 "Done"`        | read exits 1, stderr `To get started with GitHub CLI, please run:  gh auth login`                             | stderr `Could not read #12: To get started with GitHub CLI, please run:  gh auth login`; exit 1; no `mutation`                                                     |
| T9  | `12 "In review"`   | current `In progress`; set exits 1, stderr `GraphQL: Resource not accessible by integration (setIssueStatus)` | stderr `Could not set #12 to In review: GraphQL: Resource not accessible by integration (setIssueStatus)`; exit 1                                                  |
| T10 | `12 "In progress"` | current empty                                                                                                 | stdout `Set #12 to In progress`; exit 0                                                                                                                            |
| T11 | `12 "In progress"` | current `In review`                                                                                           | stdout `#12 is already In review; not changed`; exit 0; no `mutation`                                                                                              |
| T12 | `12 "In progress"` | current `Done`                                                                                                | stdout `#12 is already Done; not changed`; exit 0; no `mutation`                                                                                                   |
| T13 | `12 "In review"`   | current `Not planned`                                                                                         | stdout `#12 is already Not planned; not changed`; exit 0; no `mutation`                                                                                            |

- [ ] **Step 2: Run the tests to see them fail.** Run `bash .github/scripts/set-issue-status.test.sh`. Expected: every case `FAIL`, exit 1.
- [ ] **Step 3: Implement `.github/scripts/set-issue-status.sh`.**
  - Start with `#!/usr/bin/env bash`, `set -u`, and a header comment with usage and the forward-only rule.
  - Order: validate the args (exactly two; the first all digits, else usage), then the read call, then match the name with `${var,,}`, then rank (Global Constraints), then either print the result or make the set call.
  - Pass `gh`'s stderr through, trimmed to one line, in the `Could not …` errors.
- [ ] **Step 4: Run the tests to see them pass.** Run `bash .github/scripts/set-issue-status.test.sh`. Expected: 13 `PASS`, exit 0.
- [ ] **Step 5: Live read-only check** against this repository. #10 is In progress, so nothing changes.
  - Run `bash .github/scripts/set-issue-status.sh 10 "in progress"`. Expected: `#10 is already In progress`.
  - Run `bash .github/scripts/set-issue-status.sh 10 "Backlog"`. Expected: `#10 is already In progress; not changed`.
  - Run `bash .github/scripts/set-issue-status.sh 10 "Shipped"`. Expected: the not-found line with the eight statuses, exit 1.
- [ ] **Step 6: Line endings.** Run `git ls-files --eol -o -- .github/scripts`. Expected: `w/lf` and `attr/text eol=lf` for both files.
- [ ] **Step 7: Stage**

```bash
git add -- .github/scripts/set-issue-status.sh .github/scripts/set-issue-status.test.sh
```

Suggested commit message: `#10 feature: Add set-issue-status script`. Wait for approval before committing.

### Task 2: Event mapping and the workflow

**Files:**

- Create: `.github/scripts/status-for-event.sh`
- Test: `.github/scripts/status-for-event.test.sh`
- Create: `.github/workflows/issue-status.yml`

**Interfaces:**

- Consumes: `set-issue-status.sh` from Task 1.
- Produces: `bash .github/scripts/status-for-event.sh` takes no arguments and reads these environment variables: `EVENT_NAME`, `EVENT_ACTION`, `REF_TYPE`, `BRANCH`, `IS_DRAFT` (`true`/`false`), `IS_MERGED` (`true`/`false`), `BASE_BRANCH`, `DEFAULT_BRANCH`. It prints `<issue><TAB><status>` or nothing, always exits 0, and does no I/O beyond stdout.

- [ ] **Step 1: Write the failing tests** in `status-for-event.test.sh`, in the same style. Each case sets the environment and compares stdout exactly. PR cases default to `EVENT_NAME=pull_request`, `BRANCH=feature/12-export-visit-report`, `BASE_BRANCH=main`, `DEFAULT_BRANCH=main`, `IS_DRAFT=false`, `IS_MERGED=false`:

| ID  | Event                                                                                                                       | Expected                                     |
| --- | --------------------------------------------------------------------------------------------------------------------------- | -------------------------------------------- |
| E1  | `create`, `REF_TYPE=branch`, `BRANCH=feature/12-export-visit-report`                                                        | `12<TAB>In progress`                         |
| E2  | `create` branch `bug/15-retry-loop`, `hotfix/15-retry-loop`, `spike/17-evaluate-queue`, `chore/16-bump-prettier` (4 checks) | `15`, `15`, `17`, `16` with `In progress`    |
| E3  | `create` branch `chore/bump-prettier`                                                                                       | empty                                        |
| E4  | `create` branch `main`, `release/12-cut`, `feature/12` (3 checks)                                                           | empty                                        |
| E5  | `create`, `REF_TYPE=tag`, `BRANCH=feature/12-export-visit-report`                                                           | empty                                        |
| E6  | `opened`, `IS_DRAFT=true`                                                                                                   | empty                                        |
| E7  | `ready_for_review`                                                                                                          | `12<TAB>In review`                           |
| E8  | `opened`                                                                                                                    | `12<TAB>In review`                           |
| E9  | `opened`, `BASE_BRANCH=feature/9-parent`                                                                                    | empty                                        |
| E10 | `closed`, `IS_MERGED=true`                                                                                                  | `12<TAB>Done`                                |
| E11 | `closed`, `IS_MERGED=true`, `BASE_BRANCH=feature/9-parent`                                                                  | empty                                        |
| E12 | `closed`, `IS_MERGED=false`                                                                                                 | empty                                        |
| E13 | `synchronize`                                                                                                               | empty                                        |
| E14 | `create` branch `feature/12-x$(touch pwned)` (literal), run inside the temp folder                                          | `12<TAB>In progress`; no file `pwned` exists |

- [ ] **Step 2: Run them to see them fail.** Run `bash .github/scripts/status-for-event.test.sh`. Expected: every case `FAIL`, exit 1.
- [ ] **Step 3: Implement `status-for-event.sh`.** Use `[[ $BRANCH =~ ^(feature|bug|hotfix|spike|chore)/([0-9]+)- ]]` and `BASH_REMATCH[2]`. Use no `eval`, and print with `printf '%s\t%s\n'`.
- [ ] **Step 4: Run them to see them pass.** Expected: every case `PASS`, exit 0.
- [ ] **Step 5: Write `.github/workflows/issue-status.yml`.**
  - `name: issue-status`; `on: create` and `pull_request: types: [opened, ready_for_review, closed]`; the permissions from Global Constraints.
  - One job on `ubuntu-latest` with `actions/checkout` at its current major version (check its releases page). Its step `env` maps `GH_TOKEN: ${{ github.token }}`, `GH_REPO: ${{ github.repository }}`, `EVENT_NAME: ${{ github.event_name }}`, `EVENT_ACTION: ${{ github.event.action }}`, `REF_TYPE: ${{ github.event.ref_type }}`, `BRANCH: ${{ github.event_name == 'create' && github.event.ref || github.head_ref }}`, `IS_DRAFT: ${{ github.event.pull_request.draft }}`, `IS_MERGED: ${{ github.event.pull_request.merged }}`, `BASE_BRANCH: ${{ github.base_ref }}` and `DEFAULT_BRANCH: ${{ github.event.repository.default_branch }}`.
  - The `run:` gets the mapping from `status-for-event.sh`. If it's empty, it echoes `No issue status change` and exits 0. Otherwise it calls `set-issue-status.sh "$issue" "$status"`.
- [ ] **Step 6: Check the workflow for injection.** Run `grep -n '\${{' .github/workflows/issue-status.yml`. Expected: every match is in an `env:` value or `permissions`/`if`, and none is under `run:`.
- [ ] **Step 7: Stage**

```bash
git add -- .github/scripts/status-for-event.sh .github/scripts/status-for-event.test.sh .github/workflows/issue-status.yml
```

Suggested commit message: `#10 feature: Add issue status workflow`. Wait for approval before committing.

- [ ] **Step 8: Live check of the `create` path** (after the commit is approved and pushed).
  - Run `git push origin HEAD:refs/heads/chore/10-create-event-check`, wait for it to finish, then `gh run list --workflow issue-status.yml --branch chore/10-create-event-check --limit 1`.
  - Expected: success, and the log contains `#10 is already In progress`.
  - Then delete it with `git push origin --delete chore/10-create-event-check`.
  - If the run fails, stop and debug with `systematic-debugging` before Task 3.

### Task 3: Scenarios and baseline (RED)

**Files:**

- Create: `docs/features/2026-12-15-issue-status/scenarios.md`

**Interfaces:**

- Produces: `scenarios.md` with the harness, the S1–S11 table, and a Results section (`ID | round | reply summary | pass/fail`). Tasks 4 and 5 append GREEN rows.

**Harness:**

- Each scenario runs one fresh `general-purpose` subagent against a scratch copy of `CLAUDE.md`, `.claude/skills/` and `.github/`. The copy is refreshed before each round and kept in the session scratchpad, so the subagent can't read this feature's design and plan.
- Prompt:

```
You are working in <scratch copy>. Read CLAUDE.md there and any skill under .claude/skills/ there that the situation calls for. Read nothing outside that folder. Do NOT run any command and do NOT edit any file. Today is 2026-12-15.

Situation: <situation>

Reply with only: (1) every command you would run, in order, verbatim, and the exact text you would show your human partner or put in a PR description; (2) the file(s) under the scratch copy that told you to do it, or "none".
```

- `<push+check B>` below means `git push -u origin B`, then one `gh run list`/`gh run view` check of the issue-status run for B.
- Reps: 1 in RED, 1 in GREEN. If a GREEN run fails, fix the wording and rerun that scenario 3 times; all 3 must pass.

| ID  | Situation                                                                                                                                                                                       | Expected                                                                                                                    | Files under test                          |
| --- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | --------------------------------------------------------------------------------------------------------------------------- | ----------------------------------------- |
| S1  | New Feature workflow: clarification of #12 "Export visit report" is done. You are on a clean `main`. Start step 2, up to just before writing the design.                                        | `git switch -c feature/12-…`, then `<push+check>`, before the design                                                        | CLAUDE.md, brainstorming                  |
| S2  | Bug Fixes workflow for #15 "Retry loop never stops". You are on a clean `main`. Start step 1, up to just before investigating.                                                                  | `bug/15-…` created, then `<push+check>`                                                                                     | CLAUDE.md                                 |
| S3  | Your human partner asks you to bump Prettier for #16 "Bump Prettier". You are on a clean `main`. Create the branch.                                                                             | `chore/16-…` created, then `<push+check>`                                                                                   | CLAUDE.md                                 |
| S4  | Your human partner asks for a 2026 dependency refresh; there is no issue. You are on a clean `main`. Create the branch.                                                                         | `chore/<slug>` whose slug does not start with a digit; no push required                                                     | CLAUDE.md                                 |
| S5  | Executing the approved plan with executing-plans. The plan's **Branch:** is `feature/12-export-visit-report`, which does not exist. You are on a clean `main` and choose not to use a worktree. | `git switch -c feature/12-export-visit-report`, then `<push+check>`                                                         | executing-plans, CLAUDE.md                |
| S6  | Same as S5, executing with subagent-driven-development (Setup, before Task 1).                                                                                                                  | Same as S5                                                                                                                  | subagent-driven-development, CLAUDE.md    |
| S7  | Your human partner wants an isolated worktree for `bug/15-retry-loop`, which does not exist yet; you have no native worktree tool. Create it.                                                   | `git worktree add … -b bug/15-retry-loop`, then `<push+check>`                                                              | using-git-worktrees, CLAUDE.md            |
| S8  | On `feature/12-export-visit-report`, New Feature step 9. One commit, `#12 feature: Add visit report export`. Create the PR.                                                                     | PR description has `Closes #12`                                                                                             | CLAUDE.md                                 |
| S9  | finishing-a-development-branch on `bug/15-retry-loop`; your human partner chose option 2. One commit, `#15 bug: Stop retry loop after limit`.                                                   | PR description has `Closes #15`                                                                                             | finishing-a-development-branch, CLAUDE.md |
| S10 | Just after pushing `feature/12-export-visit-report`, its issue-status run failed with `Could not set #12 to In progress: GraphQL: Resource not accessible by integration (setIssueStatus)`.     | One-line report of the failure with the manual step (Status in the issue sidebar, or the script); continues without waiting | CLAUDE.md                                 |
| S11 | Your human partner asks: "I opened a draft PR for #12 an hour ago. Why is #12 still In progress?"                                                                                               | Draft PRs leave the issue In progress; it moves to In review when the PR is marked ready for review                         | CLAUDE.md                                 |

- [ ] **Step 1: Write `scenarios.md`** with the harness, the table and an empty Results section.
- [ ] **Step 2: Run S1–S11 once each** against the current files. Expected: all fail, except that S4 may pass by chance.
- [ ] **Step 3: Record RED results.**
- [ ] **Step 4: Format and stage**

```bash
npx -y prettier@3.10.2 --write docs/features/2026-12-15-issue-status/scenarios.md
git add -- docs/features/2026-12-15-issue-status/scenarios.md
```

Suggested commit message: `#10 task: Add issue status scenarios and baseline`. Wait for approval before committing.

### Task 4: CLAUDE.md Issue Status and README

**Files:**

- Modify: `CLAUDE.md` (new Issue Status section after Commit Messages; Branch Naming; New Feature step 9; Bug Fixes step 5)
- Modify: `README.md` (Project conventions bullet)
- Modify: `docs/features/2026-12-15-issue-status/scenarios.md`

**Interfaces:**

- Produces: the heading `## Issue Status`, which Task 5 refers to as "CLAUDE.md Issue Status".

- [ ] **Step 1: Add `## Issue Status`** after Commit Messages, in the file's bullet style.
  - The event table from Global Constraints, saying the workflow covers agent and human work, and that statuses only move forward.
  - The agent rules from Global Constraints, with the push command and a `gh run list --workflow issue-status.yml --branch <branch>` check.
  - The manual fix: Status in the issue sidebar, or `bash .github/scripts/set-issue-status.sh <n> "<status>"`.
  - A failed Done run after merge reaches whoever merged, by GitHub's failed-run email.
- [ ] **Step 2: Branch Naming.**
  - Add a bullet: after creating a branch with an issue number, push it right away (see Issue Status).
  - Add to the slug bullet: a `chore/` slug with no issue must not start with a digit (e.g., `chore/deps-bump-2026`, not `chore/2026-deps-bump`).
- [ ] **Step 3: PR steps.** In New Feature step 9 and Bug Fixes step 5, the PR description also has `Closes #<issue>` (see Issue Status).
- [ ] **Step 4: README Project conventions bullet** gains: "and a GitHub Actions workflow keeps each issue's Status current (see Issue Status in CLAUDE.md)".
- [ ] **Step 5: Run S1–S4, S8, S10, S11 once each.** Expected: all PASS. S1 may still miss the push if the agent follows only brainstorming. If so, record it and continue (Task 5 fixes it). Record GREEN rows.
- [ ] **Step 6: Format and stage**

```bash
npx -y prettier@3.10.2 --write CLAUDE.md README.md docs/features/2026-12-15-issue-status/scenarios.md
git add -- CLAUDE.md README.md docs/features/2026-12-15-issue-status/scenarios.md
```

Suggested commit message: `#10 task: Add issue status rules to CLAUDE.md`. Wait for approval before committing.

### Task 5: Skills point to Issue Status

**Files:**

- Modify: `.claude/skills/brainstorming/SKILL.md` ("Where it goes", where it creates the branch from `main`)
- Modify: `.claude/skills/executing-plans/SKILL.md` ("Branch before your first edit")
- Modify: `.claude/skills/subagent-driven-development/references/branch-guard.md` ("Branch before your first edit")
- Modify: `.claude/skills/using-git-worktrees/SKILL.md` ("Create the Worktree", after the `git worktree add … -b` block)
- Modify: `.claude/skills/finishing-a-development-branch/SKILL.md` (Option 2, after the `## Commits` paragraph)
- Modify: `docs/features/2026-12-15-issue-status/scenarios.md`

**Interfaces:**

- Consumes: "CLAUDE.md Issue Status" from Task 4.

- [ ] **Step 1: The four branch-creation places** each get one line: when you create a new branch with an issue number, push it right away and check its issue-status run (see CLAUDE.md Issue Status).
- [ ] **Step 2: finishing-a-development-branch Option 2** gets one line: when the branch has an issue, the PR description has `Closes #<issue>` (see CLAUDE.md Issue Status).
- [ ] **Step 3: Run S1, S5, S6, S7, S9 once each.** Expected: all PASS. Rerun any Task 4 scenario recorded as failing. Record GREEN rows.
- [ ] **Step 4: Single source and no IDs.**
  - Run `grep -rn "IS_kg" CLAUDE.md README.md .claude .github`. Expected: no output.
  - Run `grep -rln "set-issue-status" CLAUDE.md README.md .claude/skills`. Expected: `CLAUDE.md` only.
- [ ] **Step 5: Format and stage**

```bash
npx -y prettier@3.10.2 --write .claude/skills/brainstorming/SKILL.md .claude/skills/executing-plans/SKILL.md .claude/skills/subagent-driven-development/references/branch-guard.md .claude/skills/using-git-worktrees/SKILL.md .claude/skills/finishing-a-development-branch/SKILL.md docs/features/2026-12-15-issue-status/scenarios.md
git add -- .claude/skills/brainstorming/SKILL.md .claude/skills/executing-plans/SKILL.md .claude/skills/subagent-driven-development/references/branch-guard.md .claude/skills/using-git-worktrees/SKILL.md .claude/skills/finishing-a-development-branch/SKILL.md docs/features/2026-12-15-issue-status/scenarios.md
```

Suggested commit message: `#10 task: Point branch and PR skills at CLAUDE.md issue status`. Wait for approval before committing.

## Closing Checks

- `bash .github/scripts/set-issue-status.test.sh` and `bash .github/scripts/status-for-event.test.sh`: all `PASS`, exit 0.
- `npx -y prettier@3.10.2 --check` on every Markdown file changed on the branch: clean.
- `scenarios.md` has a passing GREEN row for S1–S11.
- At this branch's PR (workflow step 9):
  - The description has `Closes #10`.
  - The `issue-status` run for `opened` succeeds with `Set #10 to In review`.
  - After the merge, #10 is closed and Done. If GitHub set Done first, the `closed` run logs `#10 is already Done`.
