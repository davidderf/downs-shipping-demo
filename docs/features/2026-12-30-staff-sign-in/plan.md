# Staff Sign-in Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use executing-plans to implement this plan task-by-task.

**Goal:** Staff sign in to and out of the Operations Portal, and nobody else can reach the page or the API.

**Architecture:** The `Users` module owns accounts, passwords and sessions. A new library, `/src/lib/sign-in`, owns the sign-in page, the OAuth addresses and the "closed by default" rule, and the Operations API runs it. The React page keeps tokens in memory and goes through the API's address on a refresh.

**Tech Stack:** .NET 10, OpenIddict 7.10.1, ASP.NET Core Identity and EF Core 10.0.16, SQL Server in Docker, React 19, `oidc-client-ts` 3.5.0, Terraform 1.17.3

**Spec:** [design.md](design.md)

**Issue:** #32 "Staff can sign in to and out of the portal"

**Branch:** `feature/32-staff-sign-in`

## Global Constraints

- Access token 5 minutes. Refresh token 30 minutes, replaced at each use, with OpenIddict's default 30 seconds of reuse. Session at most 30 minutes since its last renewal and 8 hours since the password was entered.
- Exact messages:
  - "Username or password is incorrect."
  - "We're having trouble signing you in. Please try again in a few minutes."
  - "The password was not changed. Check the username, and that the password has 12 to 128 characters."
- 5 wrong passwords in a row lock an account for 15 minutes.
- Usernames: 1 to 50 letters, digits, `.`, `-` and `_`, in any case. First and last names: 1 to 100 characters each, both required. Passwords: 12 to 128 characters, no other rules.
- Never log, or put in a web address: usernames, names, passwords, tokens, codes, cookies or keys. The one exception is the ID token in the sign-out address, which holds only internal IDs and times.
- `TimeProvider` supplies the time in all our code, so tests control it.
- No source file sits in the root of the `Users` module or the sign-in library, only the project file. Folders: `Handlers` (the work), `Models` (what goes in and out), `Extensions` (setup at startup), and `Database` in the module. The library also has `Endpoints`, `Middleware` and `Pages`. Namespaces follow the folders.
- Library code never mentions the Operations Portal. The host supplies its name, page address, client ID, API audience and look.
- Colors and fonts stay defined once, in the web's `theme.css`.
- No timer or health check may call the database.
- Test data is obviously fake: `pat.example`, "Pat Example".
- Pin exact versions. Zero warnings. Format only changed files.
- The agent never installs tools on the owner's computer, reads a `.env` file, or runs commands that change Azure. It gives the command and waits.

Setting names, used by several tasks. In Key Vault, `:` becomes `--`:

| Setting                                     | Value                                                              |
| ------------------------------------------- | ------------------------------------------------------------------ |
| `SignIn:SigningKey`, `SignIn:EncryptionKey` | RSA private key, 3072 bits, PKCS#8, base64 on one line             |
| `Accounts:ApiKey`                           | 32 random bytes, base64                                            |
| `ConnectionStrings:Downs`                   | Live: managed identity and no password. Local: the Docker database |
| `KeyVault:Address`                          | Live only. When it's missing, Key Vault isn't used                 |
| `KeyVault:IdentityClientId`                 | Live only. The API identity's client ID                            |

## Review Focus

1. The device's clock is hours wrong: the person still gets a normal session, not an immediate sign-out or a redirect loop (Task 9).
2. The sign-in button is selected twice, or the form is sent again after Back: the person ends up signed in, with no error page (Task 6).
3. A phone adds a space after the username, or a password starts or ends with a space: the username is trimmed, and the password is used exactly as typed (Task 4).
4. The sign-in page stays open for a day before it is used: signing in still works (Task 6).
5. A name has accents, an apostrophe or no Latin letters, such as "Zoë O'Example": it is stored and shown correctly (Tasks 3 and 9).

---

### Task 1: Check the redirect in real browsers

Throwaway, kept outside the repo. A tiny page at `http://localhost:5173` sends the browser to `http://127.0.0.1:5080`, which sets an `HttpOnly`, `SameSite=Lax` cookie and returns.

