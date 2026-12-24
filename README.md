# DOWNS: Worldwide Shipper Demo

DOWNS (Dependable Overnight Worldwide Network Shipping) is a fictional worldwide shipper. This repo is a public demo of its internal and customer-facing systems.

All companies, people, addresses and shipments in it are synthetic.

## Status

In progress. The first release is the Operations Portal, where staff will search shipments, see a shipment's timeline and work a queue of shipment exceptions, such as delays and damage.

## How it is built

The portal will use React and TypeScript, with a .NET 10 API, hosted on Azure.

- [Project context](docs/references/project-context.md): what is being built, the architecture, and the decisions made so far
- [CLAUDE.md](CLAUDE.md): coding standards and the workflow that people and AI agents follow

## Credits and license

This repo is released under the MIT License, © 2026 David Derf. See [LICENSE](LICENSE).

It started from David Derf's AI-Assisted Development Starter Kit. Most of the skills in [.claude/skills/](.claude/skills/) are derived from [superpowers](https://github.com/obra/superpowers), © 2025 Jesse Vincent, used under the MIT License. See [.claude/skills/LICENSE](.claude/skills/LICENSE).
