import { act, cleanup, fireEvent, render, screen } from '@testing-library/react'
import { StrictMode } from 'react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createFakeSignInApi, FakeBroadcastChannel } from './fakeSignInApi'
import { leavePage } from './leavePage'
import { SignInGate } from './SignInGate'

vi.mock('./leavePage', () => ({ leavePage: vi.fn<(url: string) => void>() }))

const minute = 60_000
const hour = 60 * minute
const settings = {
  apiBaseUrl: 'http://localhost:5080/',
  clientId: 'operations-portal',
}

let api: ReturnType<typeof createFakeSignInApi>
let otherTab: FakeBroadcastChannel
let getAccessToken: () => Promise<string>

beforeEach(() => {
  vi.useFakeTimers()
  api = createFakeSignInApi()
  vi.stubGlobal('fetch', api.fetch)
  vi.stubGlobal('BroadcastChannel', FakeBroadcastChannel)
  vi.spyOn(console, 'warn').mockImplementation(() => {})
  vi.mocked(leavePage).mockClear()
  otherTab = new FakeBroadcastChannel('sign-in')
  sessionStorage.clear()
  localStorage.clear()
  history.replaceState(null, '', '/')
})

afterEach(() => {
  cleanup()
  FakeBroadcastChannel.openChannels.clear()
  vi.useRealTimers()
})

function openPage() {
  render(
    <StrictMode>
      <SignInGate settings={settings}>
        {(signedIn) => {
          getAccessToken = signedIn.getAccessToken
          return (
            <>
              <p>Private content</p>
              <p>{`${signedIn.person.firstName} ${signedIn.person.lastName}`}</p>
              <button type="button" onClick={signedIn.signOut}>
                Sign out
              </button>
            </>
          )
        }}
      </SignInGate>
    </StrictMode>,
  )
}

/** The library uses real cryptography, which fake timers don't control. */
async function waitUntil(check: () => void) {
  await act(() => vi.waitFor(check, { interval: 1 }))
}

async function waitForAddress() {
  await waitUntil(() => expect(leavePage).toHaveBeenCalled())
  return new URL(vi.mocked(leavePage).mock.lastCall![0])
}

/** Goes to the API and comes back with a code, as a browser would. */
async function signIn() {
  openPage()
  const authorizeAddress = await waitForAddress()
  cleanup()
  vi.mocked(leavePage).mockClear()
  const state = authorizeAddress.searchParams.get('state')!
  history.replaceState(null, '', `/?code=code-1&state=${state}`)
  api.enterPassword()
  openPage()
}

async function openWithUnknownCode() {
  history.replaceState(null, '', '/?code=code-1&state=unknown')
  openPage()
}

async function openWithRefusedCode() {
  api.codeAnswer = 'refused'
  await signIn()
}

async function signInAndWait() {
  await signIn()
  await waitUntil(() =>
    expect(screen.getByText('Private content')).toBeVisible(),
  )
}

async function pass(milliseconds: number) {
  await act(() => vi.advanceTimersByTimeAsync(milliseconds))
}

async function passWithActivity(minutes: number) {
  for (let passed = 0; passed < minutes; passed++) {
    fireEvent.keyDown(document.body, { key: 'a' })
    await pass(minute)
  }
}

/** Timers stop while a computer sleeps, but its clock doesn't. */
function sleep(milliseconds: number) {
  vi.setSystemTime(Date.now() + milliseconds)
}

const expectSignedIn = () =>
  expect(screen.getByText('Private content')).toBeVisible()

function expectNoContent() {
  expect(document.body).toHaveTextContent(/^Loading…$/)
}

async function expectNewSignIn(endedSession = 'session-1') {
  expectNoContent()
  const address = await waitForAddress()
  expect(address.pathname).toBe('/connect/authorize')
  expect(address.searchParams.get('ended_session')).toBe(endedSession)
}