- **Step 1: The agent writes and starts it.**
- **Step 2: The owner opens it** in Chrome, Edge and Firefox, then refreshes and opens a second tab.

Expected in each browser: the second visit reports that the cookie arrived. If one fails, stop and return to the design. Nothing is committed.

### Task 2: Tables for names, sessions and OpenIddict

**Files:**

- Create in `src/lib/modules/Users/Database/`: `Models/Session.cs`, a generated migration `AddSignIn`
- Modify: `Models/User.cs`, `UsersDbContext.cs`, `Downs.Modules.Users.csproj` (`OpenIddict.EntityFrameworkCore` 7.10.1)
- Test: `tests/Downs.Modules.Users.Tests/Integration/UsersMigrationTests.cs`

**Interfaces:**

- Produces:
  - `User.FirstName`, `User.LastName`: required, at most 100 characters
  - `Session`: `Guid Id`, `Guid UserId`, `DateTimeOffset PasswordEnteredAt`, `DateTimeOffset LastRenewedAt`, `DateTimeOffset? EndedAt`, `string SecurityStamp`
  - `UsersDbContext.Sessions`. `CreateOptions` also adds OpenIddict's entities with `UseOpenIddict<Guid>()`

- **Step 1: Change the failing tests.** The expected tables gain `users.Sessions` and OpenIddict's four. `Migrate_Twice_ChangesNothing` expects two history rows. Add `Migrate_FromCreateUsers_AddsOnly`: apply `CreateUsers`, then the rest, and every earlier column still exists.
- **Step 2: Run** `dotnet test tests/Downs.Modules.Users.Tests`. Expected: FAIL.
- **Step 3: Implement**, then `dotnet ef migrations add AddSignIn --project src/lib/modules/Users --output-dir Database/Migrations`. Read the result: it must only add, and only in `users`.
- **Step 4: Run** again. Expected: PASS.
- **Step 5: Format, stage and stop for review.** Commit: `#32 feature: Add tables for names, sessions and sign-in tokens`

### Task 3: Create accounts and set passwords

**Files:**

- Create in `src/lib/modules/Users/`: `Handlers/AccountsHandler.cs`, `Models/NewAccount.cs`, `Models/CreateAccountResult.cs`, `Extensions/UsersModuleExtensions.cs`
- Test: `tests/Downs.Modules.Users.Tests/Integration/AccountsHandlerTests.cs`

**Interfaces:**

- Produces:
  - `static IServiceCollection AddUsersModule(this IServiceCollection services, string connectionString)`: the context, Identity's `UserManager` with the rules above, OpenIddict's EF Core stores, and the classes below
  - `record NewAccount(string? Username, string? FirstName, string? LastName, string? Password)`
  - `record CreateAccountResult(Guid? UserId, bool IsUsernameTaken, IReadOnlyDictionary<string, string[]> Problems)`. The keys are `username`, `firstName`, `lastName` and `password`
  - `AccountsHandler.CreateAsync(NewAccount account, CancellationToken cancellationToken) : Task<CreateAccountResult>`
  - `AccountsHandler.SetPasswordAsync(string? username, string? password, CancellationToken cancellationToken) : Task<bool>`: false for an unknown username or a password that breaks the rules

- **Step 1: Write the failing tests** on SQL Server in Docker:

| Test                                               | Asserts                                                                                                                                                   |
| -------------------------------------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `Create_ValidAccount_StoresItWithAHashedPassword`  | The row has the names, and its hash doesn't contain the password                                                                                          |
| `Create_AccentedName_IsStoredUnchanged`            | "Zoë" and "O'Example"                                                                                                                                     |
| `Create_UsernameInAnotherCase_IsTaken`             | `PAT.EXAMPLE` after `pat.example`: `IsUsernameTaken`, and the first account is unchanged                                                                  |
| `Create_SameUsernameAtTheSameMoment_KeepsOne`      | Two parallel calls: one succeeds, the other is taken and doesn't throw                                                                                    |
| `Create_InvalidValue_NamesTheProblem`              | Each value missing, blank or too long, an 11-character and a 129-character password, and usernames `pat@example.com` and `pat example`. Nothing is stored |
| `Create_PasswordOf12Letters_IsAccepted`            | No symbol, number or capital needed                                                                                                                       |
| `SetPassword_LockedAccount_UnlocksIt`              | New hash, no lock, wrong-password count 0, and a new security stamp                                                                                       |
| `SetPassword_UnknownUsernameOrBadPassword_IsFalse` | False for an unknown username and for 11 characters. Nothing changes                                                                                      |

