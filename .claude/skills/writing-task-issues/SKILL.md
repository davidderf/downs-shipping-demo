---
name: writing-task-issues
description: Use when asked to write, draft, file, or publish a GitHub task issue, ticket, user story, spike, or tech debt item describing new behavior or a change to existing behavior, for the team or for the AI-assisted design workflow to pick up later.
---

# Writing Task Issues

## Overview

A task issue is the input to the feature workflow: the Clarification step
reads it and `brainstorming` designs from it. Write it the way a product
owner or senior engineer would: what behavior the user or caller sees
today, what they should see instead, concrete examples, and acceptance
criteria someone can test. How to build it is the design's job, not the
issue's.

You get the content by interviewing your human partner, not by
guessing. You publish once the interview is done, and they review the
issue on GitHub.

## Process

1. **Look before you ask.** Read what the request touches: related code,
   `docs/references/`, earlier feature folders in `docs/features/`, and
   open issues (`gh issue list --search "<keywords>"`), so you catch
   duplicates. Don't ask anything the repo already answers.
2. **Interview.** Ask one question per message, offering multiple choice
   where you can. Cover:
   - Who is affected (role) and why they need this.
   - What happens today (for a change) and what should happen instead.
   - Concrete examples, including edge cases and error cases.
   - What is out of scope.

   Stop asking once you can write every acceptance criterion with
   concrete values. If your partner says they're short on time, ask only
   the questions that block an acceptance criterion, all in one message.

3. **Write** the issue in the format below and classify it (see Type and
   labels). Before posting, check that it has no real or realistic patient
   details or secrets (see Data in issues): GitHub keeps the edit history,
   so a later edit doesn't remove them. If anything is unresolved, it goes
   under Open Questions only when your human partner chose to leave it open.
4. **Publish** without asking for approval of the text:

   ```bash
   gh issue create --type Task --title "<title>" --label "<label>" --body-file "<temp file>"
   ```

   The body file is only for passing the text to `gh`: keep it outside the
   repo (the session scratchpad) and don't present it for review.

   If `--type Task` fails because the repo has no Task issue type, tell
   your partner and ask whether to publish without a type.

5. **Review on GitHub.** Give your human partner the issue URL and ask for
   feedback, in chat or as issue comments. Apply it with
   `gh issue edit <number> --body-file "<temp file>"` and reply with the URL
   and a short summary of what changed. Repeat until they approve.

Revising an existing issue works the same way: once your human partner asks
for the change, edit the issue, then give them the URL and a summary that
includes anything you added beyond what was asked.

## Type and labels

The issue type is always **Task**. Add exactly one label:

| The issue is...                                                                                                              | Label         |
| ---------------------------------------------------------------------------------------------------------------------------- | ------------- |
| New behavior or a change to existing behavior                                                                                | `enhancement` |
| A question to research before anyone can build (timeboxed)                                                                   | `spike`       |
| A problem found during implementation or review that shows no unexpected behavior, and deliberately not fixed in that branch | `tech debt`   |

## Issue format

**Title:** the behavior in plain words, from the user's or caller's side.
Examples: "Patients can export their visit history", "Reminder job stops
retrying after repeated SMS provider failures".

**Body**, these sections in this order:

```markdown
## Summary

Who is affected, what changes for them, and why: 1-3 sentences.

## Current Behavior

What happens today, as the user or caller sees it.
For a brand-new capability: "None: this is a new capability."

## Desired Behavior

What should happen instead, as the user or caller sees it.

## Examples

Concrete cases with synthetic data: inputs and the expected result,
including at least one edge case or error case. Use a table when the
cases share a shape.

## Acceptance Criteria

- [ ] Given <starting state>, when <actor does something>, then <observable result>.

## Out of Scope

Related behavior this task deliberately does not cover.

## Open Questions

Only questions your partner chose to leave open. Otherwise "None."

## Notes for Design

Constraints, links (docs/references, related issues, the feature folder
or PR where a tech debt item was found), and any approach your partner
proposed, written as a starting point for brainstorming.
```

### Acceptance criteria

Each criterion is one Given/When/Then statement of behavior a person or
API caller can observe, with the concrete values from Examples. Together
they cover the happy path, the edge cases, the error cases, and any
access rule specific to this task (for example, "Given a patient signed
in, when they request another patient's export, then the API returns 403").

The project-wide rules in CLAUDE.md (testing layers, coverage, no PHI in
logs, parameterized queries, synthetic test data) apply to every task
automatically, so the issue points to CLAUDE.md for them instead of
restating them as criteria.

A proposed approach ("add an index on LastName", "exponential backoff")
goes in Notes for Design, where brainstorming can weigh it against other
options.

### Spikes

A spike's acceptance criteria are its deliverables, written as plain
checkboxes: the questions answered and where the answers are written
down (for example, "- [ ] Findings and a recommendation recorded in a
comment on this issue"). Replace Current/Desired Behavior with
`## Question` (what we need to learn and why) and `## Timebox`.

## Data in issues

Issues are visible to everyone with repo access and are never PHI-safe.
Examples use synthetic data only ("Pat Example", MRN `TEST-0001`). When
your partner's request contains real or realistic patient details,
replace them with synthetic values that show the same case, and tell
your partner you did.

## Common Mistakes

| Mistake                                                            | Instead                                                                                                  |
| ------------------------------------------------------------------ | -------------------------------------------------------------------------------------------------------- |
| Drafting right away and putting the gaps under Open Questions      | Interview until every criterion has concrete values                                                      |
| Criteria like "Tests cover X" or "Index added via migration"       | Given/When/Then behavior; the design and CLAUDE.md cover the rest                                        |
| Filing a deferred finding that shows unexpected behavior as a Task | Type Bug through `writing-bug-issues`; every other deferred finding is a Task with the `tech debt` label |
| Leaving out `--type Task`                                          | Always pass it                                                                                           |
| Showing a draft in chat or a local file for approval               | Publish it, then give them the URL to review                                                             |
