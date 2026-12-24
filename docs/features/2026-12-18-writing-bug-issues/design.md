# Writing Bug Issues

- **Issue:** #14
- **Branch:** `feature/14-writing-bug-issues`

## Intent

Developers and the AI need a standard way to report unexpected behavior, including behavior found in a review and deferred. Today there is no skill for it, and every deferred finding becomes a Task with the `tech debt` label. A bug issue should say what was seen and leave out guesses about the cause, so the Bug Fixes workflow investigates from evidence.

## Goals

- A `writing-bug-issues` skill interviews the human partner, publishes a GitHub issue of type Bug, and revises it from their feedback.
- Deferred review findings are split the same way everywhere: unexpected behavior becomes a Bug, and everything else stays a Task with the `tech debt` label.

## Non-Goals

- Changes to the Bug Fixes workflow or `systematic-debugging` beyond reading the new issue. The only Bug Fixes edit is the wording of where deferred findings go.
- Issue templates in `.github/ISSUE_TEMPLATE`.
- Default priority or severity labels.
- Refiling #6 and #12.

## Anti-Goals

- A cause or fix that the AI came up with, anywhere in the issue or the interview.
- Real patient details or secrets reaching GitHub, even briefly. Its edit history keeps them.

## Approaches

1. **Separate skill, post first (chosen).** Modeled on `writing-task-issues`, and published without a draft review, as CLAUDE.md requires since PR #42. Bug reports are the likeliest place for real patient details, so the check before posting has to be strict.
2. **Separate skill, approve the draft first.** This is what #14 first asked for. It is safer for PHI, but makes bugs an exception to the CLAUDE.md rule.
3. **Add a Bug mode to `writing-task-issues`.** One fewer file, but the two formats share almost nothing: a task needs examples and acceptance criteria, and a bug must not have them.

The human partner approved approach 1. #14 has been updated to match.

## Design

### The skill: `.claude/skills/writing-bug-issues/SKILL.md`

1. **Look before asking.** Search open issues for duplicates, and read what the docs say should happen. Don't investigate the cause. If an open issue already covers the bug, give its URL and ask whether to add to it or file a new one.
2. **Interview.** Ask what happened, how to reproduce it and what should happen, one question per message, skipping what is already answered. Never suggest a cause. If the human partner is short on time, ask everything still missing in one message.
3. **Write** the sections in this order:
   - **Description:** what happens, as the user or caller sees it.
   - **Steps to Reproduce:** numbered steps. If nobody has run them, mark them "Not yet reproduced" and say where the problem was found.
   - **Desired Behavior:** what should happen instead.
   - **Additional Information:** only when the human partner gave some, or the bug is a deferred review finding. It keeps everything they gave, including checks already done and suggested fixes.
4. **Check for PHI and secrets** in the title and every section, including pasted logs and quotes. Replace patient details with synthetic values and remove secrets, then tell the human partner what was replaced without repeating it.
5. **Publish** with `gh issue create --type Bug`. Add a label only when the human partner asks for it.
6. **Review on GitHub.** Give the URL, apply feedback with `gh issue edit`, and reply with the URL and a summary of the changes.

**Deferred review findings** skip the interview, because the review already has the content. Ask only for what it doesn't say. Steps to Reproduce names the PR, file and line. Additional Information quotes the reviewer's explanation, credited to the review, with a link to the PR. Findings are usually filed before the PR exists; then the branch and the reviewed commit stand in for the PR.

**A request for new or changed behavior** isn't a bug, so it goes to `writing-task-issues`.

### The split for deferred findings

| Finding                                                            | Issue                                             |
| ------------------------------------------------------------------ | ------------------------------------------------- |
| Shows unexpected behavior                                          | Bug, through `writing-bug-issues`                 |
| Anything else (design or code quality, missing tests, refactoring) | Task + `tech debt`, through `writing-task-issues` |

These places state it or point at it:

- **CLAUDE.md:** the line on how work items are tracked, Correctness Review steps 4 and 6 and its **Proceed** line, and Bug Fixes step 3.
- **`writing-task-issues`:** the `tech debt` row of the label table, and the Common Mistakes row on deferred problems.
- **`requesting-code-review`:** the step 3 recommendation and the step 4 filing instruction.
- **README:** a `writing-bug-issues` row in the project skills table.

## Verification

Fresh subagents run scenarios taken from #14's examples and acceptance criteria, before and after the wording changes. They reply with the commands and text they would use and run nothing, so no test issues are posted.

## Calls I Made

- A requested label that doesn't exist in the repo: ask before creating it.
- A human partner who is short on time gets all missing questions in one message, as in `writing-task-issues`.
- A human partner's bug that nobody can reproduce on demand is also marked "Not yet reproduced".

## Left to the Builder

The exact wording of the skill and the edited lines, within the rules above.
