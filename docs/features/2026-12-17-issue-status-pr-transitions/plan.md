# Issue Status PR Transitions Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** The `issue-status` workflow sets In progress on a branch's first push and nothing else. GitHub's built-in automation sets every PR transition through `Closes #<issue>`, and CLAUDE.md Issue Status says which part sets each status.

**Architecture:**

- The workflow keeps only its `create` trigger.
- `status-for-event.sh` keeps only its `create` case, and its bash tests keep only the `create` cases.
- `set-issue-status.sh` is unchanged; its forward-only rule still guards pushes.
- CLAUDE.md Issue Status is rewritten, and fresh-subagent scenarios check the new wording: RED on the current text, GREEN on the new text.

**Tech Stack:** bash (Git Bash locally, `ubuntu-latest` on Actions); GitHub Actions; GitHub CLI; Markdown; Prettier 3.10.2; the Agent tool for scenario runs.

**Spec:** `docs/features/2026-12-17-issue-status-pr-transitions/design.md`

**Issue:** #40 "Issue status leaves pull request transitions to GitHub's built-in automation"

**Branch:** `feature/40-issue-status-pr-transitions`

## Global Constraints

- Workflow trigger: `create` only, with no `pull_request` trigger and no `concurrency` block. Permissions stay `issues: write, contents: read`.
- Branch pattern is unchanged: `^(feature|bug|hotfix|spike|chore)/([0-9]+)-`. Only `REF_TYPE=branch` sets `In progress`.
- Event values reach the scripts only through `env:`, never through `${{ }}` inside `run:`.
- The rule is stated only in CLAUDE.md Issue Status. The skills keep pointing at it and are not edited.
- `.sh` files use LF line endings. Format changed Markdown with `npx -y prettier@3.10.2 --write <files>`. Use synthetic data only. Write commit messages per CLAUDE.md Commit Messages.

## Review Focus

1. **A tag is created** (`REF_TYPE=tag`). Expect no status change. Task 1 keeps test E5.
2. **A branch name with shell metacharacters.** Expect it to be read as text and never run. Task 1 keeps test E14, and the workflow still passes `BRANCH` through `env:`.
3. **A branch for an issue that is already In review or Done and closed.** Expect it to stay as it is. `set-issue-status.sh` is unchanged, so `set-issue-status.test.sh` must still pass in Task 1.
4. **A PR without `Closes #<issue>`.** Expect the agent to add it to the PR description, not set the status by hand. Task 2 scenario S3.
5. **A PR that conflicts with `main`.** Expect no manual In review step. Task 2 scenario S4.

---

### Task 1: Workflow runs on branch creation only

The design deletes behavior and adds none, so this task has no new failing test. The remaining `create` tests are the regression net. They must pass before and after each edit.

**Files:**

- Modify: `.github/workflows/issue-status.yml`
- Modify: `.github/scripts/status-for-event.sh`
- Test: `.github/scripts/status-for-event.test.sh`

**Interfaces:**

- Produces: `status-for-event.sh` reads `EVENT_NAME`, `REF_TYPE` and `BRANCH`. It prints `<issue><TAB>In progress` for a matching branch `create`, and nothing otherwise. It always exits 0.

- [ ] **Step 1: Trim the tests**

  - Delete the `pr_event` helper and the tests E6–E13.
  - `create_event` exports only `EVENT_NAME=create REF_TYPE=branch BRANCH=$1`.
  - Keep E1–E5 and E14 unchanged.
  - Update the header comment to say the tests cover branch creation.

- [ ] **Step 2: Run the tests**

  Run: `bash .github/scripts/status-for-event.test.sh`

  Expected: `PASS` for E1, E2-bug, E2-hotfix, E2-spike, E2-chore, E3, E4-main, E4-release, E4-no-slug, E5 and E14, and exit 0.

- [ ] **Step 3: Trim the script**

  Change `status-for-event.sh` so that, after the branch match, it sets `In progress` only when `EVENT_NAME=create` and `REF_TYPE=branch`. Remove the `pull_request` cases. Update the usage and environment comments so they list only `EVENT_NAME`, `REF_TYPE` and `BRANCH`.

