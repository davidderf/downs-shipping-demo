import {
  ErrorResponse,
  OidcClient,
  WebStorageStateStore,
  type SigninResponse,
  type UserProfile,
} from 'oidc-client-ts'
import { startStopwatch, watchActivity } from './activity'
import { leavePage } from './leavePage'

export interface SignInSettings {
  apiBaseUrl: string
  clientId: string
}

export interface SignedInPerson {
  firstName: string
  lastName: string
}

export interface SignedIn {
  person: SignedInPerson
  /** Renews the token first if needed. Rejects when that fails or the sign-in is over. */
  getAccessToken: () => Promise<string>
  signOut: () => void
}

export type SignInState =
  { name: 'loading' } | { name: 'trouble' } | ({ name: 'signedIn' } & SignedIn)

interface Tokens {
  accessToken: string
  refreshToken: string
  idToken: string
  sessionId: string
  profile: UserProfile
  lifetimeMs: number
  readAgeMs: () => number
  readMsSincePassword: () => number
}

const maxIdleMs = 30 * 60_000
const maxMsSincePassword = 8 * 60 * 60_000
const renewBeforeExpiryMs = 30_000
const checkEveryMs = 1000
// As long as the API may wait for its database
const requestTimeLimitSeconds = 60
// In session storage, because starting over leaves the page
const hasStartedOverKey = 'sign-in-has-started-over'

/**
 * Signs in through the API's address and keeps the tokens in memory only, so a refresh or a new
 * tab goes through that address again. The API enforces the time limits too.
 */
export function createSignInClient(settings: SignInSettings) {
  const pageAddress = new URL('/', window.location.href).href
  const oidc = createOidcClient(settings, pageAddress)
  const listeners = new Set<() => void>()
  let state: SignInState = { name: 'loading' }
  let tokens: Tokens | undefined
  let readIdleMs = startStopwatch()
  let hasActivitySinceRenewal = false
  let renewal: Promise<void> | undefined
  let hasStarted = false
  let activity: ReturnType<typeof watchActivity> | undefined
  // Goes up whenever the page leaves for the API, so that late answers are ignored
  let departureCount = 0

  function setState(newState: SignInState) {
    state = newState
    for (const listener of listeners) listener()
  }

  /** Clears the content and tokens, then goes to an address of the API. */
  async function leaveFor(createAddress: () => Promise<string>) {
    const departure = ++departureCount
    tokens = undefined
    setState({ name: 'loading' })
    try {
      const address = await createAddress()
      if (departure === departureCount) leavePage(address)
    } catch (error) {
      if (departure === departureCount) showTrouble(error)
    }
  }

  /**
   * With the ID of a session that ended, the API asks for the password, unless the browser has a
   * newer sign-in. Without one, it continues any sign-in that the browser has.
   */
  function goToSignIn(endedSessionId?: string) {
    void leaveFor(async () => {
      const extraQueryParams = endedSessionId
        ? { ended_session: endedSessionId }
        : undefined
      return (await oidc.createSigninRequest({ extraQueryParams })).url
    })
  }

  function signOut() {
    if (!tokens) return
    const { idToken, sessionId } = tokens
    activity?.reportSignOut(sessionId)
    void leaveFor(
      async () =>
        (await oidc.createSignoutRequest({ id_token_hint: idToken })).url,
    )
  }

  function showTrouble(error: unknown) {
    logFailure('Could not sign in', error)
    setState({ name: 'trouble' })
  }

  async function start() {
    const address = new URL(window.location.href)
    const requestId = address.searchParams.get('state')
    const isReturning =
      requestId !== null &&
      (address.searchParams.has('code') || address.searchParams.has('error'))
    if (!isReturning) {
      goToSignIn()
      return
    }

    // Before the exchange, because a code works only once
    window.history.replaceState(null, '', address.pathname)
    const departure = departureCount
    // Someone who signs in from a bookmark of the sign-in page returns with an old request's ID
    const isOurRequest =
      (await oidc.settings.stateStore.get(requestId)) !== null
    try {
      const newTokens = readTokens(
        await oidc.processSigninResponse(address.href),
      )
      const person = await fetchPerson(settings, newTokens.accessToken)
      if (departure !== departureCount) return
      tokens = newTokens
      sessionStorage.removeItem(hasStartedOverKey)
      setState({ name: 'signedIn', person, getAccessToken, signOut })
      activity?.reportActivity()
      hasActivitySinceRenewal = false
    } catch (error) {
      if (departure !== departureCount) return
      const canStartOver = !isOurRequest || isRefusal(error)
      if (canStartOver && !sessionStorage.getItem(hasStartedOverKey)) {
        logFailure(
          'Could not use the answer to a sign-in, starting over',
          error,
        )
        // Only once in a row, or the page could go round in circles
        sessionStorage.setItem(hasStartedOverKey, 'true')
        goToSignIn()
        return
      }

      showTrouble(error)
    }
  }

  /** Must run before anything counts as activity, or waking up would extend an old sign-in. */
  function endIfOver() {
    if (!tokens) return false
    const isOver =
      readIdleMs() >= maxIdleMs ||
      tokens.readMsSincePassword() >= maxMsSincePassword
    if (isOver) goToSignIn(tokens.sessionId)
    return isOver
  }

  function recordActivity() {
    if (!tokens || endIfOver()) return false
    readIdleMs = startStopwatch()
    hasActivitySinceRenewal = true
    return true
  }

  function needsRenewal({ lifetimeMs, readAgeMs }: Tokens) {
    return readAgeMs() >= lifetimeMs - renewBeforeExpiryMs
  }

  function check() {
    if (endIfOver() || !tokens) return
    if (hasActivitySinceRenewal && needsRenewal(tokens)) {
      renew().catch((error) => logFailure('Could not renew the sign-in', error))
    }
  }

  /** Shared, because each refresh token works only once. */
  function renew() {
    renewal ??= exchangeRefreshToken().finally(() => (renewal = undefined))
    return renewal
  }

  async function exchangeRefreshToken() {
    if (!tokens) throw new Error('Not signed in')
    const departure = departureCount
    hasActivitySinceRenewal = false
    try {
      const response = await oidc.useRefreshToken({
        state: {
          refresh_token: tokens.refreshToken,
          id_token: tokens.idToken,
          session_state: null,
          profile: tokens.profile,
        },
        timeoutInSeconds: requestTimeLimitSeconds,
      })
      if (departure === departureCount) tokens = readTokens(response)
    } catch (error) {
      if (isRefusal(error) && departure === departureCount) goToSignIn()
      throw error
    }
  }

  async function getAccessToken() {
    if (tokens && !endIfOver() && needsRenewal(tokens)) await renew()
    if (!tokens) throw new Error('Not signed in')
    return tokens.accessToken
  }

  function handlePageShow({ persisted }: PageTransitionEvent) {
    // The browser kept the whole page, which may have missed a sign-out in another tab
    if (persisted) goToSignIn()
  }

  return {
    getState: () => state,
    subscribe: (listener: () => void) => {
      listeners.add(listener)
      return () => void listeners.delete(listener)
    },
    tryAgain: () => goToSignIn(),
    /** Returns a function that disconnects. Connecting again doesn't start over. */
    connect: () => {
      activity = watchActivity({
        onActivity: recordActivity,
        onSignedOut: goToSignIn,
      })
      const timer = window.setInterval(check, checkEveryMs)
      document.addEventListener('visibilitychange', check)
      window.addEventListener('pageshow', handlePageShow)
      if (!hasStarted) {
        hasStarted = true
        void start()
      }

      return () => {
        activity?.stop()
        activity = undefined
        window.clearInterval(timer)
        document.removeEventListener('visibilitychange', check)
        window.removeEventListener('pageshow', handlePageShow)
      }
    },
  }
}

