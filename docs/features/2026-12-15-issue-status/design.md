# Issue Status Design

**Issue:** #10 "The AI workflow moves each issue to In Progress, In Review and Done as work advances"
**Branch:** `feature/10-issue-status-workflow`

## Intent

Developers move each GitHub issue's built-in Status by hand today. Each status should change at the point where the work changes, so the issue list shows where each piece of work stands without anyone remembering to update it.

## Goals

- **In progress** when a branch with an issue number is first pushed: `feature/`, `bug/`, `hotfix/`, `spike/`, and `chore/` branches that have one. A branch with no issue number (e.g., `chore/bump-prettier`) changes no status.
- **In review** when a non-draft pull request is opened for that branch, or a draft pull request is marked ready for review. A draft pull request leaves the issue In progress.
- **Done** when that pull request merges into the default branch. GitHub already does this for a PR with `Closes #<issue>`. The automation sets Done only if GitHub has not, which also closes the issue.
- The changes happen for every branch and PR in the repository, whether the agent or a person created it.
- The agent pushes each new branch right after creating it, so In progress shows when design or investigation starts. It also puts `Closes #<issue>` in each PR description.
- If a status change fails, the failure is visible (a failed workflow run), and the agent reports it with the manual step when it sees it.

## Non-goals

- Draft, Backlog, Todo, Not planned and Duplicate transitions.
- Status changes when a PR closes without merging, is converted back to draft, or work is abandoned.
- GitHub Project board fields.
- PRs from forks, where the workflow token is read-only.
- Moving a status backwards or reopening a closed issue (e.g., a follow-up `chore/10-fix-typo` after #10 is Done). Do that by hand in the issue sidebar. (Designer's call.)
- A local merge with no PR (finishing-a-development-branch Option 1). The CLAUDE.md workflows always end in a PR. (Designer's call.)
- Running the script's tests in CI: the repository has no CI workflow yet.

## Anti-goals

- Status IDs written into any file: this kit is a template, and each copy of the repository has its own IDs.
- A status change that blocks or fails a pull request's merge.
- An issue marked Done for work that has not reached the default branch (e.g., a PR merged into another feature branch).

## Scope change from issue #10

The issue asked the agent to set each status, and it put work done outside the agent workflow out of scope. A spike showed that a GitHub Actions workflow can set issue Status with its built-in token. So the repository now does it for everyone, and the agent's part shrinks to pushing early and linking the issue. The human partner chose this. Issue #10 gets a comment recording the change.

## Constraints

- GitHub's issue Status is set through the GraphQL mutation `setIssueStatus(input: {issueId, statusId})`. Status IDs come from `repository.planningStatuses`, and the issue's node ID from `repository.issue(number:)`. The feature is in public preview.
- `setIssueStatus` closes or reopens the issue when the status calls for it (per its GraphQL schema description).
- A workflow's built-in `GITHUB_TOKEN` with `permissions: issues: write` can read and set issue Status. A spike on 2026-12-15 did this: it set #10 to In review and back to In progress. A local `gh` with the `repo` scope can do the same.
- The status names in GitHub are `In progress`, `In review` and `Done`, with only the first word capitalized.
- Scripts run in bash: on `ubuntu-latest` runners, and in Git Bash on Windows for local tests.

## Approaches

- **A. The agent sets each status with a script, following rules in CLAUDE.md and pointers in five skills.** This was approved first. It works only for agent-created branches and PRs, and it catches Done only while the agent is still monitoring the PR.
- **B. A GitHub Actions workflow sets each status on branch and PR events (chosen).** It's deterministic, covers everyone's work, and needs no extra secrets. It costs one rule: push a new branch right away, because In progress follows the first push, not local branch creation.
- **C. GitHub Projects built-in workflows.** These set a Project board's Status field, not the issue's own Status, which the issue rules out.

After the spike confirmed B's token works, the human partner chose B over A.

## Design

### Workflow: `.github/workflows/issue-status.yml`

- `permissions: issues: write, contents: read`. It checks out the repository to get the script.
- Triggers and results:

| Event                                                                                | Sets        |
| ------------------------------------------------------------------------------------ | ----------- |
| `create` with `ref_type: branch`                                                     | In progress |
| `pull_request` `opened` (non-draft) or `ready_for_review`, base = the default branch | In review   |
| `pull_request` `closed` with `merged: true` and base = the default branch            | Done        |

- The issue number comes from the branch name (the created branch, or the PR's head branch): `^(feature|bug|hotfix|spike|chore)/([0-9]+)-`. If the name doesn't match, the job ends successfully without changing anything.
- The status-change job is not a required check, so a failed run never blocks a merge. On failure, the run fails with the script's one-line error.

### Script: `.github/scripts/set-issue-status.sh <issue-number> "<status name>"`

- It lives in `.github/scripts/` because the workflow is now its only caller (the earlier design put it in `.claude/scripts/`, when the agent ran it).
- It runs against the current repository (`gh api graphql -F owner='{owner}' -F name='{repo}'`, with `GH_REPO` set in the workflow).
- It looks up the issue's node ID, its current status and the repository's planning statuses in one query, and matches the status by name, ignoring case.
- If the issue already has that status, it prints `#<n> is already <status>` and exits 0 without changing anything. This covers Done after GitHub has already set it.
- It moves statuses forward only: In progress, then In review, then Done. If the issue is already further along, or is `Not planned` or `Duplicate`, it prints `#<n> is already <current status>; not changed` and exits 0. Any other current status (none, Draft, Backlog, Todo) can move to any of the three. (Designer's call, as is limiting the In review row to PRs into the default branch, so a stacked PR into another feature branch doesn't count.)
- Otherwise it calls `setIssueStatus` and prints `Set #<n> to <status>`, using GitHub's spelling.
- On failure it prints one readable error to stderr and exits non-zero. The cases are: a missing or non-numeric issue number, a missing status name, a status name the repository doesn't have (list the ones it does have), an issue that doesn't exist, and a `gh` or API error (pass GitHub's message through).
- People can run it locally to fix a status by hand.

### CLAUDE.md

- **New Issue Status section** (after Commit Messages): the workflow sets In progress, In review and Done (the table above), for agent and human work alike. The agent:
  - pushes each new branch with an issue number right after creating it (`git push -u origin <branch>`), then checks that branch's issue-status run once (e.g., `gh run list --workflow issue-status.yml --branch <branch>`) and reports a failure as below (designer's call);
  - puts `Closes #<issue>` in each PR description for a branch with an issue;
  - when watching a PR's checks, reports a failed issue-status run in one line with the manual step (set Status in the issue sidebar, or run the script), then continues.
  - A failed Done run after merge is seen by whoever merged: GitHub emails the person who triggered a failed run.
- **Branch Naming:** after creating a branch with an issue number, push it right away (see Issue Status). A `chore/` slug with no issue must not start with a digit, so the workflow never reads it as an issue number (e.g., `chore/deps-bump-2026`, not `chore/2026-deps-bump`). The human partner chose this rule.
- **New Feature step 9 and Bug Fixes step 5:** the PR description has `Closes #<issue>` (see Issue Status).

### Skills

- `brainstorming`, `executing-plans`, `subagent-driven-development` (branch guard) and `using-git-worktrees` each get a one-line pointer where they create the branch: push a new branch with an issue number right away (see CLAUDE.md Issue Status). The human partner chose pointers in all four skills for the earlier design. They carry over, because pushing right away is now what keeps In progress on time.
- `finishing-a-development-branch` Option 2: the PR description has `Closes #<issue>` when the branch has an issue (see CLAUDE.md Issue Status).

### README.md

- The Project conventions line adds that a workflow keeps each issue's Status current (see Issue Status in CLAUDE.md).

### This branch

- #10 is already In progress (set by hand). This branch's PR has `Closes #10`. Opening it runs the new workflow from the PR's merge commit and should set #10 to In review, a live check of the In review path. Merging it should leave #10 Done. The `create` path is first exercised by the next branch pushed after the merge.

## Left to the builder

- How the workflow passes the event to the script (inline bash steps or a small wrapper), and how the branch-name parsing is tested.
- How the script is tested (e.g., a fake `gh` on `PATH`).
- Exact wording and placement of the CLAUDE.md, skill and README edits, and how much pressure-scenario testing the changed skills need. Decide these in the plan.