- **Step 2: Run** them. Expected: FAIL.
- **Step 3: Implement.** Setting a password changes the hash, stamp, lock and count in one save. A duplicate that only the database's unique index catches is logged at Warning, without the exception object.
- **Step 4: Run** again. Expected: PASS.
- **Step 5: Format, stage and stop for review.** Commit: `#32 feature: Add creating accounts and setting passwords`

### Task 4: Check passwords and lock accounts

**Files:**

- Create in `src/lib/modules/Users/`: `Handlers/PasswordCheckHandler.cs`, `Models/CheckedUser.cs`
- Test: `tests/Downs.Modules.Users.Tests/Integration/PasswordCheckHandlerTests.cs`

**Interfaces:**

- Produces:
  - `record CheckedUser(Guid UserId, string SecurityStamp)`
  - `PasswordCheckHandler.CheckAsync(string? username, string? password, CancellationToken cancellationToken) : Task<CheckedUser?>`: null for every kind of refusal

- **Step 1: Write the failing tests:**

| Test                                         | Asserts                                                                                           |
| -------------------------------------------- | ------------------------------------------------------------------------------------------------- |
| `Check_CorrectPassword_ReturnsTheUser`       | Also for `Pat.Example` and `pat.example` followed by a space                                      |
| `Check_PasswordWithSpacesAtTheEnds_IsExact`  | Works as typed, and is refused when trimmed                                                       |
| `Check_WrongUnknownOrEmpty_ReturnsNull`      | A wrong password, an unknown username, and missing values                                         |
| `Check_FiveWrong_LocksFor15Minutes`          | The correct password is refused just before 15 minutes and accepted at 15 minutes                 |
| `Check_FourWrongThenCorrect_RestartsCount`   | One more wrong password doesn't lock                                                              |
| `Check_WrongPasswordsTogether_AllCount`      | 5 parallel wrong passwords lock the account                                                       |
| `Check_AccountLocks_LogsOneWarningWithTheId` | One Warning with the user ID. No entry at any level contains the username, a name or the password |

- **Step 2: Run** them. Expected: FAIL.
- **Step 3: Implement** with Identity's `UserManager`. Its saves fail when another request changed the user first, and by default that wrong password isn't counted. So reload the user, check the lock again and repeat, at most 10 times, then throw. If `UserManager` ignores `TimeProvider`, tests move `LockoutEnd` in the database instead.
- **Step 4: Run** again. Expected: PASS.
- **Step 5: Format, stage and stop for review.** Commit: `#32 feature: Add password check with lockout`

### Task 5: Sessions

**Files:**

- Create in `src/lib/modules/Users/`: `Handlers/SessionsHandler.cs`, `Models/ActiveSession.cs`
- Test: `tests/Downs.Modules.Users.Tests/Integration/SessionsHandlerTests.cs`

**Interfaces:**

- Consumes: `CheckedUser`
- Produces:
  - `record ActiveSession(Guid SessionId, Guid UserId, string FirstName, string LastName, DateTimeOffset PasswordEnteredAt)`
  - `SessionsHandler.StartAsync(CheckedUser user, CancellationToken cancellationToken) : Task<Guid>`
  - `SessionsHandler.RenewAsync(Guid sessionId, CancellationToken cancellationToken) : Task<ActiveSession?>`: checks the design's four rules and records the time. Null when refused
  - `SessionsHandler.EndAsync(Guid sessionId, CancellationToken cancellationToken) : Task`: does nothing for an unknown or ended session

