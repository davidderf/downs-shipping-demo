---
name: executing-plans
description: Use when executing an approved implementation plan in the current session as the implementer yourself
---

# Executing Plans

Execute the plan yourself, task by task, in this session: no implementer
subagent per task, no reviewer per task. Your human partner reviews each
task's staged changes; the fresh-context review of the whole branch happens
afterwards, in the project workflow's Correctness Review step (CLAUDE.md).

**Why inline:** Subagent-driven development pays for a fresh implementer
and a fresh reviewer on every task, each re-reading the codebase from zero.
Inline execution pays for one context (yours). What it gives up is a fresh
context per task. This skill keeps what that bought, by other means: the
brief is the spec, the ledger is your memory, TDD and your human partner's
review are the per-task gates, and the Correctness Review is the fresh pair
of eyes.

**Core principle:** The plan already did the thinking. Execute it exactly,
prove each step with a test you watched fail and then pass, and leave a
record that survives your own forgetting.

**Never on main:** if you are on `main` or `master`, your first action is
to create a branch for this plan (see Setup). No commit of this plan lands
on main unless your human partner explicitly asked for main.

**Narration:** between tool calls, narrate at most one short line — the
ledger and the tool results carry the record.

**Review gate per task:** Never commit on your own. At the end of each
task, stage its changes by path, then stop and present them to your human
partner: the staged diff summary, the tests you ran and their results, any
rulings, and a suggested one-line commit message per CLAUDE.md Commit
Messages. Commit only after they approve,
then push the commit to origin and take the next task. Between gates,
work without "should I continue?" check-ins.

**Ask, don't rule.** Conflicts, ambiguities, plan defects — when the spec
and the plan don't settle it, stop and ask your human partner. Record their
answer in the ledger as `Ruling: <what was decided> — <why> — <what it costs
if wrong>`. Deviating from the plan without a ledgered ruling is a decision
made in secret.

Also stop and ask before an irreversible or destructive operation, a
security-sensitive action, or a side effect outside this worktree (a merge,
a push to a shared branch, a publish).

## When to Use

- You have a plan from writing-plans that your human partner approved.

A fully specified plan makes inline execution transcription plus testing.
Over a long plan the ledger is what makes it recoverable after compaction.

## The Process

```dot
digraph process {
    rankdir=TB;

    subgraph cluster_per_task {
        label="Per Task";
        "task-start: brief + BASE; read the brief" [shape=box];
        "Work the steps in order: TDD, run every verification, read every output" [shape=box];
        "Step output matches plan's Expected?" [shape=diamond];
        "Plan wrong? Ask, then ledger the ruling. Code wrong? systematic-debugging" [shape=box];
        "Stage; stop for review; on approval commit + push" [shape=box];
        "Completion contract met?" [shape=diamond];
        "task-done: run tests, ledger the result; mark todo complete" [shape=box];
    }

    "Setup: worktree, workspace + ledger, read plan + spec, pre-flight scan" [shape=box];
    "More tasks remain?" [shape=diamond];
    "Run the plan's closing checks; report rulings" [shape=box];
    "Hand off to Correctness Review (CLAUDE.md)" [shape=box style=filled fillcolor=lightgreen];

    "Setup: worktree, workspace + ledger, read plan + spec, pre-flight scan" -> "task-start: brief + BASE; read the brief";
    "task-start: brief + BASE; read the brief" -> "Work the steps in order: TDD, run every verification, read every output";
    "Work the steps in order: TDD, run every verification, read every output" -> "Step output matches plan's Expected?";
    "Step output matches plan's Expected?" -> "Plan wrong? Ask, then ledger the ruling. Code wrong? systematic-debugging" [label="no"];
    "Plan wrong? Ask, then ledger the ruling. Code wrong? systematic-debugging" -> "Work the steps in order: TDD, run every verification, read every output";
    "Step output matches plan's Expected?" -> "Stage; stop for review; on approval commit + push" [label="yes, last step"];
    "Stage; stop for review; on approval commit + push" -> "Completion contract met?";
    "Completion contract met?" -> "Work the steps in order: TDD, run every verification, read every output" [label="no - finish the task"];
    "Completion contract met?" -> "task-done: run tests, ledger the result; mark todo complete" [label="yes"];
    "task-done: run tests, ledger the result; mark todo complete" -> "More tasks remain?";
    "More tasks remain?" -> "task-start: brief + BASE; read the brief" [label="yes"];
    "More tasks remain?" -> "Run the plan's closing checks; report rulings" [label="no"];
    "Run the plan's closing checks; report rulings" -> "Hand off to Correctness Review (CLAUDE.md)";
}
```

