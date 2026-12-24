# Branch Naming Design

**Issue:** #2 "Branches are named by work type and issue number"
**Branch:** `feature/2-branch-naming`

## Intent

Every branch the AI creates should say what kind of work it holds and which issue it delivers, so anyone reading a branch list (human or AI) can identify a short-lived branch and trace it back to its issue. Today only feature branches have a rule (named after the dated feature folder), and bug fixes, hotfixes, spikes and chores get whatever name the AI picks.

## Goals

- One default branch name pattern for all work: `<prefix>/<issue-number>-<slug>`, or `<prefix>/<slug>` for a `chore/` branch with no issue.
- Prefixes `feature/`, `bug/`, `hotfix/`, `spike/`, `chore/`, with meanings and issue-number rules as in issue #2.
- Slug: lowercase kebab-case, a few words from the issue title, ASCII letters, digits and hyphens only.
- The AI creates the branch before it writes the first file of the work: at the start of Design for features, at the start of Investigation for bugs and hotfixes.
- With no issue number for a feature, bug, hotfix or spike, the AI creates no branch and instead asks the human partner for the number or offers to file the issue.
- The human partner can override the name for any branch, and an explicitly named branch is used as given.
- The feature folder date is unambiguous: it is the day the feature's design starts, not the day its issue was filed. "First ideated" was read as the issue date.

## Non-goals

- Automated enforcement (CI checks, git hooks, branch protection).
- Renaming existing branches.
- Release branches, tagging, or branching a hotfix from anything other than `main`.
- A separate or faster workflow for hotfixes, spikes or chores. Hotfixes follow the Bug Fix workflow; spikes and chores get a branch name only.
- Changing the `docs/features/<YYYY-MM-DD>-<feature>/` folder pattern or renaming existing folders.

## Anti-goals

- The rule stated in several places that drift apart.
- Feature design and plan documents committed to `main` because the branch is created only at implementation.

## Approaches

- **A. The rule lives once, in CLAUDE.md (chosen).** A new Branch Naming section holds the whole convention; workflow steps and skills refer to it by name. It applies no matter which skill is in use, and changing it means editing one place.
- **B. The rule is copied into each skill that creates a branch.** Each skill reads on its own, but the copies drift apart, and work done outside a skill has no rule.

The human partner chose A because the convention applies regardless of which skills are being used.

## Design

- **CLAUDE.md, new Branch Naming section:** the pattern, the prefix table (use for, issue number required or optional), slug rules, creating the branch from `main` even when another branch is checked out, stopping to ask the human partner whether to stash or revert uncommitted changes before switching branches, the no-issue behavior, the human partner override (a name they give is used exactly as given, without asking them to confirm it), and a note that branch names no longer match feature folder names. Remove "Feature branches are named after the feature folder" from Documentation Layout. Reword the folder date from "dated the day it was first ideated" to the day the feature's design starts (the day the `brainstorming` skill begins it), not the day its issue was filed.
- **CLAUDE.md, New Feature workflow step 1 (Clarification):** always read the issue; with no issue, ask for the number or offer to file one with `writing-task-issues`.
- **CLAUDE.md, New Feature workflow step 2 (Design):** create the branch per Branch Naming before writing the design.
- **CLAUDE.md, Bug Fixes step 1 (Investigation):** create a `bug/` branch from `main` (`hotfix/` when the human partner says it is an urgent production bug) per Branch Naming before any edit. Hotfixes follow the same steps.
- **brainstorming skill:** before writing `design.md` in a software repo, if on `main`/`master`, create the branch per CLAUDE.md Branch Naming. The feature folder keeps its dated name. In "Where it goes", reword "the day the feature was first ideated" to match CLAUDE.md: the day its design starts, not the day its issue was filed.
- **executing-plans skill:** "Branch before your first edit" names the branch per CLAUDE.md Branch Naming instead of the feature folder; the example becomes `feature/42-export-visit-history`. Normally the branch already exists from Design.
- **writing-plans skill:** the plan header gains `**Issue:**` and `**Branch:**` lines, so the feature folder and its branch can be found from each other.
- **README.md, Project conventions:** branches are named by work type and issue number per CLAUDE.md.
- **using-git-worktrees:** when the work's branch already exists (created at Design), the worktree uses it: skip a native tool that can only make new branches, switch the main checkout to `main`, then `git worktree add <path> <branch>` without `-b`. Nested worktree folders from the `/` in names are acceptable.
- **subagent-driven-development branch guard:** same wording as executing-plans (the plan's **Branch:**, or a branch named per CLAUDE.md Branch Naming), replacing `<plan-file-basename>`.

## Left to the builder

- Exact wording and placement of the edits, matching each file's existing style.
- Whether the changed skills need pressure-scenario testing under the `writing-skills` process, and how much, to be decided in the plan.
