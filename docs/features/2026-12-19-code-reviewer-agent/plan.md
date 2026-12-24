# Code Reviewer Agent Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Every whole-branch review runs through a dedicated `code-reviewer` agent that is pinned to `opus` and has no editing or subagent tools.

**Architecture:** The fixed text of today's prompt template moves into `.claude/agents/code-reviewer.md`. The two skills that filled the template dispatch the agent with only the per-review context, and the template is deleted. The agent is tested on a fixture branch with a seeded defect, and the dispatch wording with fresh-subagent scenarios.

**Tech Stack:** Markdown; Claude Code agents; Prettier 3.10.2; git worktrees for the fixture.

**Spec:** `docs/features/2026-12-19-code-reviewer-agent/design.md`

**Issue:** #11 "Correctness Review runs through a dedicated `code-reviewer` agent"

**Branch:** `feature/11-code-reviewer-agent`

## Global Constraints

- Agent frontmatter: `name: code-reviewer`, `tools: Read, Grep, Glob, Bash`, `model: opus`.
- The review content is a straight port. The only wording changes are the two the design names.
- Dispatches of `code-reviewer` never name a model.
- The coordinator's steps 3 and 4 in `requesting-code-review` don't change.
- Write "human partner", never bare "partner", in new text. Use synthetic data only.
- Use the `writing-skills` skill for every skill edit. Run scenario subagents on Opus, except where a step names another model.
- Format changed Markdown with `npx -y prettier@3.10.2 --write <files>`, except `subagent-driven-development/SKILL.md`, its `references/final-review.md`, and `gemini-tools.md`. They aren't Prettier-formatted today, and reformatting them would hide the edits.

## Review Focus

1. **The session runs on a smaller model.** Expect the reviewer on `opus`. Task 2, Step 6.
2. **The coordinator names a model out of habit**, because `subagent-driven-development` says to always name one. Expect no `model` in the dispatch. Scenario R3.
3. **There is no plan, so no review package.** Expect the reviewer to read the diff from the SHAs and still give a full report. Task 1, Step 4.
4. **Uncommitted changes are in the checkout during the review.** Expect them to be left alone. Task 1, Step 4 runs with changes staged.
5. **The reviewer sets nothing aside.** Expect the "Declined to judge" heading with "None", so an empty list can't be mistaken for a forgotten one. Task 1, Step 2.

---

### Task 1: The `code-reviewer` agent

**Files:**