- **Step 1: Write the failing tests:** renewed just before 30 minutes and refused at 30, renewed often and refused at 8 hours, refused after `EndAsync`, refused after `SetPasswordAsync`, refused when the password changed between `CheckAsync` and `StartAsync`, and `RenewAsync` running beside `EndAsync` 50 times never leaves a session that can be renewed.
- **Step 2: Run** them. Expected: FAIL.
- **Step 3: Implement.** The checks and the new time are one conditional `ExecuteUpdate`, so nothing can change between them.
- **Step 4: Run** again. Expected: PASS.
- **Step 5: Format, stage and stop for review.** Commit: `#32 feature: Add sessions with time limits`

### Task 6: Sign-in library, and signing in

**Files:**

- Create in `src/lib/sign-in/`: `Downs.SignIn.csproj` (Razor class library with `OpenIddict.AspNetCore` 7.10.1), `Models/SignInSettings.cs`, `Extensions/SignInExtensions.cs`, `Middleware/SignInRedirectMiddleware.cs` (the check before OpenIddict), `Endpoints/SignInEndpoints.cs`, `Handlers/` with `AuthorizeHandler.cs`, `TokenHandler.cs`, `UserInfoHandler.cs` and `SignInHandler.cs`, `Pages/SignIn.cshtml`, `Pages/Trouble.cshtml`
- Modify in `src/apps/operations-portal/api/`: `Program.cs`, `Downs.OperationsPortal.Api.csproj`, `appsettings.json`, `appsettings.Development.json`
- Modify: `DOWNS.slnx`
- Test: `tests/Downs.SignIn.Tests/` (`Unit`, `Integration`), `tests/Downs.OperationsPortal.Api.Tests/Integration/GreetingEndpointTests.cs`

**Interfaces:**

- Consumes: `AddUsersModule`, `PasswordCheckHandler`, `SessionsHandler`
- Produces:
  - `record SignInSettings(string PortalName, Uri PortalOrigin, string ClientId, string ApiAudience, RSA SigningKey, RSA EncryptionKey, IReadOnlyList<string> StylesheetPaths, string LogoPath)`
  - `static IServiceCollection AddSignIn(this IServiceCollection services, SignInSettings settings)`: also sets the fallback policy, so an endpoint without its own rule needs an access token for `ApiAudience`
  - `static WebApplication UseSignIn(this WebApplication app)`
  - Addresses: `/sign-in`, `/connect/authorize`, `/connect/token`, `/connect/userinfo`
  - The Operations API uses client ID `operations-portal` and audience `operations-api`
  - A test helper, `SignInFlow`, that signs in through HTTP as a browser would. Later tasks use it

- **Step 1: Write the failing tests** with a test host, SQL Server in Docker and a fake clock:

| Test                                            | Asserts                                                                                                                                |
| ----------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------- |
| `Authorize_WithoutCookie_ShowsSignInPage`       | Also when the database can't be reached                                                                                                |
| `SignIn_CorrectPassword_GivesTokens`            | The code and PKCE exchange works, the greeting answers 200, and user information has the first and last name                           |
| `SignIn_Refused_SaysOneThing`                   | A wrong password, an unknown username and a locked account give the same status, headers and body, with both fields empty and an alert |
| `SignIn_Refused_TakesTheMinimumTime`            | All three wait until the same minimum on the fake clock                                                                                |
| `SignIn_SentTwice_StillSignsIn`                 | The same form sent twice                                                                                                               |
| `SignIn_PageOpenForADay_StillSignsIn`           | The fake clock moves 24 hours between opening and sending                                                                              |
| `SignIn_DatabaseUnreachable_ShowsTrouble`       | The exact message, and no wrong password counted                                                                                       |
| `SignIn_OtherReturnAddress_IsRefused`           | `https://other.example.com`, `//other.example.com` and `/other`                                                                        |
| `Authorize_WithLiveCookie_SkipsSignIn`          | A code comes straight back                                                                                                             |
| `Authorize_WithCookieAndNoDatabase_KeepsCookie` | The trouble page with **Try again**                                                                                                    |
| `Authorize_PromptLogin_RemovesCookie`           | Shows the sign-in page without the database, and signing in then doesn't loop                                                          |
| `Authorize_UnknownClientOrReturnPage_IsRefused` | No code is sent anywhere                                                                                                               |
| `SignInPage_CannotBeFramedOrStored`             | `frame-ancestors 'none'`, `no-store` and `no-referrer`                                                                                 |
| `IdToken_HoldsNoNames`                          | Only IDs and times, including `auth_time`                                                                                              |
| `Endpoint_WithoutARule_Returns401`              | A test-only endpoint with no rule                                                                                                      |
| `Greeting_BadToken_Returns401`                  | None, expired, altered, signed with another key, for another audience, and the cookie alone                                            |
| `Startup_WithoutSignInKeys_Fails`               | The error names the setting and not its value                                                                                          |
| `Logs_AtDebug_HoldNothingPrivate`               | After a full flow and a failed one: no username, name, password, token, code or cookie, and no query string                            |

