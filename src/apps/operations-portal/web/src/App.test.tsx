import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { ReactNode } from 'react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { App } from './App'
import type { SignedIn, SignInSettings } from './signIn/signInClient'
import './theme/theme.css'

const signedIn: SignedIn = {
  person: { firstName: 'Pat', lastName: 'Example' },
  getAccessToken: vi.fn<() => Promise<string>>(),
  signOut: vi.fn<() => void>(),
}
const givenSettings = vi.fn<(settings: SignInSettings) => void>()

// Signing in has its own tests. Here, someone always is
vi.mock('./signIn/SignInGate', () => ({
  SignInGate: ({
    settings,
    children,
  }: {
    settings: SignInSettings
    children: (signedIn: SignedIn) => ReactNode
  }) => {
    givenSettings(settings)
    return children(signedIn)
  },
}))

const friendlyMessage =
  "We're having trouble loading this page. Please try again in a few minutes."

const fakeFetch = vi.fn<typeof fetch>()

const greetingResponse = () =>
  Response.json({ message: 'Greeting from the response' })

const findTryAgainButton = () =>
  screen.findByRole('button', { name: 'Try again' })

beforeEach(() => {
  fakeFetch.mockReset()
  vi.mocked(signedIn.getAccessToken)
    .mockReset()
    .mockResolvedValue('access-token')
  vi.mocked(signedIn.signOut).mockReset()
  vi.stubGlobal('fetch', fakeFetch)
  vi.spyOn(console, 'warn').mockImplementation(() => {})
})

