# Staff can sign in to and out of the portal

**Issue:** #32 (task 2.2 of #2)

**Branch:** `feature/32-staff-sign-in`

**PHI, PII or money:** Yes. Staff usernames, first and last names and hashed passwords, and the tokens and cookie that let someone act as a member of staff.

## Terms

| Term           | Meaning                                                                                                |
| -------------- | ------------------------------------------------------------------------------------------------------ |
| Page           | The React Operations web, at its own web address                                                       |
| API            | The Operations API, at a different web address. It also serves the sign-in page                        |
| Session        | One sign-in by one person in one browser, recorded in the database. All tabs of that browser share it  |
| Access token   | What the page sends with each API call. Lasts 5 minutes, and the API checks it without the database    |
| Refresh token  | What the page exchanges for a new access token. Works once, and lasts 30 minutes                       |
| Renewal        | That exchange                                                                                          |
| Session cookie | The API's own cookie, which only says which session this browser has. It can't be used to call the API |
| Accounts key   | The API key that the owner uses to create accounts and set passwords                                   |

## Why

The next features show shipments with customer names and addresses. Nobody outside the staff may see those, so sign-in comes first.

## Goals

- Staff sign in and out as the issue describes, on the live site and locally.
- The page and every API endpoint are closed to anyone who isn't signed in, unless an endpoint says otherwise.
- The time limits, sign-out and password changes hold on the server, not only in the page.
- The owner creates accounts and sets passwords from Postman.
- Another portal, such as one for customers, can use the same sign-in without rewriting it.

## Not included