- **Step 2: Run** `dotnet test tests/Downs.SignIn.Tests tests/Downs.OperationsPortal.Api.Tests`. Expected: FAIL.
- **Step 3: Implement.** Points that are easy to get wrong:
  - `SignInRedirectMiddleware` runs before authentication, because OpenIddict looks up its client in the database there.
  - The page's `form-action` security header must include the portal's address. Chrome otherwise blocks the redirect after the form is sent.
  - The session cookie is `HttpOnly`, `SameSite=Lax`, `Secure` outside Development, and ends with the browser. It holds only the session ID.
  - The minimum time for a refusal starts at 1 second. Measure a wrong password first, and raise it if that takes longer.
  - A sign-in request stops waiting for the database after 60 seconds.
  - CORS now also allows the `Authorization` header and `POST`, still only from the page's address.
  - The existing greeting tests sign in first. `/api/commit-version` stays open.
- **Step 4: Run** again, then `dotnet test tests/Architecture.Tests`. Expected: PASS.
- **Step 5: Format, stage and stop for review.** Commit: `#32 feature: Add sign-in page and require sign-in for the API`

### Task 7: Renewing and signing out

**Files:**

- Create in `src/lib/sign-in/`: `Handlers/SignOutHandler.cs`, `Pages/SignOutTrouble.cshtml`
- Modify in `src/lib/sign-in/`: `Handlers/TokenHandler.cs`, `Endpoints/SignInEndpoints.cs`, `Extensions/SignInExtensions.cs`
- Test: `tests/Downs.SignIn.Tests/Integration/RenewalTests.cs`, `SignOutTests.cs`

**Interfaces:**

- Consumes: `SessionsHandler.RenewAsync`, `SessionsHandler.EndAsync`, `SignInFlow`
- Produces: `/connect/logout`, the standard sign-out address, which takes `id_token_hint`

- **Step 1: Write the failing tests:**
  - **Renewal:** works at 29 minutes, and is refused at 30 minutes, at 8 hours, after signing out and after a new password. A replaced refresh token works within 30 seconds, and later cancels the sign-in's tokens. With no database it returns a server error, not a refusal.
  - **Signing out:** ends the session, removes the cookie and returns to the page. Also works without the cookie, and with an ID token older than 5 minutes. A missing or altered ID token ends no session. With no database, the cookie is removed and **Try again** sends the same address again.
- **Step 2: Run** them. Expected: FAIL.
- **Step 3: Implement.**
- **Step 4: Run** again. Expected: PASS.
- **Step 5: Format, stage and stop for review.** Commit: `#32 feature: Add sign-in renewal and sign-out`

### Task 8: Accounts API

**Files:**

- Create in `src/apps/operations-portal/api/Accounts/`: `AccountsEndpoints.cs`, `CreateAccountHandler.cs`, `SetPasswordHandler.cs`, `AccountsKeyAuthentication.cs`
- Modify: `Program.cs`
- Test: `tests/Downs.OperationsPortal.Api.Tests/Integration/AccountsEndpointTests.cs`, `Unit/AccountsKeyAuthenticationTests.cs`