describe('App', () => {
  it('shows the heading and the greeting from the API', async () => {
    fakeFetch.mockResolvedValueOnce(greetingResponse())

    render(<App />)

    expect(
      screen.getByRole('heading', { name: 'Operations Portal' }),
    ).toBeVisible()
    expect(await screen.findByText('Greeting from the response')).toBeVisible()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('shows the header while loading, on success and on failure', async () => {
    fakeFetch.mockRejectedValueOnce(new TypeError('Failed to fetch'))
    fakeFetch.mockResolvedValueOnce(greetingResponse())

    render(<App />)
    expect(screen.getByRole('status')).toBeVisible()
    expect(screen.getByRole('banner')).toBeVisible()

    const tryAgainButton = await findTryAgainButton()
    expect(screen.getByRole('banner')).toBeVisible()

    await userEvent.click(tryAgainButton)
    await screen.findByText('Greeting from the response')
    expect(screen.getByRole('banner')).toBeVisible()
  })

  it('shows only the friendly message when there is no connection', async () => {
    fakeFetch.mockRejectedValueOnce(new TypeError('Failed to fetch'))

    render(<App />)

    expect(await screen.findByRole('alert')).toHaveTextContent(friendlyMessage)
    expect(await findTryAgainButton()).toBeEnabled()
    expect(document.body).not.toHaveTextContent('Failed to fetch')
  })

  it('shows only the friendly message when the API returns an error', async () => {
    fakeFetch.mockResolvedValueOnce(
      Response.json({ title: 'Database offline' }, { status: 500 }),
    )

    render(<App />)

    expect(await screen.findByRole('alert')).toHaveTextContent(friendlyMessage)
    expect(await findTryAgainButton()).toBeEnabled()
    expect(document.body).not.toHaveTextContent('500')
    expect(document.body).not.toHaveTextContent('Database offline')
  })

  it('shows links in page content in DOWNS blue', () => {
    fakeFetch.mockReturnValueOnce(new Promise(() => {}))
    render(<App />)
    const link = document.createElement('a')
    link.href = '/example'
    screen.getByRole('main').append(link)

    expect(getComputedStyle(link).color).toBe('rgb(5, 116, 166)')
  })

  it('hides the error icon from screen readers', async () => {
    fakeFetch.mockRejectedValueOnce(new TypeError('Failed to fetch'))

    render(<App />)
    const alert = await screen.findByRole('alert')

    expect(alert.querySelector('svg')).toHaveAttribute('aria-hidden', 'true')
    expect(alert.textContent).toBe(friendlyMessage)
  })

  it('logs the type of a failure but not its text', async () => {
    fakeFetch.mockRejectedValueOnce(new TypeError('Failed to fetch secret'))

    render(<App />)
    await screen.findByRole('alert')

    const logged = JSON.stringify(vi.mocked(console.warn).mock.calls)
    expect(logged).toContain('TypeError')
    expect(logged).not.toContain('secret')
  })

  it('replaces the message with the greeting when trying again works', async () => {
    fakeFetch.mockRejectedValueOnce(new TypeError('Failed to fetch'))
    fakeFetch.mockResolvedValueOnce(greetingResponse())
    render(<App />)

    await userEvent.click(await findTryAgainButton())

    expect(await screen.findByText('Greeting from the response')).toBeVisible()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: 'Try again' }),
    ).not.toBeInTheDocument()
  })

  it('shows only the heading and Loading… before the first answer', () => {
    fakeFetch.mockReturnValueOnce(new Promise(() => {}))

    render(<App />)

    expect(screen.getByRole('status')).toHaveTextContent(/^Loading…$/)
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: 'Try again' }),
    ).not.toBeInTheDocument()
  })

  it('removes Loading… when the greeting arrives', async () => {
    fakeFetch.mockResolvedValueOnce(greetingResponse())

    render(<App />)
    expect(screen.getByRole('status')).toBeVisible()
    await screen.findByText('Greeting from the response')

    expect(screen.queryByRole('status')).not.toBeInTheDocument()
  })

  it('replaces Loading… with the friendly message when the API is too slow', async () => {
    fakeFetch.mockRejectedValueOnce(
      new DOMException('Took too long', 'TimeoutError'),
    )

    render(<App />)
    expect(screen.getByRole('status')).toBeVisible()

    expect(await screen.findByRole('alert')).toHaveTextContent(friendlyMessage)
    expect(await findTryAgainButton()).toBeEnabled()
    expect(screen.queryByRole('status')).not.toBeInTheDocument()
  })

  it('shows Loading… while trying again', async () => {
    let failRetry = (_error: Error) => {}
    fakeFetch.mockRejectedValueOnce(new TypeError('Failed to fetch'))
    fakeFetch.mockReturnValueOnce(
      new Promise((_resolve, reject) => {
        failRetry = reject
      }),
    )
    render(<App />)

    await userEvent.click(await findTryAgainButton())

    expect(screen.getByRole('status')).toHaveTextContent(/^Loading…$/)
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: 'Try again' }),
    ).not.toBeInTheDocument()
    expect(fakeFetch).toHaveBeenCalledTimes(2)

    failRetry(new TypeError('Failed to fetch'))

    expect(await screen.findByRole('alert')).toHaveTextContent(friendlyMessage)
    expect(await findTryAgainButton()).toBeEnabled()
    expect(screen.queryByRole('status')).not.toBeInTheDocument()
  })

  it('signs in to the API as the Operations Portal', () => {
    fakeFetch.mockReturnValueOnce(new Promise(() => {}))

    render(<App />)

    expect(givenSettings).toHaveBeenLastCalledWith({
      apiBaseUrl: 'http://localhost:5080',
      clientId: 'operations-portal',
    })
  })

  it('shows who is signed in, and lets them sign out', async () => {
    fakeFetch.mockResolvedValueOnce(greetingResponse())
    render(<App />)
    await screen.findByText('Greeting from the response')

    expect(screen.getByText('Pat Example')).toBeVisible()
    await userEvent.click(screen.getByRole('button', { name: 'Sign out' }))

    expect(signedIn.signOut).toHaveBeenCalledTimes(1)
  })

  it('sends the access token with the request', async () => {
    fakeFetch.mockResolvedValueOnce(greetingResponse())

    render(<App />)
    await screen.findByText('Greeting from the response')

    const headers = new Headers(fakeFetch.mock.calls[0][1]?.headers)
    expect(headers.get('Authorization')).toBe('Bearer access-token')
  })

  it('shows the friendly message when there is no access token', async () => {
    vi.mocked(signedIn.getAccessToken).mockRejectedValueOnce(new Error('Late'))

    render(<App />)

    expect(await screen.findByRole('alert')).toHaveTextContent(friendlyMessage)
    expect(fakeFetch).not.toHaveBeenCalled()
  })

  it('shows the friendly message when the page settings did not load', () => {
    delete window.downsConfig

    render(<App />)

    expect(screen.getByRole('alert')).toHaveTextContent(friendlyMessage)
    expect(screen.getByRole('banner')).toBeVisible()
  })
})
