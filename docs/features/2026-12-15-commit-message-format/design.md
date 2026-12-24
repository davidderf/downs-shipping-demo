# Commit Message Format Design

**Issue:** #5 "Commit messages follow a one-line `<issue #> <bug|feature|task>: <summary>` format"
**Branch:** `feature/5-commit-message-format`

## Intent

Commit messages today are written in different, ad hoc styles, which makes history hard to scan and hard to trace back to issues. Every AI-drafted commit message should be one line in a standard `<issue #> <type>: <summary>` format, and every AI-written PR should list its commits so the history can still be audited after a squash merge.

## Goals

- Every AI-drafted commit message, including suggested messages at review gates and commits made by subagents, is exactly one line: `#<issue> <type>: <summary>`, or `<type>: <summary>` when the commit doesn't tie to an issue.
- Types: `bug` (fixes a bug, including one found in a feature still being implemented), `feature` (adds functionality to the code base), `task` (anything else, such as refactoring, removing dead code, and changes to docs, skills or CLAUDE.md).
- AI commits carry no body and no trailer, not even `Co-Authored-By:`.
- Merge commits (merging `main` into a feature branch) keep git's default message.
- Every AI-written PR description has a `## Commits` section listing each non-merge commit subject on the branch, oldest first. The `🤖 Generated with Claude Code` footer stays.
- The format is documented as strongly recommended, but not enforced, for human partners.

## Non-goals

- Enforcing the format on human commits (commit-msg hooks, CI checks).
- Messages of GitHub-generated PR merge commits and squash-merge commits.
- Rewriting existing commit history.
- PR title format.

## Anti-goals

- The rule stated in several places that drift apart.
- A commit path (such as a subagent implementer) left out of the rule, so its commits keep the old style.

## Approaches

- **A. The rule lives once, in CLAUDE.md (chosen).** A new Commit Messages section holds the whole convention; workflow steps and skills refer to it. Same choice as branch naming (#2).
- **B. The rule is copied into each skill that writes a commit or PR.** Each skill reads on its own, but the copies drift apart, and commits made outside a skill have no rule.

The human partner chose A.

## Design

- **CLAUDE.md, new Commit Messages section:** the format, the three types with their definitions (`task` explicitly covers docs, skills and CLAUDE.md changes), the no-body/no-trailer rule stated explicitly as overriding the harness's default `Co-Authored-By:` attribution, merge commits keep git's default message, the examples from issue #5, and a statement that the format is strongly recommended but not enforced for human partners.
- **CLAUDE.md, Pull Request step of both workflows:** the PR description has a `## Commits` section listing non-merge commit subjects oldest first, built from `git log --no-merges --reverse --format=%s $(git merge-base main HEAD)..HEAD`.
- **writing-plans skill:** the sample suggested message `add specific feature` becomes a message in the new format, e.g. `#42 feature: Add visit history export`, with a pointer to CLAUDE.md Commit Messages.
- **executing-plans skill:** the review gate's suggested commit message follows CLAUDE.md Commit Messages.
- **subagent-driven-development implementer prompt:** "Commit your work" follows CLAUDE.md Commit Messages.
- **finishing-a-development-branch skill:** Option 2 (Push and Create PR) adds the `## Commits` section to the PR description, alongside the existing "Deferred items".
- **README.md, Project conventions:** one line saying commit messages follow the CLAUDE.md format.
- **This branch:** its own commits already use the new format.

## Left to the builder

- Exact wording and placement of the edits, matching each file's existing style.
- Whether the changed skills need pressure-scenario testing under the `writing-skills` process, and how much, to be decided in the plan.
