# The portal page shows a live API response when run locally

**Issue:** #15 (task 1.2 of #1)

**Branch:** `feature/15-portal-live-api-response`

**PHI, PII or money:** No. The only endpoint returns fixed text, and nothing is stored.

## Why

#16, #17 and later features need a page, an API and an automatic check that are known to work. This is the first application code in the repo.

## Goals

- The portal page shows "Hello from the DOWNS API", taken from the API's response.
- A new developer can run both parts from the README, with Docker or directly.
- Every pull request into `main` and push to `main` is checked, and a failing check blocks a merge.

## Not included

- Azure, publishing images and deployment, "Loading…" and the 60-second limit (#16).
- Logo, colors, fonts and shared layout (#17).
- Database, sign-in and shipment data (#2 and #3).
- End-to-end tests (#6), and architecture tests for modules.

## Constraints

- The page and API will be on different domains on Azure, so neither address can be fixed in the code.
- #16 deploys the image that the check builds, so changing the API's address must not need a new image.
- The API's Azure tier has little CPU time and memory, so the API stays thin.

## Approaches

How the page reaches the API:

| Approach                                 | Trade-off                                                                                                                                                        |
| ---------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| **Directly from the browser (chosen)**   | Matches #16 and the planned sign-in. The API must allow the page's address, and a wrong address setting breaks the page                                          |
| Through the page's web server            | One address for the browser and no cross-site rules. Every API call uses the page container's free allowance and may have to wake it, and #16 would need changes |
| API address fixed when the page is built | Least code, but each environment needs its own image                                                                                                             |

## Design

### Page (`/src/apps/operations-portal/web`)

- React, TypeScript and Vite, with Vitest tests beside the components.
- An "Operations Portal" heading, with the greeting or the friendly message and **Try again** button below it.
- The friendly message is shown for every failure: no connection, an error status or an unexpected reply. It never includes technical detail.
- **Try again** repeats the request without reloading the page. The message stays until the greeting arrives.
- Until the first answer arrives, only the heading shows. #16 adds "Loading…".
- Content fits a screen 375 pixels wide.
- The page reads the API's address from a small settings file served with it. In Docker, the container writes that file from an environment variable when it starts, and refuses to start if the variable is missing. For `npm run dev`, a checked-in copy holds the local address. Browsers must not cache the file.

### API (`/src/apps/operations-portal/api`)

- A .NET 10 project named `Downs.OperationsPortal.Api`, using minimal APIs rather than controllers, with one endpoint: `GET /api/greeting` returns `{ "message": "Hello from the DOWNS API" }`.
- The endpoint is explicitly marked as public. #2 adds sign-in and makes it required by default.
- Browser calls are allowed only from the page's address, which is a setting.
- Logging follows `CLAUDE.md`: the endpoint logs entry at Debug, default levels are set per environment, and ASP.NET Core's own request logs, which contain the URL, are turned off.

### Running locally

- The page uses port 5173 and the API port 5080, for both Docker and direct runs. Only one way can run at a time.
- `docker compose up` from the repo root builds and starts both.
- Node 26.15.1 is pinned once for local use and the workflow, and the Docker image uses the same version.

### Tests

| Kind         | Covers                                                                                                                                         |
| ------------ | ---------------------------------------------------------------------------------------------------------------------------------------------- |
| Page         | Greeting shown, no connection, error status, unexpected reply, **Try again** succeeding and failing                                            |
| API          | Greeting returned without sign-in, page's address allowed, any other address not allowed                                                       |
| Architecture | Reads the project files and fails if an app references another app or a library references an app. Example projects prove that it catches both |

The phone width, both ways of running, and the container's address setting are checked by hand and recorded in the pull request.

### Build-and-test check

- One workflow with one job runs on every pull request into `main` and every push to `main`, so it always reports a result.
- Formatting is not checked here. Prettier and CSharpier run only on changed files, just before they are staged.
- The .NET build, C# tests, TypeScript build and tests, and Docker image builds are skipped only for a pull request where every changed file is Markdown or under `docs/`. A push to `main` always runs them, so a documentation change merged after a failed build can't make `main` look tested.
- Deciding what to skip is a step inside the job. In a separate job, a failure there would make GitHub skip the build job and count it as passed.
- The workflow has read-only access to the repo and no secrets.
- After its first successful run, the repo owner makes the check required on `main`.

### Existing files

- The README gets steps for both ways to run the portal and its tests.
- The project context records how the page gets the API's address. Its setup item keeps only the deploy workflow and the required check, until each is done.

## Left to the builder

- File and component names inside each project, and test helper libraries.
- The web server and base images, as long as they are free and pinned.