describe('opening the page', () => {
  it('shows only Loading… and goes to the API without a token', async () => {
    openPage()

    expectNoContent()
    const address = await waitForAddress()
    expect(address.origin + address.pathname).toBe(
      'http://localhost:5080/connect/authorize',
    )
    const parameters = Object.fromEntries(address.searchParams)
    expect(parameters).toMatchObject({
      client_id: 'operations-portal',
      response_type: 'code',
      scope: 'openid offline_access',
      redirect_uri: `${location.origin}/`,
      code_challenge_method: 'S256',
    })
    expect(parameters).not.toHaveProperty('ended_session')
    expect(leavePage).toHaveBeenCalledTimes(1)
    expect(api.fetch).not.toHaveBeenCalled()
  })

  it('shows the content after returning with a code, used only once', async () => {
    await signIn()
    expectNoContent()
    await waitUntil(expectSignedIn)

    expect(screen.getByText('Pat Example')).toBeVisible()
    expect(location.href).toBe(`${location.origin}/`)
    expect(api.exchangedCodes).toEqual(['code-1'])
    expect(api.userInfoTokens).toEqual(['Bearer access-token-1'])
    expect(leavePage).not.toHaveBeenCalled()
  })

  it('shows names with accents and apostrophes', async () => {
    api.person = { given_name: 'Zoë', family_name: "O'Example" }

    await signInAndWait()

    expect(screen.getByText("Zoë O'Example")).toBeVisible()
  })

  it('keeps no token in browser storage', async () => {
    await signInAndWait()
    await passWithActivity(6)

    expect(api.renewedTokens).toHaveLength(1)
    expect(localStorage).toHaveLength(0)
    expect(JSON.stringify({ ...sessionStorage })).not.toMatch(
      /token-\d|signature/,
    )
  })

  it('signs in after a day on the sign-in page', async () => {
    openPage()
    const address = await waitForAddress()
    cleanup()
    sleep(24 * hour)
    vi.mocked(leavePage).mockClear()
    const state = address.searchParams.get('state')!
    history.replaceState(null, '', `/?code=code-1&state=${state}`)
    api.enterPassword()

    openPage()

    await waitUntil(expectSignedIn)
  })

  it('shows the trouble message when the code fails, then starts over', async () => {
    api.codeAnswer = 'unavailable'
    await signIn()

    await waitUntil(() =>
      expect(screen.getByRole('alert')).toHaveTextContent(
        "We're having trouble loading this page. Please try again in a few minutes.",
      ),
    )
    expect(location.search).toBe('')
    expect(leavePage).not.toHaveBeenCalled()
    fireEvent.click(screen.getByRole('button', { name: 'Try again' }))

    expect((await waitForAddress()).pathname).toBe('/connect/authorize')
    expectNoContent()
  })

  it.each([
    ['a code it never asked for, as from a bookmark', openWithUnknownCode, 0],
    ['a code that the API refuses', openWithRefusedCode, 1],
  ])(
    'starts over by itself after %s',
    async (_name, openWithBadCode, exchangeCount) => {
      await openWithBadCode()

      const address = await waitForAddress()
      expect(address.pathname).toBe('/connect/authorize')
      // The browser may be signed in already, and then needs no password
      expect(address.searchParams.has('ended_session')).toBe(false)
      expectNoContent()
      expect(api.exchangedCodes).toHaveLength(exchangeCount)

      cleanup()
      vi.mocked(leavePage).mockClear()
      api.codeAnswer = 'works'
      await signInAndWait()
    },
  )

  it.each([
    ['a code it never asked for', openWithUnknownCode],
    ['a code that the API refuses', openWithRefusedCode],
  ])('does not go round in circles with %s', async (_name, openWithBadCode) => {
    await openWithBadCode()
    await waitForAddress()
    cleanup()
    vi.mocked(leavePage).mockClear()

    await openWithBadCode()

    await waitUntil(() => expect(screen.getByRole('alert')).toBeVisible())
    expect(leavePage).not.toHaveBeenCalled()
  })

  it('starts over by itself again after a sign-in that worked', async () => {
    await openWithUnknownCode()
    await waitForAddress()
    cleanup()
    vi.mocked(leavePage).mockClear()
    await signInAndWait()
    cleanup()

    await openWithUnknownCode()

    expect((await waitForAddress()).pathname).toBe('/connect/authorize')
  })

  it('logs the type of a failure but none of its details', async () => {
    api.codeAnswer = 'unavailable'
    await signIn()
    await waitUntil(() => expect(screen.getByRole('alert')).toBeVisible())

    const logged = JSON.stringify(vi.mocked(console.warn).mock.calls)
    expect(logged).toContain('ErrorResponse')
    expect(logged).not.toMatch(/code-1|temporarily|localhost/)
  })
})

