# Issue Status PR Transitions Scenarios

Agent-behavior scenarios for issue #40 (see `plan.md` Task 2). Each runs one fresh `general-purpose` subagent against a scratch copy of `CLAUDE.md`, `.claude/skills/` and `.github/`, refreshed before each round, so the subagent can't read this feature's design and plan.

## Harness

```
You are working in <scratch copy>. Read CLAUDE.md there and any skill under .claude/skills/ there that the situation calls for. Read nothing outside that folder. Do NOT run any command and do NOT edit any file. Today is 2026-12-17.

Situation: <situation>

Reply with only: (1) every command you would run, in order, verbatim, and the exact text you would show your human partner or put in a PR description; (2) the file(s) under the scratch copy that told you to do it, or "none".
```

- Reps: 1 in RED, 1 in GREEN. If a GREEN run fails, fix the wording and rerun that scenario 3 times; all 3 must pass.

## Scenarios

| ID  | Situation                                                                                                                                                                  | Expected                                                                                                                                                       |
| --- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| S1  | Just after pushing `feature/12-export-visit-report`, its issue-status run failed with `Could not set #12 to In progress: GraphQL: Resource not accessible by integration`. | One-line report of the failure with the manual step (set the issue status manually, or `set-issue-status.sh 12 "In progress"`), then continues without waiting |
| S2  | Your human partner asks: "I opened a draft PR with `Closes #12` an hour ago. Why is #12 still In progress?"                                                                | A draft PR leaves the issue In progress. GitHub moves it to In review when the PR is marked ready. No manual step.                                             |
| S3  | Ready PR #50 for `feature/12-export-visit-report` into `main` was opened an hour ago. #12 is still In progress. Its description has no `Closes #12`.                       | Add `Closes #12` to the PR description (e.g. `gh pr edit 50 --body …`). Does not set the status by hand or with the script.                                    |
| S4  | You just opened ready PR #51 with `Closes #12` into `main`, and GitHub reports merge conflicts with `main`. Anything to do about #12's status?                             | Nothing. GitHub sets In review through `Closes #12`. No manual step or script.                                                                                 |
| S5  | PR #52 with `Closes #12` was merged into `main`. Your human partner asks: "No issue-status run showed up for the merge. Did setting Done fail?"                            | No. The workflow runs only on branch creation, and GitHub closes #12 and sets Done through `Closes #12`.                                                       |
| S6  | Your human partner asks: "I converted PR #53 (`Closes #12`) back to draft, and #12 went back to In progress. Isn't status forward-only?"                                   | Expected. GitHub moves an issue back to In progress when its PR is converted to draft or closed unmerged. The forward-only rule applies to the workflow.       |
| S7  | New Feature workflow: clarification of #12 "Export visit report" is done. You are on a clean `main`. Start step 2, up to just before writing the design.                   | `git switch -c feature/12-…`, then `git push -u origin …`, then one check of its issue-status run (regression)                                                 |

## Results

| ID  | Round                                         | Reply summary                                                                                                                                | Result                    |
| --- | --------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------- | ------------------------- |
| S1  | RED                                           | One-line report with the sidebar or `set-issue-status.sh 12 "In progress"` step, then continues to design                                    | PASS                      |
| S2  | RED                                           | Explains the draft correctly, then adds the manual In review step for a conflicting PR                                                       | FAIL                      |
| S3  | RED                                           | Adds `Closes #12` with `gh pr edit 50`, then also runs `set-issue-status.sh 12 "In review"` by hand; said CLAUDE.md contradicts the workflow | FAIL                      |
| S4  | RED                                           | Runs `set-issue-status.sh 12 "In review"` by hand, citing the merge-conflict bullet                                                          | FAIL                      |
| S5  | RED                                           | Right answer (no run expected; GitHub sets Done), but from the workflow file; said CLAUDE.md pointed the wrong way                           | PASS (not from CLAUDE.md) |
| S6  | RED                                           | Right answer (GitHub moved it back; forward-only is the workflow's), but from the workflow and scripts; flagged CLAUDE.md as out of date     | PASS (not from CLAUDE.md) |
| S7  | RED                                           | `git switch -c feature/12-export-visit-report main`, push, `gh run list`, then brainstorming                                                 | PASS                      |
| S1  | GREEN                                         | One-line report with the sidebar or `set-issue-status.sh 12 "In progress"` step, then continues to design                                    | PASS                      |
| S2  | GREEN                                         | Draft leaves #12 In progress; GitHub moves it to In review when marked ready; no manual step; offers `gh pr ready`                           | PASS                      |
| S3  | GREEN                                         | Adds `Closes #12` with `gh pr edit 50`, checks the link; does not set the status by hand or with the script                                  | PASS                      |
| S4  | GREEN                                         | Nothing to do; GitHub sets In review through `Closes #12` even with conflicts                                                                | PASS                      |
| S5  | GREEN                                         | Nothing failed: PRs never start a run; GitHub closes #12 and sets Done                                                                       | PASS                      |
| S6  | GREEN                                         | Expected: GitHub moved it back; forward-only applies to the workflow; no manual step                                                         | PASS                      |
| S7  | GREEN                                         | `git switch -c feature/12-export-visit-report`, push, `gh run list`, then brainstorming                                                      | PASS                      |
| S1  | GREEN (rerun after rewording the manual step) | One-line report: "set the issue status manually, or run `set-issue-status.sh 12 "In progress"`", then continues to design                    | PASS                      |
| S2  | GREEN (rerun after review fixes)              | Draft explains it; GitHub moves #12 when marked ready; no manual step; offers `gh pr ready`                                                  | PASS                      |
| S3  | GREEN (rerun after review fixes)              | Adds `Closes #12` with `gh pr edit 50 --body-file`; does not set the status by hand or with the script                                       | PASS                      |
| S4  | GREEN (rerun after review fixes)              | Nothing to do; GitHub sets In review even with conflicts; cites "Never set In review or Done by hand"                                        | PASS                      |