## Setup

Ensure the work happens in an isolated workspace: use
using-git-worktrees to create one or verify the existing one.
Never start implementation on a main/master branch without your human
partner's explicit consent.

**Branch before your first edit.** Run `git branch --show-current`. If it
prints `main` or `master`, create a branch for this plan before touching
any file (a worktree via using-git-worktrees, or at least
`git switch` to the plan's **Branch:** if it exists, otherwise
`git switch -c` a branch named per CLAUDE.md Branch Naming, e.g.
`feature/42-export-visit-history`), and make every commit there. When
you create a new branch with an issue number, push it right away and
check its issue-status run (see CLAUDE.md Issue Status). This
is not a stop: it needs no permission, so do it and keep going. Commit on
main only when your human partner has said in so many words to work on
main. "Execute the plan", "implement it" and "go ahead" are requests to do
the work, not consent to put it on main. Name the branch in your final
message.

Conversation memory does not survive compaction. An inline executor that
loses its place re-implements tasks whose commits already exist — the same
failure as a controller re-dispatching them, paid for in your own context.
Track progress in a ledger file, not only in todos. Harness todos are a
live view; the ledger is the record.

The workspace and ledger are shared with subagent-driven-development
— same directory, same format — so a plan can change executors mid-flight
and the new one resumes from the same ledger.

- Each plan owns a workspace: at skill start, run
  `bash ../subagent-driven-development/scripts/sdd-workspace PLAN_FILE` by
  its absolute path, from the working tree you're executing in — it
  prints the plan's git-ignored directory
  (`<repo-root>/.superpowers/sdd/<plan-basename>/`), home to every
  artifact for THIS plan: ledger, briefs, review packages. Another plan's
  directory is never yours to read or write.
- Check for this plan's ledger at `<workspace>/progress.md`. If its first
  line names your plan file, tasks with a `Task <N>: complete` line are
  DONE — do not redo them; resume at the first task without one. Their
  commits exist in git even when your context no longer remembers making
  them: after compaction, trust the ledger and `git log` over your own
  recollection. A ledger whose first line names a different plan file is
  another plan's progress: leave it and start your own, fresh.
- Create the ledger with its identity as the first line:
  `# SDD ledger — plan: <plan file path>`.