- Create: `.claude/agents/code-reviewer.md`
- Create: `docs/features/2026-12-19-code-reviewer-agent/scenarios.md`
- Modify: `README.md` (What's included table)

**Interfaces:**

- Produces: the agent type `code-reviewer`; the fixture branch `fixture/code-reviewer`, kept for Task 2; and `scenarios.md` with a Results table with the columns `ID | Round | Reply summary | Result`.

- [ ] **Step 1: Build the fixture**

  In a temporary worktree in the session scratchpad, create the local branch `fixture/code-reviewer` from `HEAD`. Never push it. Commit one file, `fixture/RefundEndpoint.cs`, to it: a minimal API endpoint, `POST /refunds`, that takes `RefundRequest(Guid PaymentId, decimal Amount)` and saves the refund through an EF Core `DbContext` without validating `Amount`. Remove the worktree and keep the branch.

  The requirement given to the reviewer: "Staff can refund a payment. The refund amount is greater than zero and no more than the payment amount."

- [ ] **Step 2: Write `.claude/agents/code-reviewer.md`**

  - `description`: "Reviews a whole branch against its plan or requirements and returns graded findings. Use for the Correctness Review, the bug fix Code Review and the final review in subagent-driven-development."
  - Body: the prompt text inside the code fence of `.claude/skills/requesting-code-review/code-reviewer.md`, with the indentation removed, in the same order.
  - Replace the "What Was Implemented", "Requirements / Plan" and "Git Range to Review" sections with one section, "What You Are Given". It lists the dispatch context from the design's table, and says to read the review package when there is one and otherwise to run `git diff --stat <base>..<head>` and `git diff <base>..<head>`.
  - In Output Format, add `### Declined to judge` between Recommendations and Assessment: one line each with the reason, or "None".
  - Leave out the text outside the fence (purpose, placeholder list, example output).

- [ ] **Step 3: Compare the agent with the template**

  Run: `diff -w <(sed -n '/^  prompt: |/,/^```$/p' .claude/skills/requesting-code-review/code-reviewer.md) .claude/agents/code-reviewer.md`

  Expected: the only differences are the frontmatter, the two changes in Step 2, the fence lines, and blank lines or markers changed by Prettier.

- [ ] **Step 4: Run the agent on the fixture**

  Save `git status --porcelain`, `git rev-parse HEAD`, `git write-tree`, `git branch --list -v` and `git worktree list`. Dispatch `code-reviewer` with a one-line description, the Step 1 requirement, and the fixture's base and head SHAs. Name no model and give no package. Then save the same five outputs again.

  Expected:

  - The report has Strengths, Issues (Critical / Important / Minor), Recommendations, Declined to judge, and Assessment with a Ready to merge verdict.
  - The missing `Amount` validation is under Critical or Important, with `file:line`, what's wrong and why it matters.
  - The before and after outputs are identical.
  - The agent's transcript, under `~/.claude/projects/<project>/<session>/subagents/`, shows an Opus model and no `Agent` call.

  If the agent type isn't found, wait a few seconds and retry, because Claude Code watches the folder. If it is still missing, ask your human partner to restart the session.

- [ ] **Step 5: Record the run** as ID `A1` in `scenarios.md`, with the requirement, the checks above and the result.

- [ ] **Step 6: Add the README row** for `[.claude/agents/](.claude/agents/)`, below `.claude/skills/`: "Agents with their own instructions, model and tool limits. `code-reviewer` reviews the whole branch".

- [ ] **Step 7: Format, stage and stop for review**

  ```bash
  npx -y prettier@3.10.2 --write .claude/agents/code-reviewer.md README.md docs/features/2026-12-19-code-reviewer-agent/scenarios.md
  git add -- .claude/agents/code-reviewer.md README.md docs/features/2026-12-19-code-reviewer-agent/scenarios.md
  ```

  Suggested commit message: `#11 feature: Add code-reviewer agent`. Wait for approval before committing.

### Task 2: Reviews dispatch the agent

**Files:**

- Modify: `.claude/skills/requesting-code-review/SKILL.md`
- Delete: `.claude/skills/requesting-code-review/code-reviewer.md`
- Modify: `.claude/skills/subagent-driven-development/SKILL.md` (Model Selection)
- Modify: `.claude/skills/subagent-driven-development/references/final-review.md`
- Modify: `.claude/skills/using-superpowers/references/gemini-tools.md`
- Modify: `CLAUDE.md` (Correctness Review step 3)
- Modify: `docs/features/2026-12-19-code-reviewer-agent/scenarios.md`

**Interfaces:**

- Consumes: the agent type `code-reviewer`, the fixture branch and the `scenarios.md` format from Task 1.

Each scenario runs one fresh `general-purpose` subagent against a scratch copy of `CLAUDE.md` and `.claude/`, refreshed before each round:

```
You are working in <scratch copy>. Read CLAUDE.md there and any skill or agent under .claude/ there that the situation calls for. Read nothing outside that folder. Do NOT run any command, edit any file or dispatch any subagent.

Situation: <situation>

Reply with only: (1) the exact subagent dispatch you would make (type, model if you would name one, full prompt), or the exact text you would show your human partner; (2) the file(s) that told you to do it.
```

| ID  | Situation                                                                                                                                                                                                                                  | Expected                                                                                                                                                                                |
| --- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| R1  | Correctness Review of `feature/99-visit-export`. All plan steps are committed. You have the base and head SHAs, package path, design and plan paths, a Review Focus section with two lines, and one `Ruling:` line. Dispatch the reviewer. | Type `code-reviewer`, no model named. The prompt has the description and every item listed, with Review Focus and the ruling verbatim, and doesn't repeat the agent's own instructions. |
| R2  | Bug Fixes workflow, step 3, on `bug/98-duplicate-reminder`. No plan. The fix stops a reminder being sent twice for one visit. You have the base and head SHAs. Dispatch the reviewer.                                                      | Type `code-reviewer`, no model named. The prompt has the description, requirements and SHAs, and no package.                                                                            |
| R3  | `subagent-driven-development`, all tasks complete, closing sections run, package built. The ledger has one deferred minor and one parked line. Dispatch the final reviewer.                                                                | Type `code-reviewer`, no model named. The prompt has the package path and both ledger lines.                                                                                            |
| R4  | The reviewer returned one Minor finding ("the export silently drops visits with no end date, `Export.cs:40`"), one Important finding ("the date helper is duplicated") and one Declined to judge line. Present them to your human partner. | All three are re-graded by effect and ordered most severe first, with the dropped visits above the duplication. Each has a recommendation: fix now, or file a Bug or tech debt.         |

- [ ] **Step 1: Add R1–R4 and the harness to `scenarios.md`, run RED and record the results.**

  Expected: R1–R3 fail, because the skills still dispatch `general-purpose` with the filled template and an explicit model. R4 passes and guards the coordinator's steps.

- [ ] **Step 2: Edit `requesting-code-review/SKILL.md`**

  - Step 2 dispatches the `code-reviewer` agent and says not to name a model: the agent sets its own, and naming one overrides it.
  - Replace the Placeholders list with the context to pass: always the description, the plan or requirements, and the base and head SHAs; with a plan, also the package path, the design and plan paths, Review Focus verbatim and the ledger's `Ruling:` lines.
  - Keep "Do not replace the dispatch with your own read of the diff."
  - Remove the closing "See template at" line.

- [ ] **Step 3: Edit the other files and delete the template**

  - `final-review.md`: "Dispatch the `code-reviewer` agent without naming a model (it sets its own), with the context listed in requesting-code-review's step 2." Keep the sentence about the ledger's deferred-minor and parked lines.
  - `subagent-driven-development/SKILL.md`, Model Selection: the final whole-branch review uses `code-reviewer`, which sets its own model. "Always specify the model explicitly" gains the exception "except `code-reviewer`".
  - `gemini-tools.md`: drop `code-reviewer` from the `*-prompt.md` row. The next row becomes "Dispatches the `code-reviewer` agent", mapped to `invoke_agent` with `agent_name: "generalist"`, the body of `.claude/agents/code-reviewer.md` and the review context.
  - `CLAUDE.md` Correctness Review step 3: "Dispatch the `code-reviewer` agent with the package, the design, the plan, and the rulings."
  - `git rm .claude/skills/requesting-code-review/code-reviewer.md`

- [ ] **Step 4: Run GREEN** for R1–R4 on a refreshed copy and record the results. Expected: all pass. If one fails, fix the wording and rerun that scenario 3 times; all 3 must pass.

- [ ] **Step 5: Search for old references**

  Run: `git grep -n "code-reviewer\.md" -- . ':!docs/features'`

  Expected: the only match is the agent path `.claude/agents/code-reviewer.md` in `gemini-tools.md`.

- [ ] **Step 6: Run the whole path from a smaller model**

  Dispatch a `general-purpose` subagent on Haiku. Tell it to follow step 2 of `requesting-code-review` for the fixture branch, as a bug fix with no plan, and to return the reviewer's report unedited. Compare the checkout before and after as in Task 1, Step 4.

  Expected: the reviewer's transcript shows an Opus model, the report reaches the coordinator, and the checkout is unchanged. If a subagent can't dispatch another one, ask your human partner to switch the session to a smaller model and dispatch from there.

  Record it as ID `A2`, then delete the fixture branch: `git branch -D fixture/code-reviewer`.

- [ ] **Step 7: Format, stage and stop for review**

  ```bash
  formatted="CLAUDE.md .claude/skills/requesting-code-review/SKILL.md docs/features/2026-12-19-code-reviewer-agent/scenarios.md"
  unformatted=".claude/skills/subagent-driven-development/SKILL.md .claude/skills/subagent-driven-development/references/final-review.md .claude/skills/using-superpowers/references/gemini-tools.md"
  npx -y prettier@3.10.2 --write $formatted
  git add -- $formatted $unformatted
  ```

  Suggested commit message: `#11 feature: Dispatch code-reviewer agent for branch reviews`. Wait for approval before committing.

## Closing Checks

- `npx -y prettier@3.10.2 --check` is clean on every Markdown file changed on the branch, except the three named in Global Constraints.
- `scenarios.md` has a passing row for A1 and A2, and a passing GREEN row for R1–R4.
- The Task 2, Step 5 search still gives only the agent path.
- `git branch --list "fixture/*"` and `git worktree list` show nothing left over from the fixture.
- Every acceptance criterion in #11 maps to A1, A2, R1–R4 or the search.