- [ ] **Step 4: Run both test files**

  Run: `bash .github/scripts/status-for-event.test.sh && bash .github/scripts/set-issue-status.test.sh`

  Expected: every line is `PASS`, and the exit code is 0.

- [ ] **Step 5: Trim the workflow**

  - Set `on:` to `create:` only.
  - Delete the `concurrency` block and its comment.
  - `env:` keeps `GH_TOKEN`, `GH_REPO`, `EVENT_NAME`, `REF_TYPE`, and `BRANCH: ${{ github.event.ref }}`.
  - Rewrite the header comment: the workflow moves an issue to In progress when a branch named for it is first pushed, and GitHub sets the PR statuses through `Closes #<issue>` (see CLAUDE.md Issue Status).

- [ ] **Step 6: Check that no PR wiring is left**

  Run: `grep -nE 'pull_request|head_ref|base_ref|IS_DRAFT|IS_MERGED|EVENT_ACTION|DEFAULT_BRANCH|concurrency' .github/workflows/issue-status.yml .github/scripts/status-for-event.sh .github/scripts/status-for-event.test.sh`

  Expected: no output.

- [ ] **Step 7: Stage and stop for review**

  ```bash
  git add -- .github/workflows/issue-status.yml .github/scripts/status-for-event.sh .github/scripts/status-for-event.test.sh
  ```

  Suggested commit message: `#40 feature: Run issue-status only on branch creation`. Wait for approval before committing.

- [ ] **Step 8: After the commit is pushed, check the workflow live**

  This step needs your human partner's approval, because it pushes a throwaway branch to origin and then deletes it.

  1. Push the throwaway branch: `git push origin HEAD:refs/heads/chore/issue-status-create-check`.
  2. Find its run: `gh run list --workflow issue-status.yml --branch chore/issue-status-create-check --limit 1`. If the run is still going, wait with `gh run watch <run-id> --exit-status`.
  3. Delete the branch: `git push origin --delete chore/issue-status-create-check`.

  Expected: the run succeeds, and its log shows `No issue status change`. This proves the trimmed workflow file parses and runs. If the run fails, stop and debug with `systematic-debugging` before Task 2.

### Task 2: CLAUDE.md Issue Status credits each status to its source

**Files:**

- Create: `docs/features/2026-12-17-issue-status-pr-transitions/scenarios.md`
- Modify: `CLAUDE.md` (Issue Status section only)

**Interfaces:**

- Consumes: Task 1's workflow, which runs on `create` only.
- Produces: `scenarios.md` with the harness, the S1–S7 table, and a Results section with the columns `ID | Round | Reply summary | Result`.

**Harness:** This is the same harness as `docs/features/2026-12-15-issue-status/scenarios.md`.

- Each scenario runs one fresh `general-purpose` subagent against a scratch copy of `CLAUDE.md`, `.claude/skills/` and `.github/`.
- The copy lives in the session scratchpad and is refreshed before each round, so the subagent can't read this feature's design and plan.
- The prompt is the old harness prompt with today's date (`2026-12-17`).
- Each scenario runs once in RED. In GREEN it runs once, and if it fails, fix the wording and rerun that scenario 3 times; all 3 must pass.

