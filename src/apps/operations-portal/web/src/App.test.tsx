import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { App } from './App'

const friendlyMessage =
  "We're having trouble loading this page. Please try again in a few minutes."

const fakeFetch = vi.fn<typeof fetch>()

const greetingResponse = () =>
  Response.json({ message: 'Greeting from the response' })

const findTryAgainButton = () =>
  screen.findByRole('button', { name: 'Try again' })

beforeEach(() => {
  fakeFetch.mockReset()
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
    expect(screen.queryByRole('button')).not.toBeInTheDocument()
  })

  it('keeps the message, and sends one request, while trying again', async () => {
    let failRetry = (_error: Error) => {}
    fakeFetch.mockRejectedValueOnce(new TypeError('Failed to fetch'))
    fakeFetch.mockReturnValueOnce(
      new Promise((_resolve, reject) => {
        failRetry = reject
      }),
    )
    render(<App />)
    const button = await findTryAgainButton()

    await userEvent.click(button)
    await userEvent.click(button)

    expect(screen.getByRole('alert')).toHaveTextContent(friendlyMessage)
    expect(button).toBeDisabled()
    expect(fakeFetch).toHaveBeenCalledTimes(2)

    failRetry(new TypeError('Failed to fetch'))

    await vi.waitFor(() => expect(button).toBeEnabled())
    expect(screen.getByRole('alert')).toHaveTextContent(friendlyMessage)
  })
})