- Roles and the demo login (#33).
- A second portal, or rules for which accounts may use which portal. Every account is staff until then.
- Waiting for a paused database, storing the Data Protection keys, and proving that sign-ins survive a restart (#34).
- User management screens, listing or deleting accounts, and changing your own password.
- End-to-end tests (#6).

## Constraints

- OpenIddict and ASP.NET Core Identity do the sign-in work. We don't write our own versions of either.
- The page and API are on unrelated domains. Safari and Firefox block or isolate the API's cookies while the page is open, but not while the browser is on the API's own address.
- The database pauses after 15 quiet minutes, so nothing may call it on a timer while nobody is active.
- The API has 60 CPU minutes a day, and each database call takes about 38 milliseconds.
- The API can change data but not tables.

## Accepted risk: #41 isn't finished first

The issue says to finish #41 before this is merged. The owner decided on December 30, 2026 to defer it, so that the shipment pages can start. Until it is done, anything in Azure can reach the database's network address, and could try to make it unavailable. Only our Microsoft Entra identities can sign in to it, so the accounts stay protected.

## Approaches

How a refresh or a new tab stays signed in:

| Approach                                                             | Trade-off                                                                                                                                 |
| -------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------- |
| **Tokens in memory, and a quick trip to the API's address (chosen)** | Works in every major browser, and no token is saved in the browser. Each refresh has a brief redirect                                     |
| Refresh token in browser storage                                     | Simplest, with no redirect, but a malicious script could steal a saved token, and tabs must coordinate renewals                           |
| The web container forwards API calls, so both share one address      | Protected cookie and no redirect, but it reverses the "browser calls the API directly" decision and uses more of the free container hours |

Where the sign-in code lives, so that another portal can use it:

| Approach                                                 | Trade-off                                                                                                                                                                                                |
| -------------------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| **A shared library, run by the Operations API (chosen)** | Little extra work now, and no new app to deploy. It can later move into its own app without rewriting it                                                                                                 |
| A separate sign-in app                                   | One sign-in address for every portal from the start, but it adds an App Service, an identity and deployment steps before a second portal exists. It would also share the API's 60 free CPU minutes a day |
| Inside the Operations API                                | Least work now, but another portal would have to copy it                                                                                                                                                 |

## Design

### Reuse by other portals

A new library, `/src/lib/sign-in`, holds the sign-in page, the OAuth addresses, the session checks and the rule that endpoints need an access token. The Operations API adds it at startup. Accounts, passwords and sessions stay in the `Users` module.

| The library knows                                | Each portal supplies                               |
| ------------------------------------------------ | -------------------------------------------------- |
| How sign-in, sessions, renewal and sign-out work | Its name, page address, and logo, colors and fonts |

- **An access token works for one portal only.** It names the portal's API that it is for, and the Operations API refuses any other. A customer's token could therefore never open staff pages.
- In the React page, sign-in is in its own folder and knows nothing about shipments or the Operations Portal. It becomes a shared package only when a second React portal needs it.
- **Before a second portal is added,** it must be decided which accounts may use it, and whether signing in to one portal also signs someone in to the other. Until then there is one portal, so neither is built.

### Signing in

1. The page has no token, so it sends the browser to the API with a standard OAuth request (Authorization Code with PKCE). It shows only "Loading…" until it has a token.
2. The API looks for the session cookie. With none, it shows the sign-in page **without calling the database**, so the page appears even when the database is paused. OpenIddict looks up its client in the database first, so our own check runs before it. OpenIddict still checks the whole request after the password is entered.
3. A correct username and password create a session and set the cookie. The browser goes back to the page with a one-time code.
4. The page exchanges the code for its tokens and removes the code from the address bar. If the code is refused, or the page never asked for it, such as after signing in from a bookmark of the sign-in page, the page starts again from step 1 by itself. If that happens twice in a row, it shows its trouble message.

On a refresh or in a new tab, step 2 finds the cookie and a live session, and skips the sign-in page. If the database can't be reached to check the session, the API keeps the cookie and shows its own page: "We're having trouble signing you in. Please try again in a few minutes.", with **Try again**.

**The person's first and last name,** for the header, come from OpenIddict's standard user information address, which reads them from the access token without the database. They aren't in the ID token, because signing out puts that token in a web address, and addresses must never contain PII. The ID token holds only internal IDs and times.

The sign-in page is a small server-rendered page. The password therefore never passes through the React page.

```text
+------------------------------------+
|  [DOWNS logo]                      |
|  Sign in to Operations Portal      |
|                                    |
|  (!) Username or password is       |
|      incorrect.                    |
|                                    |
|  Username                          |
|  [______________________________]  |
|  Password                          |
|  [______________________________]  |
|                                    |
|  [ Sign in ]                       |
+------------------------------------+
```

- The Operations API supplies the web's own theme, fonts and logo files, copied in by the build, so colors are still defined once.
- It works with a keyboard, a screen reader, password managers and a 375-pixel screen. After an error, the username and password are both cleared, and the error is announced.
- It can't be shown inside another site's frame, isn't stored by the browser, and sends no address to other sites.
- After signing in, it returns only to our own OAuth address, never to an address given by a link.

### Sessions and time limits

A `Session` table in the `Users` module stores the session ID, user ID, when the password was entered, when it was last renewed, when it was ended, and the user's Identity security stamp at the time. That stamp is a random value that changes with every password change.

Every renewal and every trip through the API's address checks all of these, then records the new renewal time:

| Rule             | Refused when                                               |
| ---------------- | ---------------------------------------------------------- |
| Signed out       | The session has ended                                      |
| 30 idle minutes  | The last renewal was 30 minutes ago or more                |
| 8 hours          | The password was entered 8 hours ago or more               |
| Password changed | The session's security stamp is not the user's current one |

Ending a session and renewing it at the same moment must never bring it back.

**In the page:**

- Selecting, typing or scrolling counts as activity. Tabs tell each other about activity, so working in one tab keeps the others signed in.
- About once every 5 minutes, just before the access token expires, the page renews it, but only if there was activity since the last renewal.
- At 30 idle minutes, or 8 hours after the password was entered, the page clears its content and tokens and goes to the sign-in page. A computer that wakes from sleep checks this before it shows anything.
- This request names the session that ended. If the cookie is for that session, the API removes it without calling the database, because the database has usually paused by then. If the person has signed in again in another tab, the cookie is for the newer session, so this tab continues with that one.

**How exact the limits are:** the page signs out at exactly 30 minutes and 8 hours. If someone bypasses the page, the server stops them within about 35 minutes of their last activity, and within 5 minutes after the 8 hours.

**A renewal that fails** for a temporary reason, such as no network, doesn't sign the person out. The page tries again at the next activity or API call. It goes to sign-in only when the server refuses the renewal. If a new access token can't be had, the page shows its existing trouble message.

OpenIddict replaces the refresh token at each renewal. The old one still works for 30 seconds, in case a reply gets lost. Using it later cancels that sign-in's tokens. Each tab has its own refresh token.

### Signing out

1. The page clears its content and tokens, and tells the other tabs to sign out.
2. It goes to the API's standard sign-out address with its ID token, which says which session to end. This works even if the cookie is already gone.
3. The API removes the cookie in an immediate answer that sends the browser back to the same address. Closing the tab while the database wakes therefore can't leave this browser signed in.
4. The API ends the session and returns to the page, which goes to the sign-in page.

The other tabs clear their content and tokens too, and go to the sign-in page, naming the session that was signed out. They can't be signed back in by a cookie that is about to be removed.

- A page that the browser restores with the Back button has no content or tokens left, and starts at step 1.
- An access token that someone copied beforehand can still call the API for up to 5 minutes.
- If the database can't be reached, the cookie is still removed, and a page says that sign-out couldn't be finished and offers **Try again**, which sends the same ID token again. The session then ends by itself within 30 minutes.

### Wrong passwords

- One message covers every case: "Username or password is incorrect."
- **Every refused sign-in waits until 2 seconds have passed,** longer than the checks normally take. A wrong password needs more database calls than a locked account or an unknown username, so the response time would otherwise reveal which it was.
- **Every check does the same password hashing,** even for a locked account or an unknown username, because hashing takes the most processor time.
- **Passwords for one username are checked one at a time,** whether or not the account exists, with at most 3 in line. More than that get the trouble message at once, without a check. Many guesses at once would otherwise take longer for a real account.
- 5 wrong passwords in a row lock the account for 15 minutes. A correct one restarts the count. Wrong passwords sent at the same moment must all count.
- A lock is logged at Warning, with the internal user ID only. Production logs Warning and above, so a run of locks can point to an attack.
- If the database can't be reached, the page says "We're having trouble signing you in. Please try again in a few minutes."

### API access

- Every endpoint needs an access token by default. An endpoint that doesn't must say so in its own mapping. Today these do: the sign-in page and its files, OpenIddict's addresses that signing in and out need, and `/api/commit-version`.
- The accounts endpoints accept only the accounts key, never an access token. Every other endpoint accepts only an access token.
- `/api/greeting` now needs an access token.
- CORS still allows only the page's address. The OAuth client accepts only the page's exact address as the place to return to.
- On App Service, HTTPS ends before the API, so the API must trust the platform's forwarded headers to know its own public address.

### Accounts API

The key goes in an `X-Api-Key` header.

| Request                      | Body                                            | Answers                                                                                                   |
| ---------------------------- | ----------------------------------------------- | --------------------------------------------------------------------------------------------------------- |
| `POST /api/accounts`         | `username`, `firstName`, `lastName`, `password` | 201 with the ID, username, first name and last name. 400 says what to fix. 409 when the username is taken |
| `PUT /api/accounts/password` | `username`, `password`                          | 204. 404 for an unknown username or a password that breaks the rules                                      |

- The username is in the body, not the address, because addresses must never contain PII.
- Both 404 cases give the same answer: "The password was not changed. Check the username, and that the password has 12 to 128 characters." Someone with a leaked key can't use a short password to find out whether a username exists.
- Setting a password also unlocks the account and changes its security stamp, all in one save. That ends its sessions.
- Usernames have 1 to 50 letters, digits, dots, hyphens and underscores, and ignore upper and lower case. That also keeps out email addresses. First and last names are both required, with 1 to 100 characters each.
- Passwords have 12 to 128 characters, with no other rules.
- A missing or wrong key gets a 401, and so does every request when no key is set up. The key is compared in constant time.
- Each network address gets 10 requests a minute, then 429.
- #33 can later let an Admin use the same two endpoints by changing who may call them, not what they do.

### Database

One new migration in the `Users` module, in the `users` schema:

- `FirstName` and `LastName` on the user, both required, up to 100 characters each.
- The `Session` table.
- OpenIddict's own tables, with GUIDs as IDs.

It only adds things, so the previous API keeps working.

The database config gets two new steps, after the migrations:

1. **Register the Operations page** as an OpenIddict client, with this environment's page address. Running it again updates it. Another portal would be registered the same way. The API doesn't do this itself, because it would have to wake the database each time it starts.
2. **Delete old sign-in records:** tokens and sessions that ended more than 14 days ago. This runs on each deployment, not on a timer that would keep the database awake.

### Keys and settings

| Value                            | Live                              | Local                                 |
| -------------------------------- | --------------------------------- | ------------------------------------- |
| Token signing key                | Key Vault                         | .NET user-secrets                     |
| Token encryption key             | Key Vault                         | .NET user-secrets                     |
| Accounts key                     | Key Vault                         | .NET user-secrets                     |
| Database address                 | App Service setting, not a secret | `compose.yaml`                        |
| Database password                | None. The API signs in as itself  | `.env`, for the local SQL Server only |
| Page address, for the new client | Terraform output                  | `compose.yaml`                        |

- The signing and encryption keys are two separate RSA keys. OpenIddict's documentation prefers certificates, but those expire, and an expired one could stop sign-in without warning.
- The API reads Key Vault when it starts. Without the signing or encryption key it doesn't start, and the log names the missing setting. The deployment then puts the previous version back. Without the accounts key it starts, and refuses every accounts request.
- A replaced key takes effect when the API restarts.
- **Why one `.env` value is left:** the SQL Server image reads its password only from an environment variable, and Compose can't read user-secrets. Compose shares the API's user-secrets folder with the API container, read-only.

### Running locally

`docker compose up` starts SQL Server, runs the database config once, then starts the API and the page. Accounts are kept between runs.

- The database config needs a local mode: it signs in with a password, creates the database if it's missing, and skips the step that gives an Azure identity access.
- The README explains the one-time setup, and how to create the first account. It also covers running without Docker, which needs the database container.
- CI builds the images without any of these secrets.

### Logs

Usernames, first and last names, passwords, tokens, codes, cookies and keys are never logged. OpenIddict, ASP.NET Core and EF Core can log requests, addresses or values, so their logs are filtered in every environment, including at Debug. Our own handlers log internal user and session IDs.

### Setup guide (`/infrastructure/README.md`)

A new section, listed under a "Set up before sign-in was added?" heading like the one for the database, has these steps. Each says where, why and how to check it:

1. Give yourself permission to add secrets to this Key Vault. Owning the subscription doesn't include it.
2. Create the signing and encryption keys, without showing them on screen or leaving them in a file.
3. Create the accounts key, and later replace it.
4. After the merge, create an account and set a password from Postman, with the key and passwords in storage that Postman doesn't sync.
5. Sign in on the live site.

**Steps 1 to 3 come before the merge,** or the deployment fails and is undone. The trial-run checks that call `/api/greeting` without signing in change to expect a 401.

## Cost

No new billed resource. The API reads a few secrets at each start, which costs a fraction of a cent.

Someone active keeps the database awake, because of the renewals. An hour uses about 1,800 of the 100,000 free vCore-seconds at the lowest rate, so the month allows roughly 55 hours. Shipment pages will use the database anyway. An idle tab doesn't renew, so the database can pause.

## How it is checked

| Kind              | Covers                                                                                                                                                                                                                                                                                                                                                        |
| ----------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| First step        | A throwaway test of the redirect with the page at `localhost` and the API at `127.0.0.1`, which browsers treat as different sites. Chrome, Edge and Firefox. It is not kept                                                                                                                                                                                   |
| Unit tests        | Session rules at their exact limits, username and password rules, and an API key that is missing, wrong or not set up                                                                                                                                                                                                                                         |
| Integration tests | On SQL Server in Docker, with a clock the tests control: the whole sign-in flow, every row of the issue's examples that the server decides, wrong passwords sent together, ending and renewing a session together, a password change during a sign-in, an unmarked endpoint, an access token made for another portal, and logs that contain no private values |
| Page tests        | Redirect, activity shared between tabs, idle and 8-hour sign-out with a fake clock, waking from sleep, sign-out in all tabs, the header, and a failed renewal                                                                                                                                                                                                 |
| Terraform tests   | The API's new settings, with no secret in them                                                                                                                                                                                                                                                                                                                |
| After the merge   | On the live site: creating an account, signing in and out, refreshing and opening a new tab in Chrome, Edge and Firefox                                                                                                                                                                                                                                       |

Security-critical code needs 100% coverage: sessions, lockout, API access and the accounts key.

## Existing files

- **[project-context.md](../../references/project-context.md):** add the accounts API and its key, where tokens are kept, the session rules, the `/src/lib/sign-in` library and what other portals need to use it, and the database config's two new steps. Say that #41 is deferred.
- **Issues #32 and #33:** say first and last name instead of display name.
- **README.md:** the new local setup.
- **deploy workflow:** give the database config the page's address.

## Known limits

- **Safari isn't tested,** because the owner has no Apple device. It should work, because the cookie is only used while the browser is on the API's own address.
- Anyone who knows a username can keep that account locked. The issue accepts this.
- If the API is down, someone who opens or refreshes the page sees the browser's or Azure's own error, because the browser has left our page.
- Another website could send someone to the sign-in page and so sign them out. It gains nothing else.
- Until #34, a paused database can make signing in or refreshing fail, and an API restart can make people sign in again.

## Left to the builder

- File and class names, pinned package versions, and the layout of the code inside the `Users` module, the sign-in library and the API.
- The page uses a maintained OpenID Connect library, such as `oidc-client-ts`, instead of our own PKCE code. It keeps tokens in memory. Only the short-lived values that link a request to its answer may be in session storage.
- The names of settings and secrets, the exact minimum time for a failed sign-in, and how Compose finds the user-secrets folder on Windows, macOS and Linux.
