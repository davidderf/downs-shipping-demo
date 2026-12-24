# Portal Page With Live API Response Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use executing-plans to implement this plan task-by-task.

**Goal:** A React page shows a greeting from a .NET API, locally and in Docker, with every pull request built and tested.

**Architecture:** The browser calls the API directly. The page reads the API's address from `/config.js`, which its container writes at startup, and the API allows only the page's address (CORS). One workflow job always reports a result and skips the build steps for documentation-only changes.

**Tech Stack:** .NET 10 minimal APIs, xUnit v3, React 19, TypeScript 7, Vite 8, Vitest 5, Testing Library, nginx, Docker Compose, GitHub Actions

**Spec:** [design.md](design.md)

**Issue:** #15 "The portal page shows a live API response when run locally"

**Branch:** `feature/15-portal-live-api-response`

## Global Constraints

- Greeting: `Hello from the DOWNS API`
- Friendly message: `We're having trouble loading this page. Please try again in a few minutes.` with a **Try again** button and no technical details
- Page: `http://localhost:5173`. API: `http://localhost:5080`. Same for Docker and direct runs. Both containers listen on 8080 inside.
- Node `26.15.1` everywhere. .NET SDK 10, never 11. Pin exact versions of NuGet and npm packages.
- Zero warnings. Never log a URL, header or body.
- Run Prettier and CSharpier only on changed files, just before staging them. Never run them on the whole repo or in the workflow.
- No Azure, "Loading…", branding, database, sign-in, module or Playwright work.

## Review Focus

1. **Try again** selected twice quickly: only one request runs, and a slow failure can't replace a greeting (Task 3).
2. API address ends with `/`: the page still works (Task 3).
3. `/config.js` missing or broken: the friendly message, not a blank page (Task 3).
4. The API starts without the page's address: it stops with a message that names the setting (Task 1).
5. A code file moved into `docs/`: the full build still runs (Task 5).

---

### Task 1: Greeting API

**Files:**

- Create: `global.json` (SDK `10.0.100`, `rollForward: latestFeature`), `DOWNS.slnx`
- Create in `src/apps/operations-portal/api/`: `Downs.OperationsPortal.Api.csproj`, `Program.cs`, `appsettings.json`, `appsettings.Development.json`, `Properties/launchSettings.json`
- Test in `tests/Downs.OperationsPortal.Api.Tests/`: `Downs.OperationsPortal.Api.Tests.csproj`, `Integration/GreetingEndpointTests.cs`

**Interfaces:**