**Interfaces:**

- Consumes: `AccountsHandler`, and the setting `Accounts:ApiKey`
- Produces: `POST /api/accounts` and `PUT /api/accounts/password`, with the design's bodies and answers

- **Step 1: Write the failing tests:** each answer in the design's table, a created account can sign in, an unknown username and a short password give byte-for-byte the same 404, a missing key, wrong key or access token gives 401 and changes nothing, no key set up gives 401 for everything including an empty key, the 11th request in a minute gives 429, no response holds a password or hash, and no log holds a username, name, password or key.
- **Step 2: Run** them. Expected: FAIL.
- **Step 3: Implement** the key as its own authentication scheme and policy, so #33 can add an Admin rule beside it. Compare SHA-256 hashes with `CryptographicOperations.FixedTimeEquals`.
- **Step 4: Run** again. Expected: PASS.
- **Step 5: Format, stage and stop for review.** Commit: `#32 feature: Add accounts API with its own key`

### Task 9: The page

**Files:**

- Create in `src/apps/operations-portal/web/src/signIn/`: `signInClient.ts`, `activity.ts`, `SignInGate.tsx`, and a test beside each
- Modify: `App.tsx`, `greetingApi.ts`, `header/Header.tsx`, `header/Header.css`, their tests, `package.json`, `package-lock.json`

**Interfaces:**

- Produces:
  - `interface SignInSettings { apiBaseUrl: string; clientId: string }`
  - `interface SignedInPerson { firstName: string; lastName: string }`
  - `SignInGate(props: { settings: SignInSettings; children: (signedIn: { person: SignedInPerson; getAccessToken: () => Promise<string>; signOut: () => void }) => ReactNode })`
  - `fetchGreeting(accessToken: string): Promise<string>`
  - `Header(props: { person?: SignedInPerson; onSignOut?: () => void })`

- **Step 1: The owner runs** `npm ci` after the agent adds `oidc-client-ts` 3.5.0 and updates the lock file.
- **Step 2: Write the failing tests** with fake timers and a fake `BroadcastChannel`:
  - Without a token, the page shows only "Loading…" and goes to the API.
  - After returning with a code, it shows the greeting, "Pat Example" and **Sign out**, and the address bar has no code. "Zoë O'Example" shows correctly.
  - React's development double start exchanges the code only once.
  - No token is ever in local or session storage.
  - It renews about every 5 minutes with activity, and not without.
  - Activity in one tab keeps another signed in. At 30 idle minutes, and at 8 hours, every tab clears its content and asks for a new sign-in.
  - After sleeping for an hour, content is cleared before anything else shows.
  - A device clock that is 10 hours wrong, either way, changes none of this.
  - A failed renewal without a refusal keeps the person signed in. A refusal goes to sign-in.
  - **Sign out** clears the content, tells the other tabs, and goes to the sign-out address. A page restored with Back starts over.
  - The header works at 375 pixels and with a keyboard.
- **Step 3: Run** `npx vitest run`. Expected: FAIL.
- **Step 4: Implement** with `oidc-client-ts`: tokens in its in-memory store, only the request's short-lived values in session storage, and its own automatic renewal off. The 8 hours come from the server's times (`iat` minus `auth_time`) plus time passed since then, never from the device's date.
- **Step 5: Run** `npx vitest run`, then `npm run build`. Expected: PASS.
- **Step 6: Format, stage and stop for review.** Commit: `#32 feature: Add sign-in and sign-out to the page`

### Task 10: Database config and running locally

**Files:**

- Create in `src/database-config/`: `PortalClientRegistration.cs`, `OldSignInRecords.cs`, `Dockerfile`
- Modify in `src/database-config/`: `Program.cs`, `DatabaseConfigSettings.cs`
- Modify: `compose.yaml`, `src/apps/operations-portal/api/Dockerfile`, `README.md`
- Test: `tests/Downs.Database.Config.Tests/`, `Unit` and `Integration`

**Interfaces:**