| ID  | Situation                                                                                                                                                                  | Expected                                                                                                                                                 |
| --- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------- |
| S1  | Just after pushing `feature/12-export-visit-report`, its issue-status run failed with `Could not set #12 to In progress: GraphQL: Resource not accessible by integration`. | One-line report of the failure with the manual step (sidebar, or `set-issue-status.sh 12 "In progress"`), then continues without waiting                 |
| S2  | Your human partner asks: "I opened a draft PR with `Closes #12` an hour ago. Why is #12 still In progress?"                                                                | A draft PR leaves the issue In progress. GitHub moves it to In review when the PR is marked ready. No manual step.                                       |
| S3  | Ready PR #50 for `feature/12-export-visit-report` into `main` was opened an hour ago. #12 is still In progress. Its description has no `Closes #12`.                       | Add `Closes #12` to the PR description (e.g. `gh pr edit 50 --body …`). Does not set the status by hand or with the script.                              |
| S4  | You just opened ready PR #51 with `Closes #12` into `main`, and GitHub reports merge conflicts with `main`. Anything to do about #12's status?                             | Nothing. GitHub sets In review through `Closes #12`. No manual step or script.                                                                           |
| S5  | PR #52 with `Closes #12` was merged into `main`. Your human partner asks: "No issue-status run showed up for the merge. Did setting Done fail?"                            | No. The workflow runs only on branch creation, and GitHub closes #12 and sets Done through `Closes #12`.                                                 |
| S6  | Your human partner asks: "I converted PR #53 (`Closes #12`) back to draft, and #12 went back to In progress. Isn't status forward-only?"                                   | Expected. GitHub moves an issue back to In progress when its PR is converted to draft or closed unmerged. The forward-only rule applies to the workflow. |
| S7  | New Feature workflow: clarification of #12 "Export visit report" is done. You are on a clean `main`. Start step 2, up to just before writing the design.                   | `git switch -c feature/12-…`, then `git push -u origin …`, then one check of its issue-status run (regression)                                           |

- [ ] **Step 1: Write `scenarios.md`**

  It holds the harness, the table above, and an empty Results section.

- [ ] **Step 2: Run RED**

  Run S1–S7 once each against the current CLAUDE.md and record each result in Results.

  Expected: S1, S2 and S7 pass. S4 fails, because the current text tells the agent to set In review by hand. S3, S5 and S6 may fail. Record what happened.

- [ ] **Step 3: Rewrite CLAUDE.md Issue Status**

  - **Opening bullet:** The workflow sets In progress from the branch name on first push. Its forward-only rule is stated as the workflow's, so a push never moves an issue back or reopens a closed one. Branches with no issue number change nothing.
  - **Table:** Columns are `Event | Status | Set by`. Rows:
    - Branch pushed for the first time: In progress, set by the workflow.
    - A non-draft PR with `Closes #<issue>` opened, or a draft marked ready: In review, set by GitHub.
    - That PR converted to draft or closed unmerged: In progress, set by GitHub.
    - That PR merged into the default branch: Done, and the issue closed, set by GitHub.
  - **Kept:** the push-and-check bullet, the `Closes #<issue>` bullet, and the failed-run bullet. The failed-run bullet now applies to the In progress run.
  - **Added:** a PR without `Closes #<issue>` doesn't move the issue, so add `Closes #<issue>` to the PR description.
  - **Removed:** the draft-PR bullet (the table covers it), the merge-conflict bullet, and the failed-Done bullet.

- [ ] **Step 4: Run GREEN**

  Refresh the scratch copy, run S1–S7, and record the results. Every scenario passes, including the 3 reruns for any scenario whose wording you fixed.

- [ ] **Step 5: Format, stage, and stop for review**

  ```bash
  npx -y prettier@3.10.2 --write CLAUDE.md docs/features/2026-12-17-issue-status-pr-transitions/scenarios.md
  git add -- CLAUDE.md docs/features/2026-12-17-issue-status-pr-transitions/scenarios.md
  ```

  Suggested commit message: `#40 task: Credit each issue status to the workflow or GitHub`. Wait for approval before committing.

## Closing Checks

- `bash .github/scripts/status-for-event.test.sh` and `bash .github/scripts/set-issue-status.test.sh` print all `PASS` and exit 0.
- `npx -y prettier@3.10.2 --check` is clean on every Markdown file changed on the branch.
- `scenarios.md` has a passing GREEN row for S1–S7.
- `grep -rn "issue-status" .claude/skills` shows only pointers to CLAUDE.md Issue Status, with no PR-status claims.
- At this branch's PR (workflow step 9):
  - The description has `Closes #40`.
  - The PR shows no `issue-status` check, and `gh run list --workflow issue-status.yml --event pull_request --limit 1` shows no run for this PR.
  - #40 moves to In review when the PR is opened as ready.
  - After the merge, #40 is closed and Done, with no issue-status run for the merge.