- Produces: `GET /api/greeting` returning `{ "message": string }`, and the required setting `PortalOrigin` (the page's address)

- **Step 1: Create the solution and both projects.** The API is an empty `Microsoft.NET.Sdk.Web` project. Test packages: `xunit.v3` 4.0.4, `xunit.runner.visualstudio` 4.0.2, `Microsoft.NET.Test.Sdk` 18.13.0, `Microsoft.AspNetCore.Mvc.Testing` 10.0.16.
- **Step 2: Write the failing tests** with `WebApplicationFactory<Program>` and `PortalOrigin` set to `http://localhost:5173`:

| Test                                       | Asserts                                                                                                                                  |
| ------------------------------------------ | ---------------------------------------------------------------------------------------------------------------------------------------- |
| `Greeting_WithoutSignIn_ReturnsGreeting`   | 200, and `message` equals `Hello from the DOWNS API`                                                                                     |
| `Greeting_FromPortalOrigin_IsAllowed`      | `Access-Control-Allow-Origin` equals `http://localhost:5173`                                                                             |
| `Greeting_FromOtherOrigin_IsNotAllowed`    | With `Origin: https://other.example.com`, that header is absent                                                                          |
| `Startup_WithoutPortalOrigin_Fails`        | With an empty setting, startup throws `InvalidOperationException` whose message contains `PortalOrigin`                                  |
| `Greeting_LogsEntryAtDebug_AndNeverTheUrl` | Request `/api/greeting?marker=do-not-log`. A capturing logger has the Debug entry `Getting greeting`, and no entry contains `do-not-log` |

- **Step 3: Run** `dotnet test`. Expected: all five fail.
- **Step 4: Implement `Program.cs`.** Map the endpoint with `MapGet` and mark it `AllowAnonymous()`. Use one default CORS policy with only `PortalOrigin`.
- **Step 5: Add settings.** `appsettings.json`: default log level `Warning`. `appsettings.Development.json`: default `Debug`, `Microsoft.AspNetCore` `Warning`, and `PortalOrigin` `http://localhost:5173`. `launchSettings.json`: one `http` profile on port 5080, Development, no browser launch.
- **Step 6: Run** `dotnet build` and `dotnet test`. Expected: zero warnings, five pass. Start the API with `dotnet run --project src/apps/operations-portal/api` and check that `curl http://localhost:5080/api/greeting` returns the greeting.
- **Step 7: Format the changed files, stage by path and stop for review.** Commit: `#15 feature: Add greeting API`

### Task 2: Architecture tests

**Files:**

- Create in `tests/Architecture.Tests/`: `Downs.Architecture.Tests.csproj`, `ProjectReferenceRules.cs`, `ProjectReferenceRulesTests.cs`
- Modify: `DOWNS.slnx`

**Interfaces:**

- Produces: `static IReadOnlyList<string> ProjectReferenceRules.FindViolations(string repositoryRoot)`, with one message per broken rule naming both projects

- **Step 1: Write the failing tests.** Each example writes small `.csproj` files to a temporary folder, using backslashes in `ProjectReference` as Visual Studio does:

| Test                                         | Asserts                                                                     |
| -------------------------------------------- | --------------------------------------------------------------------------- |
| `AppReferencingAnotherApp_IsAViolation`      | One violation, for `operations-portal/api` referencing `tracking-processor` |
| `LibraryReferencingAnApp_IsAViolation`       | One violation, for `lib/shared` referencing `operations-portal/api`         |
| `AppReferencingALibrary_IsAllowed`           | No violations                                                               |
| `ProjectsInTheSameApp_MayReferenceEachOther` | No violations                                                               |
| `ThisRepository_FollowsTheRules`             | The API project is found, and the real repo has no violations               |

- **Step 2: Run** `dotnet test tests/Architecture.Tests`. Expected: FAIL.
- **Step 3: Implement `FindViolations`.** Read every `.csproj` under `src/` as XML. An app is the first folder under `src/apps`, and a library is anything under `src/lib`. Convert `\` to `/` before resolving paths, so it also works on Linux.
- **Step 4: Run** `dotnet test`. Expected: all pass, zero warnings.
- **Step 5: Format the changed files, stage and stop for review.** Commit: `#15 feature: Add architecture tests for app and library references`

### Task 3: Portal page

**Files:**

- Create: `.nvmrc` (`26.15.1`)
- Create in `src/apps/operations-portal/web/`: `package.json`, `package-lock.json`, `tsconfig.json`, `vite.config.ts`, `index.html`, `public/config.js`
- Create in its `src/`: `main.tsx`, `App.tsx`, `App.css`, `greetingApi.ts`
- Test in its `src/`: `App.test.tsx`, `greetingApi.test.ts`, `testSetup.ts`

**Interfaces:**

- Consumes: `GET /api/greeting` (Task 1)
- Produces: `/config.js` setting `window.downsConfig = { apiBaseUrl: string }`, `fetchGreeting(): Promise<string>`, and the npm scripts `dev`, `build` (type check, then Vite) and `test` (`vitest run`)

- **Step 1: Create the project** with `react` and `react-dom` 19.3.1, `vite` 8.4.6, `@vitejs/plugin-react` 6.4.0, `typescript` 7.1.2 (strict), `vitest` 5.1.2, `jsdom` 31.3.0, `@testing-library/react` 16.3.3, `@testing-library/dom` 10.x, `@testing-library/user-event` 14.6.15, `@testing-library/jest-dom` 8.0.0, and the React type packages. Vite uses port 5173 with `strictPort`, because the API would refuse a page on any other port.
- **Step 2: Write the failing `greetingApi` tests** with a fake `fetch`:
  - Base addresses `http://localhost:5080` and `http://localhost:5080/` both request `http://localhost:5080/api/greeting`.
  - It rejects on status 500, a 200 HTML body, `{}`, `{ "message": 5 }`, and when `window.downsConfig` is missing.
- **Step 3: Write the failing `App` tests:**
  - The "Operations Portal" heading and the greeting from the response are shown.
  - No connection, and status 500, each show the exact friendly message and **Try again**. The page doesn't contain `500` or the error's text.
  - **Try again** succeeding replaces the message with the greeting. **Try again** failing leaves the message showing.
  - While a retry is waiting, the message stays and the button is disabled, so a second click sends no request.
- **Step 4: Run** `npm test` in the web folder. Expected: FAIL.
- **Step 5: Implement.** `index.html` loads `/config.js` before the app. The message uses `role="alert"`. On failure, log a console warning with the error type only.
- **Step 6: Run** `npm test` and `npm run build`. Expected: all pass, no warnings.
- **Step 7: Check in a browser** with `dotnet run` and `npm run dev`: greeting; API stopped, then the message; API back and **Try again**, then the greeting without a reload; a text edit appears by itself; nothing scrolls sideways at 375 pixels wide, for both the greeting and the message.
- **Step 8: Format the changed files, stage and stop for review.** Commit: `#15 feature: Add portal page that shows the API greeting`

### Task 4: Docker and README

**Files:**

- Create: `compose.yaml`, `.dockerignore`, `src/apps/operations-portal/api/Dockerfile`
- Create in `src/apps/operations-portal/web/`: `Dockerfile`, `.dockerignore`, `nginx.conf`, `write-config.sh`
- Modify: `README.md`

**Interfaces:**

- Consumes: `PortalOrigin` (Task 1), `/config.js` (Task 3)
- Produces: the web container's required `API_BASE_URL` variable, and compose services `web` and `api`

- **Step 1: Add the API image.** Build from the repo root so `Directory.Build.props` applies. Use `mcr.microsoft.com/dotnet/sdk:10.0.405` to build and `aspnet:10.0.16` to run, as the image's non-root user.
- **Step 2: Add the page image.** Build with `node:26.15.1-alpine` and `npm ci`, and serve with `nginxinc/nginx-unprivileged:1.30.6-alpine`. Send `Cache-Control: no-store` for `/config.js` and `no-cache` for `index.html`.
- **Step 3: Add `write-config.sh`**, run by the nginx image at startup. If `API_BASE_URL` doesn't match `^https?://[A-Za-z0-9.:-]+/?$`, print an error naming the variable and exit 1. Otherwise write `/config.js`.
- **Step 4: Add `compose.yaml`** with ports `5173:8080` and `5080:8080`, `API_BASE_URL=http://localhost:5080` and `PortalOrigin=http://localhost:5173`.
- **Step 5: Check.** The page image without `API_BASE_URL` exits with an error naming it. With `https://api.example.com`, `/config.js` contains that address and is not cached.
- **Step 6: Update the README** with prerequisites, both ways to run, the test commands, and these notes: open `localhost`, not `127.0.0.1`, and run only one way at a time.
- **Step 7: Check from a fresh clone.** Clone the branch with the staged changes applied into the scratchpad, run `docker compose up` there, and check the greeting, then the message with `api` stopped, then **Try again** with it back. Follow the README's direct steps too. Remove only the containers and images this created.
- **Step 8: Format the changed files, stage and stop for review.** Commit: `#15 feature: Run the portal with Docker Compose`

### Task 5: Build-and-test check

**Files:**

- Create: `.github/workflows/build-and-test.yml`, `.github/scripts/needs-build.sh`, `.github/scripts/needs-build.test.sh`
- Modify: `docs/references/project-context.md`

**Interfaces:**

- Consumes: the commands from Tasks 1 to 4
- Produces: the check named `build-and-test`, and `needs-build.sh`, which reads changed paths on stdin and prints `true` or `false`

- **Step 1: Write the failing script test**, in the style of `status-for-event.test.sh`:

| Changed paths                                    | Prints  |
| ------------------------------------------------ | ------- |
| `README.md` and `docs/a.png`                     | `false` |
| `README.md` and `src/App.tsx`                    | `true`  |
| `.github/workflows/build-and-test.yml`           | `true`  |
| `src/docs/a.cs`                                  | `true`  |
| `src/a.cs` and `docs/a.cs` (a move between them) | `true`  |
| none                                             | `true`  |

- **Step 2: Run** `bash .github/scripts/needs-build.test.sh`. Expected: FAIL. Implement the script, then run it again. Expected: PASS.
- **Step 3: Add the workflow.** Triggers: `pull_request` into `main` and `push` to `main`, without path filters. Permissions: `contents: read`. One job, `build-and-test`, using `actions/checkout@v7` with full history, `actions/setup-node@v7` (`.nvmrc`) and `actions/setup-dotnet@v6` (`global.json`).
  1. Always: run the script test.
  2. Always: list changed files with `git diff --name-only --no-renames` from the base commit, and pass them to the script. A failure here fails the job. If there is no usable base commit, run everything.
  3. When the script prints `true`: fail if the page's Dockerfile and `.nvmrc` have different Node versions, then `dotnet build`, `dotnet test`, the page's `npm ci`, `npm test` and `npm run build`, and `docker compose build`.
- **Step 4: Update the project context.** Add a decision: the page reads the API's address when its container starts, so one image works everywhere. Change the setup item to the deploy workflow and requiring `build-and-test` on `main`.
- **Step 5: Run every workflow command locally.** Expected: all pass.
- **Step 6: Format the changed files, stage and stop for review.** Commit: `#15 feature: Add build-and-test check`

---

## After the tasks

The Correctness Review, Adversarial Review, merge from `main`, final build and pull request follow steps 5 to 9 of the New Feature workflow in `CLAUDE.md`. They are not tasks in this plan. The Correctness Review starts by running the closing checks below that don't need a pull request.

## Closing checks

- `dotnet clean`, `dotnet build` and `dotnet test`, then the page's `npm test` and `npm run build`: zero warnings, all pass.
- The manual results from Tasks 3 and 4 are in the pull request description.
- `build-and-test` passes on the pull request.

## Requiring the check on `main`

1. After the check first passes on the pull request, ask the repo owner to approve a ruleset that requires `build-and-test` on `main`, or to add it in GitHub's settings.
2. The workflow has to be on `main` before other pull requests can prove the rule. After the merge, and with the owner's approval, open two throwaway pull requests: a documentation-only one that can be merged, and one with a failing test that is blocked. Close both without merging, and record the results on #15.