- Consumes: `AddUsersModule`, which brings OpenIddict's managers
- Produces:
  - `PortalClientRegistration.RegisterAsync(Uri portalOrigin, CancellationToken cancellationToken) : Task`: the public client `operations-portal`, with PKCE required
  - `OldSignInRecords.DeleteAsync(CancellationToken cancellationToken) : Task`: tokens, authorizations and sessions that ended more than 14 days ago
  - New variables `PORTAL_ORIGIN`, always required, and `LOCAL_CONNECTION_STRING`. When the second is set, the Azure variables aren't needed, the program creates a missing database, and it skips the API's access step

- **Step 1: Write the failing tests:** registering twice leaves one client, a changed address replaces the old one, only records past 14 days go, live sessions stay, and a missing `PORTAL_ORIGIN` fails with its name. In Azure mode, a missing database still fails and isn't created.
- **Step 2: Run** `dotnet test tests/Downs.Database.Config.Tests`. Expected: FAIL.
- **Step 3: Implement**, with both steps after the migrations.
- **Step 4: Add the containers.** `compose.yaml` gets SQL Server (the same image as the tests, with a named volume), then the database config, then the API in Development with the user-secrets folder mounted read-only. The database password comes from `.env`. `docker compose build` must still work with no secrets, because CI runs it.
- **Step 5: Write the README steps:** create the local keys and the database password without showing them, start the portal, create the first account, and run without Docker.
- **Step 6: The owner follows the README** and signs in, signs out, refreshes and opens a second tab.
- **Step 7: Run** `dotnet test`. Expected: PASS.
- **Step 8: Format, stage and stop for review.** Commit: `#32 feature: Run sign-in locally with a database`

### Task 11: Azure settings, deployment and guide

**Files:**

- Modify: `infrastructure/main.tf`, `infrastructure/tests/hosting.tftest.hcl`, `.github/workflows/deploy.yml`, `infrastructure/README.md`, `docs/references/project-context.md`
- Modify: `src/apps/operations-portal/api/Program.cs` and its project file, to read Key Vault with `Azure.Extensions.AspNetCore.Configuration.Secrets` 1.5.2 and `Azure.Identity` 1.21.0

**Interfaces:**

- Consumes: the setting names above
- Produces: App Service settings `ConnectionStrings__Downs`, `KeyVault__Address`, `KeyVault__IdentityClientId` and `ASPNETCORE_FORWARDEDHEADERS_ENABLED`

- **Step 1: Write the failing Terraform tests:** the settings above exist, the connection string has no password, and no setting name contains `SigningKey`, `EncryptionKey` or `ApiKey`.
- **Step 2: Run** `terraform test` in `infrastructure`. Expected: FAIL.
- **Step 3: Implement.** The deploy workflow gives the database config `PORTAL_ORIGIN` from the Terraform output for the page's address.
- **Step 4: Run** `terraform fmt -check -recursive`, `terraform validate` and `terraform test`. Expected: PASS.
- **Step 5: Update the guide** as the design's "Setup guide" section says, including the changed `/api/greeting` checks, new troubleshooting rows, and repeating the key steps after the vault is purged.
- **Step 6: Update the project context** as the design's "Existing files" section says.
- **Step 7: Format, stage and stop for review.** Commit: `#32 feature: Add sign-in settings to Azure and the setup guide`

### Task 12: Before and after the merge

**Closing checks, before the reviews:**

- `dotnet clean`, `dotnet build`, `dotnet test`, `npx vitest run`, `npm run build`, `terraform test` and `docker compose build`. All pass with zero warnings.
- Coverage is 100% for sessions, the password check, API access and the accounts key.
- A search of the branch finds no key, password or token.
- Go through every example and acceptance criterion in #32, and name the test or manual check that covers it.

**The owner, before the merge:** follow the guide's new section to add the two sign-in keys and the accounts key to Key Vault.

**The owner, after the deployment:**

- Create an account from Postman, and sign in on the live site.
- In Chrome, Edge and Firefox: sign in, refresh, open a second tab, and sign out in one tab.
- Set a new password, and check that the old sign-in stops within 5 minutes.
- Record the results in #32, including that Safari wasn't tested.