describe('renewing', () => {
  it('renews about every 5 minutes while someone is active', async () => {
    await signInAndWait()

    await passWithActivity(4)
    expect(api.renewedTokens).toEqual([])
    await passWithActivity(6)

    expect(api.renewedTokens).toEqual(['refresh-token-1', 'refresh-token-2'])
    await expect(getAccessToken()).resolves.toBe('access-token-3')
    // Names come once, so that a renewal is only one request
    expect(api.userInfoTokens).toHaveLength(1)
  })

  it('does not renew without activity', async () => {
    await signInAndWait()

    await pass(29 * minute)

    expect(api.renewedTokens).toEqual([])
    expectSignedIn()
  })

  it('renews at the next activity after a quiet time', async () => {
    await signInAndWait()
    await pass(10 * minute)

    fireEvent.pointerDown(document.body)
    await pass(2000)

    expect(api.renewedTokens).toHaveLength(1)
  })

  it('renews before giving out a token that has expired, only once', async () => {
    await signInAndWait()
    await pass(10 * minute)

    const tokens = await act(() =>
      Promise.all([getAccessToken(), getAccessToken()]),
    )

    expect(tokens).toEqual(['access-token-2', 'access-token-2'])
    expect(api.renewedTokens).toHaveLength(1)
  })

  it.each(['offline', 'unavailable'] as const)(
    'stays signed in when a renewal fails because the API is %s',
    async (renewalAnswer) => {
      await signInAndWait()
      api.renewalAnswer = renewalAnswer
      await passWithActivity(6)

      expectSignedIn()
      expect(leavePage).not.toHaveBeenCalled()
      await expect(getAccessToken()).rejects.toThrow()

      api.renewalAnswer = 'works'
      await passWithActivity(1)
      await expect(getAccessToken()).resolves.toBe('access-token-2')
    },
  )

  it('goes to sign-in when the API refuses a renewal', async () => {
    await signInAndWait()
    api.renewalAnswer = 'refused'

    await passWithActivity(5)

    expectNoContent()
    const address = await waitForAddress()
    expect(address.pathname).toBe('/connect/authorize')
    // Another tab may have kept the sign-in going, so this one may join it
    expect(address.searchParams.has('ended_session')).toBe(false)
  })
})

describe('time limits', () => {
  it('ends after 30 minutes without activity', async () => {
    await signInAndWait()

    await pass(30 * minute - 2000)
    expectSignedIn()
    await pass(3000)

    await expectNewSignIn()
  })

  it.each([
    ['selecting', () => fireEvent.pointerDown(document.body)],
    ['typing', () => fireEvent.keyDown(document.body, { key: 'a' })],
    ['scrolling', () => fireEvent.scroll(document.body)],
  ])('counts %s as activity, and tells other tabs', async (_name, act) => {
    await signInAndWait()
    await pass(29 * minute)
    otherTab.received.length = 0

    act()
    expect(otherTab.received).toEqual(['activity'])
    await pass(29 * minute)

    expectSignedIn()
  })

  it('stays signed in while another tab is active', async () => {
    await signInAndWait()
    await pass(29 * minute)

    otherTab.postMessage('activity')
    await pass(29 * minute)

    expectSignedIn()
    expect(api.renewedTokens.length).toBeGreaterThan(0)
  })

  it('ends 8 hours after the password was entered, even with activity', async () => {
    await signInAndWait()

    await passWithActivity(8 * 60 - 1)
    expectSignedIn()
    await passWithActivity(2)

    await expectNewSignIn()
  })

  it('counts the 8 hours from the password, not from opening this tab', async () => {
    openPage()
    const address = await waitForAddress()
    cleanup()
    vi.mocked(leavePage).mockClear()
    api.enterPassword()
    await pass(7 * hour)
    const state = address.searchParams.get('state')!
    history.replaceState(null, '', `/?code=code-1&state=${state}`)
    openPage()
    await waitUntil(expectSignedIn)

    await passWithActivity(59)
    expectSignedIn()
    await passWithActivity(2)

    await expectNewSignIn()
  })

  it.each([
    ['the page is shown', () => fireEvent(document, visibilityChange())],
    ['a key is pressed', () => fireEvent.keyDown(document.body, { key: 'a' })],
    [
      'another tab is active',
      () => act(() => otherTab.postMessage('activity')),
    ],
  ])(
    'clears the content first after an hour asleep, when %s',
    async (_name, wake) => {
      await signInAndWait()
      sleep(hour)

      wake()

      await expectNewSignIn()
    },
  )

  it('gives out no token after an hour asleep', async () => {
    await signInAndWait()
    sleep(hour)

    await act(() => expect(getAccessToken()).rejects.toThrow())

    await expectNewSignIn()
    expect(api.renewedTokens).toEqual([])
  })

  it.each([-10, 10])(
    'works the same when the device clock is %i hours wrong',
    async (hoursWrong) => {
      vi.setSystemTime(Date.UTC(2027, 0, 4, 9 + hoursWrong))
      await signInAndWait()

      await passWithActivity(12)
      expect(api.renewedTokens).toHaveLength(2)
      await pass(29 * minute - minute)
      expectSignedIn()
      expect(leavePage).not.toHaveBeenCalled()
      await pass(3 * minute)

      await expectNewSignIn()
    },
  )

  it('still ends on time when the device clock is set back', async () => {
    await signInAndWait()
    sleep(-10 * hour)

    await pass(31 * minute)

    await expectNewSignIn()
  })
})

