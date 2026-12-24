# AI-Assisted Development Starter Kit

A starter kit for building software responsively and collaboratively with [Claude Code](https://claude.com/claude-code) as a pair programmer, gated by the human partner. Copy it into a new project to get coding standards, a gated development workflow, and the agent skills that carry that workflow out.

The kit is tuned for a React/TypeScript frontend and a C# .NET backend handling protected health information (PHI). It assumes the human reviewing the work is responsible for it and needs to understand it.

## The idea

AI coding agents are fast, and their defaults lean toward autonomy: deciding ambiguities on their own, committing as they go, and running a whole plan without stopping. This kit takes the other side of that trade. The agent does the work, and the human approves each step before the next one starts:

1. **Design**: the agent asks questions, proposes approaches, and writes a design doc. The human approves it.
2. **Plan**: the agent writes a step-by-step implementation plan. The human approves it.
3. **Implement**: the agent builds one task at a time with test-driven development, stages the changes, and **stops**. The human reviews the staged diff, and the agent commits and pushes only after approval.
4. **Review**: a fresh reviewer agent reviews the whole branch. A second, adversarial reviewer then looks for how it breaks, and that review can't be skipped when the change touches PHI, PII or money. The human decides which findings get fixed, and each fix is reviewed and committed on its own; the rest become GitHub issues.
5. **Integrate**: merge the latest `main`, run a clean build and the tests, then open a pull request.

Bug fixes follow a shorter version of the same loop. The full workflow is in [CLAUDE.md](CLAUDE.md#project-workflow).

## What's included

| Path                                                                                                                                       | What it is                                                                                                                                                                 |
| ------------------------------------------------------------------------------------------------------------------------------------------ | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| [CLAUDE.md](CLAUDE.md)                                                                                                                     | Project instructions Claude Code loads every session: security rules for PHI, logging, code discipline and hygiene, formatting, testing, and the workflow                  |
| [.claude/skills/](.claude/skills/)                                                                                                         | Agent skills for each workflow stage (design, planning, execution, review, debugging, TDD), adapted from superpowers, plus the kit's own [project skills](#project-skills) |
| [.claude/agents/](.claude/agents/)                                                                                                         | Agents with their own instructions, model and tool limits. `code-reviewer` reviews the whole branch against its plan; `adversarial-code-reviewer` looks for how it breaks  |
| [.claude/settings.json](.claude/settings.json)                                                                                             | Loads the skills at session start, and blocks force-pushes and reading `.env`/secrets files                                                                                |
| [docs/features/](docs/)                                                                                                                    | One folder per feature (`<YYYY-MM-DD>-<feature>/`) holding its `design.md`, `plan.md`, and related files such as wireframes                                                |
| [docs/references/](docs/references/)                                                                                                       | Current reference material that isn't tied to one feature, such as OpenAPI specs                                                                                           |
| [.editorconfig](.editorconfig), [.prettierrc.json](.prettierrc.json), [dotnet-tools.json](dotnet-tools.json), [package.json](package.json) | Pinned formatting: CSharpier for C#, Prettier for TypeScript/JSON/Markdown                                                                                                 |
| [Directory.Build.props](Directory.Build.props)                                                                                             | Warnings as errors and nullable reference types for every .NET project                                                                                                     |
| [.gitattributes](.gitattributes)                                                                                                           | CRLF line endings, except shell scripts, which stay LF so they run under bash                                                                                              |

## Project skills

Skills written for this kit rather than taken from superpowers. They live in [.claude/skills/](.claude/skills/) with the others and load the same way.

| Skill                                                              | Use it to                                                                                                                                                                                    |
| ------------------------------------------------------------------ | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| [writing-bug-issues](.claude/skills/writing-bug-issues/SKILL.md)   | Write and publish a GitHub bug issue that says what happened, how to reproduce it and what should happen, without guessing at the cause                                                      |
| [writing-task-issues](.claude/skills/writing-task-issues/SKILL.md) | Write and publish a GitHub task issue (new or changed behavior, a spike, or tech debt) with examples and Given/When/Then acceptance criteria, as input to the Clarification and Design steps |

## How it was built

**[CLAUDE.md](CLAUDE.md) is hand-written.** The coding standards, security rules, and workflow come from my own practice, not from a generator. Claude Code helped tighten it: adding a commands section, the documentation layout, and a step-by-step correctness review.

**The skills are copied from [superpowers](https://github.com/obra/superpowers)** (v7.1.0) by Jesse Vincent, an open-source skills library for coding agents, and then modified. Copying them into the repo instead of installing the plugin means they can be changed to fit the workflow, and every project that starts from this kit gets the same version. The plugin is turned off in [.claude/settings.json](.claude/settings.json), and a session-start hook loads the local `using-superpowers` skill in its place.

Changes from upstream:

- **Human review gate per task.** `executing-plans` stages each task's changes and stops for review instead of committing and continuing on its own. `brainstorming` and `writing-plans` stage their documents instead of committing them.
- **Ask, don't rule.** When the spec and plan don't settle a question, the agent asks instead of deciding and recording its decision.
- **Reviews run by the workflow.** `executing-plans` no longer runs its own end-of-branch review. The workflow's correctness review step does it through `requesting-code-review`, which now dispatches the [`code-reviewer`](.claude/agents/code-reviewer.md) agent instead of filling a prompt template, has the human partner pick fix-or-defer, and files deferred findings as GitHub issues. The workflow's adversarial review then dispatches the [`adversarial-code-reviewer`](.claude/agents/adversarial-code-reviewer.md) agent, written for this kit, to look for how the branch breaks.
- **Inline execution only.** `writing-plans` hands off straight to `executing-plans`. `subagent-driven-development` stays because `executing-plans` uses its scripts.
- **Project conventions.** Documents go in `docs/features/<YYYY-MM-DD>-<feature>/`, dated the day design starts, branches are named by work type and issue number (see Branch Naming in CLAUDE.md), commit messages are one line, `#<issue> <bug|feature|task>: <summary>` (see Commit Messages in CLAUDE.md), and a GitHub Actions workflow and GitHub's linked-PR automation keep each issue's Status current (see Issue Status in CLAUDE.md).
- **Removed `diagnosing-superpowers`**, which bundles session transcripts into bug reports for upstream. That is a risk in a project that handles PHI.
- Skill cross-references renamed from `superpowers:<name>` to the local names.

These changes were made in a Claude Code session: Claude audited the skills against `CLAUDE.md`, found where they would bypass the review gates, and proposed edits. I reviewed and approved each change before it was made.

**The [project skills](#project-skills) are written for this kit** using the `writing-skills` process. Each one is tested before it ships: scenarios are run without the skill to record what agents do on their own, then again with it to confirm the skill fixes those failures.

## Using it

1. Copy this repository (or use it as a GitHub template) as the start of a new project.
2. Install [Claude Code](https://claude.com/claude-code) and open the project. The skills load automatically.
3. Adjust [CLAUDE.md](CLAUDE.md) for the project's stack and rules.
4. Start with a feature request. The `brainstorming` skill takes it from there.

Requirements: git, the [GitHub CLI](https://cli.github.com/) for issues and pull requests, bash (Git Bash on Windows) for the skill scripts, the .NET 10 SDK, and Node.js.

## Credits and license

This kit is released under the MIT License, © 2026 David Derf. See [LICENSE](LICENSE). That covers everything written for the kit, including the [project skills](#project-skills) and the changes made to the superpowers skills.

The other skills in [.claude/skills/](.claude/skills/) are derived from [superpowers](https://github.com/obra/superpowers), © 2025 Jesse Vincent, used under the MIT License. See [.claude/skills/LICENSE](.claude/skills/LICENSE).
