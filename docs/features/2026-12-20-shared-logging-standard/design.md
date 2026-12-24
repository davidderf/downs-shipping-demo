# Shared Logging Standard

- **Issue:** #8
- **Branch:** `feature/8-shared-logging-standard`
- **PHI, PII or money:** No. This changes CLAUDE.md only, and all examples are synthetic. The rules it adds govern how later code keeps PHI, PII and other sensitive data out of logs.

## Intent

Agents and developers each decide alone what to log and at which level. A shared standard in CLAUDE.md lets a human partner trace a production problem by its identifiers, lets alerting rely on log levels, and keeps sensitive data out of the logs. In this design, sensitive data means PHI, PII, secrets, credentials, and other sensitive data.

## Goals

- CLAUDE.md has one Logging section that covers everything in issue #8: purpose, no sensitive data, readable messages with identifiers, structured logging, log levels, exceptions, and default levels per environment.
- An Error means something failed, so it is safe to alert on.
- One failure is logged as one exception, not once per layer.

## Non-Goals

- Choosing a logging library, backend or frontend.
- Log sinks, retention, alert rules, dashboards, and correlation or trace IDs.
- Application code, configuration files or analyzers. The repo has no application code yet.

## Anti-Goals

- The same rule stated in two places that can drift apart.
- A clean message template that still leaks sensitive data through the exception object.

## Constraints

- Production defaults to Warning, as the issue specifies. Lowering it helps only with later occurrences: the Debug and Information logs for the original failure were never written.

## Approaches

- **A. One Logging section in CLAUDE.md (chosen).** It is loaded in every session, so it applies whichever skill or agent is writing code. It makes CLAUDE.md longer.
- **B. A short rule in CLAUDE.md that points to a file in `docs/references/`.** CLAUDE.md stays shorter, but an agent that doesn't open the file misses the standard.
- **C. Enforce it with analyzers and lint rules.** This could catch string interpolation, but not a wrong level or sensitive data in a value, and there is no code to check yet.

The human partner approved A.

## Design

### Security section

- The "NEVER log PHI" line moves to the Logging section and is extended to PII, secrets, credentials, and other sensitive data. Security keeps a one-line pointer to it.
- The "NEVER leak PHI" line stays as it is.

### Logging section, placed after Security

- **Purpose:** troubleshooting and observability (alerting).
- **No sensitive data:** never log PHI, PII, secrets, credentials, or other sensitive data, through any logger, `console.log` or error message. Log identifiers that a human partner with the right access can look up. For routes, log the pattern (`/appointments/:id`), not the URL. Never log request or response bodies. For a credential, or a header that could carry sensitive data, log only whether it is present and as expected, never any part of its value.
- **Framework and library logs:** they follow the same rules. Filter or turn off any that could write sensitive data (e.g., EF Core's `SaveChangesFailed` event, ASP.NET Core's unhandled exception log, and its request path, including the `RequestPath` scope). This costs some built-in diagnostics.
- **Messages:** written for a human partner, with the identifiers that matter. Use templates with named placeholders, never interpolation or concatenation.
- **Levels:**

  | Level       | Use for                                                                                                                                                                                                                                                        |
  | ----------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
  | Debug       | The happy path in detail. Backend: entry and successful exit of public methods at the edges of the system (controllers/endpoints, services, handlers, external client calls), not private helpers or simple getters. Frontend: route changes and user actions. |
  | Information | The happy path at a high level, decisions that change the flow, and expected outcomes that end it early (e.g., not found, invalid input, request cancelled by the caller).                                                                                     |
  | Warning     | Unexpected errors or events that the code recovers from, including a caught exception, such as an SMS timeout that falls back to email.                                                                                                                        |
  | Error       | Exceptions the code does not recover from, and critical errors that stop the flow and return early. Never an expected outcome.                                                                                                                                 |

- **Exceptions:**
  - Pass the exception object to the logger with a message that says in plain language what the code was trying to do and includes the identifiers. This applies at Warning and at Error. Never log only `ex.Message` or text built from it.
  - Log each exception once, where it is handled. Code that rethrows does not log it.
  - Never put sensitive data in the message of an exception we throw, and never turn on EF Core's sensitive data logging.
  - When an exception, or any exception inside it, could contain sensitive data, or you can't tell, log the exception types, field name if available, source file and line number from the stack trace if available, and our identifiers instead of the object. This includes our own exceptions that wrap a library's (e.g., a database error that quotes a duplicate value, an HTTP client error that carries the request). Take the file and line from the first stack frame in our own code. In these cases, never log any exception message, the stack trace as text or `ex.ToString()`: all can include sensitive data.
- **Default minimum level:** Debug for local development, Information for deployed non-production, Warning for production. Configuration can lower it in production for troubleshooting.
- **Examples:** a short table of good and not-allowed log statements, with synthetic values, taken from the issue.

### Differences from issue #8

The human partner approved all of these. Where the issue and this design disagree, this design applies.

| Issue #8                                            | This design                                                                                                                                                                           |
| --------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Every exception is logged at Error                  | A recovered exception is logged at Warning                                                                                                                                            |
| The exception object is always passed to the logger | The type, field name if available, source file and line number from the stack trace if available, and our identifiers are logged instead when the object could contain sensitive data |
| Logs never contain PHI or PII                       | Logs never contain PHI, PII, secrets, credentials, or other sensitive data                                                                                                            |

## Testing

Agents write sample backend and frontend code from the same prompts with and without the section, and the results are compared against the issue's acceptance criteria. The scenarios include an SMS timeout with an email fallback, an exception rethrown through two layers, and a duplicate-value database error. Prompts and results go in `scenarios.md` in this folder.

## Left to the Builder

- Exact wording of the section, matching the style of CLAUDE.md.
- Which examples from the issue to keep.