function createOidcClient(
  { apiBaseUrl, clientId }: SignInSettings,
  pageAddress: string,
) {
  const createAddress = (path: string) => new URL(path, apiBaseUrl).href
  return new OidcClient({
    authority: apiBaseUrl,
    // Given here, so that signing in doesn't first need a request to ask for them
    metadata: {
      authorization_endpoint: createAddress('/connect/authorize'),
      token_endpoint: createAddress('/connect/token'),
      end_session_endpoint: createAddress('/connect/logout'),
    },
    client_id: clientId,
    scope: 'openid offline_access',
    redirect_uri: pageAddress,
    post_logout_redirect_uri: pageAddress,
    // Holds only what links a request to its answer, never a token
    stateStore: new WebStorageStateStore({ store: window.sessionStorage }),
    requestTimeoutInSeconds: requestTimeLimitSeconds,
    filterProtocolClaims: false,
  })
}

function readTokens(response: SigninResponse): Tokens {
  const { access_token, refresh_token, id_token, expires_in, profile } =
    response
  if (
    !access_token ||
    !refresh_token ||
    !id_token ||
    !expires_in ||
    !profile.auth_time ||
    !profile.sid
  ) {
    throw new Error('The API reply is not a complete sign-in')
  }

  const readAgeMs = startStopwatch()
  // Both times are the API's, so the device's clock doesn't matter
  const msFromPasswordToTokens = (profile.iat - profile.auth_time) * 1000
  return {
    accessToken: access_token,
    refreshToken: refresh_token,
    idToken: id_token,
    sessionId: profile.sid,
    profile,
    lifetimeMs: expires_in * 1000,
    readAgeMs,
    readMsSincePassword: () => msFromPasswordToTokens + readAgeMs(),
  }
}

async function fetchPerson(
  { apiBaseUrl }: SignInSettings,
  accessToken: string,
): Promise<SignedInPerson> {
  const response = await fetch(new URL('/connect/userinfo', apiBaseUrl), {
    headers: { Authorization: `Bearer ${accessToken}` },
    signal: AbortSignal.timeout(requestTimeLimitSeconds * 1000),
  })
  if (!response.ok) throw new Error('The API returned an error status')
  const body: { given_name?: unknown; family_name?: unknown } | null =
    await response.json()
  if (
    typeof body?.given_name !== 'string' ||
    typeof body.family_name !== 'string'
  ) {
    throw new Error('The API reply has no name')
  }

  return { firstName: body.given_name, lastName: body.family_name }
}

/** The API answered, and the code or refresh token can't be used. */
function isRefusal(error: unknown) {
  return error instanceof ErrorResponse && error.error === 'invalid_grant'
}

/** Only the type, because the rest of an error can hold an address or a token. */
function logFailure(message: string, error: unknown) {
  console.warn(message, {
    errorType: error instanceof Error ? error.name : typeof error,
  })
}
