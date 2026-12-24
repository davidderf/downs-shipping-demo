# Issue Status: Leave Pull Request Transitions to GitHub

- **Issue:** #40
- **Branch:** `feature/40-issue-status-pr-transitions`

## Intent

Today an issue's Status is set from two places: the `issue-status` workflow and GitHub's built-in automation for pull requests that link the issue with `Closes #<issue>`. Both react to the same PR events, and the workflow gets the conflicting-PR and retargeted-PR cases wrong. It also fails on PRs from forks, which then show a red check. Spike #19 found that GitHub already handles every PR transition. The workflow should set In progress when a branch is first pushed, and do nothing else. CLAUDE.md should say which part sets each status, so no one takes manual steps or chases failed runs that don't matter.

## Goals

- The workflow runs only on branch creation and sets In progress.
- Pull requests never start an `issue-status` run and never show an `issue-status` check, including PRs from forks.
- In review, the move back to In progress, and Done come from GitHub through `Closes #<issue>`.
- A push still never moves an issue back from In review or Done, and never reopens a closed issue.
- CLAUDE.md Issue Status says the workflow sets In progress on first push and GitHub sets every other status through `Closes #<issue>`. It says a PR without `Closes #<issue>` doesn't move the issue, and the fix is to add it to the PR description.

## Non-Goals

These come from the issue's Out of Scope list:

- A check that enforces `Closes #<issue>` in PR descriptions.
- Fallback transitions for PRs that don't link their issue.
- Projects v2 board automations.
- Running the bash tests in CI (#17).
- Issue trackers other than GitHub.

## Anti-Goals

- Any manual status step in the normal flow. The manual step for conflicting PRs goes away.
- A workflow that still triggers on PRs, even as a no-op, because it would still show a check.

## Approaches

1. **Trim in place (chosen).** Keep `status-for-event.sh`, cut it down to the `create` case, and keep its bash tests for the `create` cases. This is the smallest change, and branch-name matching stays tested outside the YAML.
2. **Inline the branch match in the workflow.** One fewer file, but the unit tests go and branch-name parsing moves into YAML, where it is harder to test and to keep out of `run`.
3. **Keep the `pull_request` trigger as a no-op.** Rejected: every PR would still show an `issue-status` check, which fails the goals.

The human partner approved approach 1.

## Design

- **`.github/workflows/issue-status.yml`**
  - Trigger: `create` only.
  - Remove the env values only PRs used: `EVENT_ACTION`, `IS_DRAFT`, `IS_MERGED`, `BASE_BRANCH`, `DEFAULT_BRANCH`.
  - `BRANCH` becomes `github.event.ref`.
  - Remove the concurrency group. A branch is created only once, and the group was keyed by branch, so it never kept apart two branches for the same issue. When two such branches are pushed together, both ask for In progress, and the forward-only rule in `set-issue-status.sh` makes that harmless.
  - Rewrite the header comment to cover only In progress on first push, and say that GitHub sets the other statuses.
- **`.github/scripts/status-for-event.sh`**
  - Keep only the `create` case. It still checks `REF_TYPE`, because `create` also fires for tags.
  - Update the usage and environment comments to match.
- **`.github/scripts/status-for-event.test.sh`**
  - Remove the PR cases and the `pr_event` helper.
  - Keep E1 to E5 and drop the PR-only variables from `create_event`.
- **`.github/scripts/set-issue-status.sh`**: unchanged. Its forward-only rule is what keeps a push from moving an issue back or reopening it.
- **CLAUDE.md Issue Status**
  - The table credits each status to its source:
    - In progress on first push: the workflow.
    - In review when a ready PR with `Closes #<issue>` is opened or a draft is marked ready: GitHub.
    - Back to In progress when the PR is converted to draft or closed unmerged: GitHub.
    - Done on merge: GitHub.
  - The forward-only rule is scoped to the workflow, because GitHub can move an issue back to In progress.
  - Add: a PR without `Closes #<issue>` doesn't move the issue, so add `Closes #<issue>` to the PR description.
  - Keep: push each new branch right away and check its run. A failed run gets a one-line report with the manual step, and the workflow continues.
  - Remove: the manual In review step for conflicting PRs and the line about failed Done runs after a merge.
- **Skills**: unchanged. The five skills that mention issue status only say to push and check the issue-status run, and point at CLAUDE.md Issue Status. That stays true.
- **`docs/features/2026-12-15-issue-status/`**: unchanged. CLAUDE.md allows feature docs to drift.

## Verification

- Bash tests: `bash .github/scripts/status-for-event.test.sh` and `bash .github/scripts/set-issue-status.test.sh` pass.
- Agent-behavior scenarios on the new CLAUDE.md wording, run the same way as `docs/features/2026-12-15-issue-status/scenarios.md`. They cover:
  - a failed In progress run
  - why an issue is still In progress while its PR is a draft
  - a PR missing `Closes #<issue>`
  - a PR opened while it has merge conflicts
- This feature's own PR is a live test. GitHub runs the workflow file from the PR's branch, so the PR must show no `issue-status` check. Merging it must set #40 to Done through `Closes #40`, with no workflow run.

## Left to the Builder

- The exact wording of the CLAUDE.md section and the workflow comments, within the rules above.
- The scenario situations and their expected replies.
