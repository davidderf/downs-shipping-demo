# DOWNS: Worldwide Shipper Demo

DOWNS (Dependable Overnight Worldwide Network Shipping) is a fictional worldwide shipper. This repo is a public demo of its internal and customer-facing systems.

All companies, people, addresses and shipments in it are synthetic.

## Status

In progress. The first release is the Operations Portal, where staff will search shipments, see a shipment's timeline and work a queue of shipment exceptions, such as delays and damage.

## How it is built

The portal will use React and TypeScript, with a .NET 10 API, hosted on Azure.

- [Project context](docs/references/project-context.md): what is being built, the architecture, and the decisions made so far
- [CLAUDE.md](CLAUDE.md): coding standards and the workflow that people and AI agents follow

## Run it locally

Both ways open the portal at <http://localhost:5173>, with its API at <http://localhost:5080>. They use the same ports, so stop one before you start the other. Use `localhost`, not `127.0.0.1`, because the API only accepts calls from that address.

### With Docker

You need [Docker](https://docs.docker.com/get-started/get-docker/) with Docker Compose. From the repo root:

```shell
docker compose up
```

After changing code, use `docker compose up --build`. Press Ctrl+C to stop.

### Without Docker

This way shows changes to the page's code as you save them. You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and the [Node](https://nodejs.org/) version in [.nvmrc](.nvmrc).

1. Start the API from the repo root:

   ```shell
   dotnet run --project src/apps/operations-portal/api
   ```

2. In a second terminal, start the page:

   ```shell
   cd src/apps/operations-portal/web
   npm ci
   npm run dev
   ```

### Run the tests

- C#: `dotnet test` from the repo root
- TypeScript: `npm ci`, then `npm test`, in `src/apps/operations-portal/web`

## Credits and license

This repo is released under the MIT License, © 2026 David Derf. See [LICENSE](LICENSE).

It started from David Derf's AI-Assisted Development Starter Kit. Most of the skills in [.claude/skills/](.claude/skills/) are derived from [superpowers](https://github.com/obra/superpowers), © 2025 Jesse Vincent, used under the MIT License. See [.claude/skills/LICENSE](.claude/skills/LICENSE).

The portal's fonts, Nunito and Inter, are used under the SIL Open Font License. See the [Nunito license](src/apps/operations-portal/web/public/font-licenses/nunito-LICENSE.txt) and the [Inter license](src/apps/operations-portal/web/public/font-licenses/inter-LICENSE.txt).