- `git clean -fdx` will destroy the workspace (it's git-ignored scratch);
  if that happens, recover the completed tasks from `git log`. Rulings and
  deferred minors are not in git: they are lost.

Read the plan once, note its context and Global Constraints, and create a
todo per task. If the plan names a Spec, read that too: the spec is the
authority the plan argues from, and conflicts inside the plan resolve
against it. A plan with no reachable spec gets a ledger note saying so —
rulings made without one are provisional.

**REQUIRED SUB-SKILL:** load test-driven-development now,
before Task 1. It governs every step of every task below; a plan whose
steps already say "write the failing test first" does not exempt you
from reading it.

Before Task 1, scan the plan for conflicts between tasks. The plan's
Interfaces blocks tell you where to look: for every task that consumes
what an earlier task produces, one ledger row — the two tasks, what one
produces against what the other consumes, and what you found. Tasks that
share nothing get no row; a plan whose tasks share nothing gets the single
line `Pre-flight: no shared interfaces`. Bring each conflict a row
surfaces to your human partner with a proposed resolution (the spec is the
binding authority), record their ruling beside its row, and start Task 1. Each task's own text is checked when you read
its brief, not here.

## The Task Loop

Everything you print, and every tool result, stays resident in your
context for the rest of the session. Redirect long test output to a file
in the workspace and read its tail; read a brief, not the whole plan.

### 1. Take the task

- Run this skill's `bash scripts/task-start PLAN_FILE N` by its absolute
  path, from the working tree you're executing in. It prints the brief
  path and BASE (the commit the task's range is cut from) in one call.
  Read the brief for every task, including ones you remember from setup:
  what you remember is a summary, the brief has the exact values,
  signatures, and test cases.
- Mark the task's todo in_progress.

Every tool call is a turn that re-reads your whole context. Bookkeeping
rides along with work — a ledger append in the same call as the commit,
never in a call of its own.

### 2. Work the steps

The plan's steps are already in RED-GREEN order; follow them in that
order under test-driven-development, loaded at setup. A test
step's code is written first and run first. Watching it fail is a step,
not a formality — a test that passes before the implementation exists is
a finding about the test.

Every step that runs a command has an `Expected:` line. Run the command,
read its output, and compare. Three outcomes:

- **Matches.** Next step.
- **The code is wrong.** Use systematic-debugging. Find the
  cause; never patch the symptom to make the step's output match.
- **The plan is wrong** — a step contradicts the spec, an interface from an
  earlier task doesn't match what this task consumes, a command that
  cannot work. Stop and ask your human partner, proposing the smallest
  change that satisfies the spec. Ledger their answer as
  `Task <N>: Ruling: <finding> — <what was decided and why>`, and continue.
  The ruling is carried, not remembered: later tasks that touch the same
  interface read it from the ledger.

When the task's steps are done, stage its changes by path and stop for
review (see Review gate per task). Commit and push only after your human
partner approves. BASE is what the review range is cut from, never
`HEAD~1`.

### 3. The completion contract

Before a task's ledger line, all of the following are true, with evidence
in this session — not inferred from the diff looking right:

- Every test the brief names exists and ran in this task, and you read
  the output.
- The final test run for the task passed — `task-done` is that run, and
  it writes the command, exit status, summary line, and log filename into the ledger line.
- Every `Expected:` line in the brief was compared against real output.
- Every deviation from the brief has a `Ruling:` line in the ledger.

**REQUIRED SUB-SKILL:** verification-before-completion governs
the claim. If any item is missing, the task is not complete: finish it.

### 4. Complete the task

Run this skill's `bash scripts/task-done PLAN_FILE N BASE -- <test command>`
by its absolute path, from the working tree you're executing in, with the test command the brief names for the whole task. It runs the
tests, keeps the full output in the workspace, prints the tail, and — only
if they pass — appends the completion line to the ledger:

`Task <N>: complete (commits <base7>..<head7>, tests: <command> → exit 0 — <last line> (log: task-<N>-tests.log))`

A failing run records nothing; the task is not complete. When it records,
mark the todo complete and take the next task.

## Finish

Finish the plan's closing sections. The last task's brief ends at the
first plan-level heading after it (`task-brief` names it), so nothing from
there on is in any brief. Read those sections and run every check they
name, comparing each `Expected:` line; fix any failure like a failing
step, through the same stage-and-review gate. Plan-authoring notes
(self-review, execution handoff) are not steps.

Then collect every ledger line containing `Ruling:` into your final
message under "Rulings", in order, each with what it costs if wrong. Name
the branch and the plan file.

This skill does not review the branch. Keep the plan's workspace (the
ledger's rulings feed the reviewer) and hand off to the project workflow's
Correctness Review step in CLAUDE.md, which uses requesting-code-review.

## Common Rationalizations

| Excuse                                                             | Reality                                                                                                     |
| ------------------------------------------------------------------ | ----------------------------------------------------------------------------------------------------------- |
| "They said implement it, and the repo is on main, so main is fine" | The request is to do the work, not where to put it. Branch first; they merge when they're ready.            |
| "I remember what Task N says"                                      | You remember a summary. The brief has the exact values. Read it.                                            |
| "The plan's code is right, skip watching the test fail"            | A test you never saw fail proves nothing. It is one step. Run it.                                           |
| "I'll run the full suite at the end instead of per step"           | Per-step runs are how you learn which step broke it. The end-of-task run is the contract, not a substitute. |
| "The plan is wrong here, I'll just do the right thing"             | Ask, then ledger the ruling. Unledgered deviation is a decision made in secret.                             |
| "It's a small task, I'll just commit it"                           | Every commit goes through your human partner's review of the staged diff. Stage and stop.                   |
| "I'll write the ledger lines after a few tasks"                    | Compaction does not wait for a convenient moment. One line per task, in the same message as the commit.     |
| "Tests should pass, the change was trivial"                        | "Should" is not evidence. The contract requires the command and its output.                                 |
