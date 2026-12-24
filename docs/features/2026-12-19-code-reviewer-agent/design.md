# Code Reviewer Agent

- **Issue:** #11
- **Branch:** `feature/11-code-reviewer-agent`

## Intent

The Correctness Review should run the same way every time, without depending on the coordinating AI to pick the right model or fill in a prompt template correctly. A dedicated `code-reviewer` agent holds the reviewer's instructions, model and tool limits in one file.

## Goals

- The Correctness Review, the bug fix Code Review and the `subagent-driven-development` final review all dispatch `code-reviewer`.
- The agent runs on `opus` whatever model the session uses.
- The agent has no file-editing tools and no tool for spawning subagents.

## Non-Goals

- The adversarial reviewer (#3).
- Changing what the reviewer checks, including tailoring it to CLAUDE.md or the stack.
- Changing the coordinator's steps (re-grading, fix or defer, filing issues).
- The per-task reviewers and scoped re-reviews in `subagent-driven-development`.

## Constraints

- A model named at dispatch overrides the agent's own `model` setting, so the skills must say not to name one.
- An agent's `tools` list takes whole tools. It can't limit `Bash` to certain commands.

## Approaches

1. **Keep `Bash`, with the read-only rule in the prompt (chosen).** The reviewer can read git history and run tests, as today. The limit: not changing files through the shell is an instruction, not a hard block.
2. **No `Bash`; the coordinator prepares a review package.** Truly read-only, but the reviewer couldn't run tests or look at history, and bug fixes would need a package, which #11 rules out.
3. **`Bash` plus a hook that blocks unsafe commands.** A hard block, but it adds a command-checking script to maintain, and shell commands are hard to check reliably.

The human partner approved approach 1. #3 should use the same answer for its agent.

## Design

### The agent: `.claude/agents/code-reviewer.md`

- **Frontmatter:** `name: code-reviewer`, a `description` of when to use it, `tools: Read, Grep, Glob, Bash` and `model: opus`.
- **Body:** the fixed text of today's template, word for word: role, "The spec is a vision document", "Declined to judge", the read-only and no-subagent rules, What to Check, Calibration, Output Format and Critical Rules.
- **Two wording changes:**
  - The template's placeholder sections become a short list of what the dispatch prompt provides, with the `git diff` commands to run when there is no review package.
  - "Declined to judge" gets its own heading in the Output Format, before the Assessment. The template asks for the list but gives it no place in the report.

### What the dispatch passes

| Context                                                                       | When                                |
| ----------------------------------------------------------------------------- | ----------------------------------- |
| Description, plan or requirements, base and head SHAs                         | Always                              |
| Review package path, design and plan paths, Review Focus, and `Ruling:` lines | With a plan                         |
| The ledger's deferred-minor and parked lines                                  | `subagent-driven-development`, also |

### Files that change

- **`requesting-code-review/SKILL.md`:** step 2 dispatches `code-reviewer` with the context above and says not to name a model. The closing link to the template goes.
- **`requesting-code-review/code-reviewer.md`:** deleted.
- **`subagent-driven-development/references/final-review.md`:** dispatches `code-reviewer`.
- **`subagent-driven-development/SKILL.md`, Model Selection:** the final review uses `code-reviewer`, which sets its own model, and is the exception to "Always specify the model explicitly".
- **`using-superpowers/references/gemini-tools.md`:** Gemini can't load the agent, so the template row now says to pass the agent file's body plus the review context to `generalist`. `code-reviewer` leaves the list of `*-prompt.md` templates.
- **CLAUDE.md:** Correctness Review step 3 names the agent.
- **README:** a row for `.claude/agents/` in What's included.

## Verification

Dispatch the agent on a throwaway branch with a seeded defect: an API endpoint that doesn't validate its input. Check that:

- the report has every section, and reports the defect with `file:line`, what's wrong and why it matters
- the agent ran on `opus` and spawned no subagent
- the working tree, index, HEAD and branches are the same before and after

Then search the repo for references to the old template.

## Calls I Made

- The template's example report is dropped. It sat outside the prompt, so the reviewer never received it.
- "No references to `code-reviewer.md`" means the old template. Links to the new agent file share its name, and past feature documents stay as written.

## Left to the Builder

The exact wording of the edited lines, within the rules above.