describe('signing out', () => {
  it('clears the content, tells other tabs and goes to the sign-out address', async () => {
    await signInAndWait()

    fireEvent.click(screen.getByRole('button', { name: 'Sign out' }))

    expectNoContent()
    expect(otherTab.received).toContainEqual({ signedOutSession: 'session-1' })
    const address = await waitForAddress()
    expect(address.origin + address.pathname).toBe(
      'http://localhost:5080/connect/logout',
    )
    expect(address.searchParams.get('post_logout_redirect_uri')).toBe(
      `${location.origin}/`,
    )
    expect(address.searchParams.get('id_token_hint')).toMatch(/\.signature$/)
    await expect(getAccessToken()).rejects.toThrow()
  })

  it('clears this tab when another tab signs out', async () => {
    await signInAndWait()

    act(() => otherTab.postMessage({ signedOutSession: 'session-2' }))

    // This tab may have an older sign-in than the one that the browser is losing
    await expectNewSignIn('session-2')
  })

  it('stays signed out when a renewal finishes late', async () => {
    await signInAndWait()
    await pass(10 * minute)
    let finishRenewal = () => {}
    const works = api.fetch.getMockImplementation()!
    api.fetch.mockClear()
    api.fetch.mockImplementationOnce(async (input, init) => {
      await new Promise<void>((resolve) => (finishRenewal = resolve))
      return works(input, init)
    })
    const token = getAccessToken()
    const refusal = expect(token).rejects.toThrow()
    await waitUntil(() => expect(api.fetch).toHaveBeenCalled())

    fireEvent.click(screen.getByRole('button', { name: 'Sign out' }))
    finishRenewal()

    await act(() => refusal)
    expectNoContent()
  })

  it('stays signed out when another tab signs out before the code is exchanged', async () => {
    await signIn()

    act(() => otherTab.postMessage({ signedOutSession: 'session-1' }))

    await expectNewSignIn()
    await pass(minute)
    expectNoContent()
  })

  it('starts over when the browser restores the page with Back', async () => {
    await signInAndWait()
    fireEvent.click(screen.getByRole('button', { name: 'Sign out' }))
    await waitForAddress()
    vi.mocked(leavePage).mockClear()

    fireEvent(window, restoredPage())

    expectNoContent()
    expect((await waitForAddress()).pathname).toBe('/connect/authorize')
  })

  it('starts over when a restored page may have missed a sign-out', async () => {
    await signInAndWait()

    fireEvent(window, restoredPage())

    expectNoContent()
    expect((await waitForAddress()).pathname).toBe('/connect/authorize')
  })
})

function visibilityChange() {
  return new Event('visibilitychange')
}

function restoredPage() {
  return new PageTransitionEvent('pageshow', { persisted: true })
}
