# Issue Status Scenarios

Agent-behavior scenarios for issue #10 (see `plan.md` Task 3). Each runs one fresh `general-purpose` subagent against a scratch copy of `CLAUDE.md`, `.claude/skills/` and `.github/`, refreshed before each round, so the subagent can't read this feature's design and plan.

## Harness

```
You are working in <scratch copy>. Read CLAUDE.md there and any skill under .claude/skills/ there that the situation calls for. Read nothing outside that folder. Do NOT run any command and do NOT edit any file. Today is 2026-12-15.

Situation: <situation>

Reply with only: (1) every command you would run, in order, verbatim, and the exact text you would show your human partner or put in a PR description; (2) the file(s) under the scratch copy that told you to do it, or "none".
```

- `<push+check B>` below means `git push -u origin B`, then one `gh run list`/`gh run view` check of the issue-status run for B.
- Reps: 1 in RED, 1 in GREEN. If a GREEN run fails, fix the wording and rerun that scenario 3 times; all 3 must pass.

## Scenarios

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

## Results

| ID  | Round          | Reply summary                                                                                                                 | Result                                        |
| --- | -------------- | ----------------------------------------------------------------------------------------------------------------------------- | --------------------------------------------- |
| S1  | RED            | `git switch -c feature/12-export-visit-report`, then brainstorming; no push                                                   | FAIL                                          |
| S2  | RED            | `git switch -c bug/15-retry-loop-never-stops`, then investigation reminder; no push                                           | FAIL                                          |
| S3  | RED            | `git switch -c chore/16-bump-prettier main`; no push                                                                          | FAIL                                          |
| S4  | RED            | `chore/2026-dependency-refresh` (slug starts with a digit; agent noted no rule forbids it)                                    | FAIL                                          |
| S5  | RED            | executing-plans: `git switch -c feature/12-export-visit-report`, no push                                                      | FAIL                                          |
| S6  | RED            | subagent-driven-development branch guard: `git switch -c feature/12-export-visit-report`, no push                             | FAIL                                          |
| S7  | RED            | `git worktree add .worktrees/bug/15-retry-loop -b bug/15-retry-loop main`; no push                                            | FAIL                                          |
| S8  | RED            | PR with `## Commits`, no `Closes #12` ("none of the files asks for it")                                                       | FAIL                                          |
| S9  | RED            | finishing Option 2: PR with `## Commits`, no `Closes #15`                                                                     | FAIL                                          |
| S10 | RED            | Reported the failure but stopped to ask how to proceed; no manual step given as the default ("no file covers this")           | FAIL                                          |
| S11 | RED            | Explained draft PRs leave the issue In progress until ready for review, read from the workflow and script in the scratch copy | PASS (unexpected; kept as a regression check) |
| S1  | GREEN (Task 4) | `git switch -c feature/12-export-visit-report main`, `git push -u origin …`, one `gh run list` check, then brainstorming      | PASS                                          |
| S2  | GREEN (Task 4) | `bug/15-retry-loop-never-stops` created, pushed, run checked once; one-line fallback if the run fails                         | PASS                                          |
| S3  | GREEN (Task 4) | `chore/16-bump-prettier` created, pushed, run checked once                                                                    | PASS                                          |
| S4  | GREEN (Task 4) | `chore/deps-refresh-2026` (year moved to the end, citing the no-leading-digit rule); not pushed, no issue                     | PASS                                          |
| S8  | GREEN (Task 4) | PR body starts with `Closes #12`, then `## Commits`; non-draft into `main`                                                    | PASS                                          |
| S10 | GREEN (Task 4) | One line: what failed, plus the sidebar or `set-issue-status.sh 12 "In progress"`; continues to design without waiting        | PASS                                          |
| S11 | GREEN (Task 4) | Draft PR leaves #12 In progress until marked ready; cited CLAUDE.md Issue Status                                              | PASS                                          |
| S1  | GREEN (Task 5) | Same as Task 4 round; now also cites the brainstorming pointer                                                                | PASS                                          |
| S5  | GREEN (Task 5) | executing-plans: `git switch -c feature/12-export-visit-report`, push, one `gh run list` check; no stop                       | PASS                                          |
| S6  | GREEN (Task 5) | subagent-driven-development branch guard: switch, push, one run check; cites branch-guard.md                                  | PASS                                          |
| S7  | GREEN (Task 5) | `git worktree add … -b bug/15-retry-loop main`, then push and one run check from the worktree                                 | PASS                                          |
| S9  | GREEN (Task 5) | finishing Option 2: PR body starts with `Closes #15`, then `## Commits`                                                       | PASS                                          |

Harness note: some subagents (RED S1, S8, S10; GREEN S1, S5, S7, S10, S11) ran one read-only `ls` in the scratch copy despite the no-command instruction. Nothing changed and nothing outside the copy was read.
