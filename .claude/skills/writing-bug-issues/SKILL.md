---
name: writing-bug-issues
description: Use when asked to report, write, file, or publish a bug, defect, or unexpected behavior as a GitHub issue, or when a deferred review finding shows unexpected behavior.
---

# Writing Bug Issues

## Overview

A bug issue is the input to the Bug Fixes workflow: `systematic-debugging`
investigates from it. It records what was observed, how to see it again and
what should happen instead. Finding the cause is the investigation's job.

Every statement in the issue comes from your human partner, from the review
that found the bug, or from what you observed yourself: the command you ran,
its output, where you saw it. Your own analysis stays out of it.

A request for new behavior, or to change behavior that works as designed,
isn't a bug, even when it's called one. Say so and use
`writing-task-issues`.

## Process

1. **Look before you ask.** Search open issues
   (`gh issue list --search "<keywords>"`), with no patient details or
   secrets in the keywords. If one already covers the bug, give your human
   partner its URL, ask whether to add to it or file a new one, and wait for
   the answer. To add to it, do step 4, then post a comment:
   `gh issue comment <number> --body-file "<temp file>"`. Read
   `docs/references/` and `docs/features/` only for what should happen, not
   for the cause.
2. **Interview.** You need three answers: what happens, the steps that
   make it happen, and what should happen instead. Ask for each one you
   don't have, one question per message, without suggesting a cause. If
   your human partner is short on time, ask for everything missing in one
   message.

   Continue to step 3 only when you have all three, or your human partner
   said they don't know the missing one.

3. **Write** the issue in the format below.
4. **Check for patient details and secrets** before anything goes to
   GitHub: a new issue, an edit or a comment. Check the title and every
   section, including quotes and pasted logs (see Data in issues). GitHub
   keeps the edit history, so a later edit doesn't remove them.
5. **Publish** without asking for approval of the text:

   ```bash
   gh issue create --type Bug --title "<title>" --body-file "<temp file>"
   ```

   Keep the body file outside the repo (the session scratchpad).

   If your human partner asked for a label, add `--label "<label>"`;
   otherwise the issue has none. If that label isn't in `gh label list`,
   ask whether to create it before you publish.

   If `--type Bug` fails because the repo has no Bug issue type, tell your
   human partner and ask whether to publish without a type.

6. **Review on GitHub.** Give your human partner the issue URL and ask for
   feedback, in chat or as issue comments. To apply it, start from the
   current text (`gh issue view <number> --json title,body`), because they
   may have edited it on GitHub. Make the change, do step 4 again, then run
   `gh issue edit <number> --body-file "<temp file>"` (and `--title` if the
   title changes). Reply with the URL and a short summary of what changed.
   Repeat until they approve.

## Issue format

**Title:** what goes wrong, from the user's or caller's side, without a
cause: "Export button stays disabled after a page refresh".

**Body**, these sections in this order:

| Section                | Holds                                                                                                                                                                                                                                                                                                                             |
| ---------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Description            | What happens, as the user or caller sees it.                                                                                                                                                                                                                                                                                      |
| Steps to Reproduce     | Numbered steps. If nobody has reproduced the bug with them, start with "Not yet reproduced" and say where the problem was seen or found.                                                                                                                                                                                          |
| Desired Behavior       | What should happen instead. If your human partner doesn't know and the docs don't say, write "Not known".                                                                                                                                                                                                                         |
| Additional Information | Everything else your human partner gave, quoted: technical details, things already checked, suspected causes, suggested fixes. Include this section only when they gave some, when the bug is a deferred review finding (see below), or when you found it yourself: then say so and name the branch or issue you were working on. |

Example, for a developer who added what they had checked and suspected:

```markdown
## Description

The export button stays disabled after a page refresh.

## Steps to Reproduce

1. Start an export.
2. Refresh the page.

## Desired Behavior

The export button is enabled again after the refresh.

## Additional Information

From the reporter: "I checked it isn't the cache; I think `isExporting`
never resets."
```

## Deferred review findings

The review replaces the interview: write the issue from the finding, and
ask your human partner only for what it doesn't say.

- **Steps to Reproduce:** the likely steps, taken from the reviewer's
  explanation. Unless someone ran them, start with "Not yet reproduced.
  Found in PR #<number>, `<file>` line <line>."
- **Additional Information:** the reviewer's explanation, quoted and
  credited: "From the review of PR #<number> (<PR link>): ..."

Findings are usually filed before the PR exists. Then write "branch
`<branch>` at commit <sha>" in place of "PR #<number>" in both sections, and
link the commit.

## Data in issues

Issues are visible to everyone with repo access and are never PHI-safe.
Replace real or realistic patient details with synthetic values ("Pat
Example", MRN `TEST-0001`) and remove secrets, also inside text you quote.
Keep log timestamps: they help troubleshooting.
Tell your human partner what kind of detail you replaced, without
repeating the value.

## Common Mistakes

| Mistake                                                       | Instead                                                           |
| ------------------------------------------------------------- | ----------------------------------------------------------------- |
| Publishing with guessed steps and asking questions afterwards | Ask first; publish once you have the three answers                |
| Adding sections such as Summary, Actual Behavior or Evidence  | The four sections above                                           |
| Adding the `bug` label                                        | `--type Bug` says it; add only labels your human partner asks for |
| Reading code to explain the bug or list related locations     | Leave it to the investigation                                     |
| Showing a draft in chat or a local file for approval          | Publish it, then give them the URL to review                      |
