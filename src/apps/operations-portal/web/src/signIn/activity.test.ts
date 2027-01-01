import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { startStopwatch, watchActivity } from './activity'
import { FakeBroadcastChannel } from './fakeSignInApi'

beforeEach(() => {
  vi.useFakeTimers()
  vi.stubGlobal('BroadcastChannel', FakeBroadcastChannel)
})

afterEach(() => {
  FakeBroadcastChannel.openChannels.clear()
  vi.useRealTimers()
})

describe('startStopwatch', () => {
  it('measures the time that passes', () => {
    const readElapsedMs = startStopwatch()

    vi.advanceTimersByTime(1500)

    expect(readElapsedMs()).toBe(1500)
  })

  it('includes sleep, when only the date moves', () => {
    const readElapsedMs = startStopwatch()

    vi.setSystemTime(Date.now() + 60_000)

    expect(readElapsedMs()).toBe(60_000)
  })

  it('ignores a clock that is set back', () => {
    const readElapsedMs = startStopwatch()
    vi.advanceTimersByTime(1500)

    vi.setSystemTime(Date.now() - 60_000)

    expect(readElapsedMs()).toBe(1500)
  })
})

describe('watchActivity', () => {
  it('tells other tabs at most once a second', () => {
    const otherTab = new FakeBroadcastChannel('sign-in')
    const onActivity = vi.fn(() => true)
    const watcher = watchActivity({ onActivity, onSignedOut: () => {} })

    for (let count = 0; count < 5; count++) {
      window.dispatchEvent(new KeyboardEvent('keydown'))
    }
    expect(onActivity).toHaveBeenCalledTimes(5)
    expect(otherTab.received).toEqual(['activity'])
    vi.advanceTimersByTime(1000)
    window.dispatchEvent(new KeyboardEvent('keydown'))

    expect(otherTab.received).toHaveLength(2)
    watcher.stop()
  })

  it('does not tell other tabs about activity that did not count', () => {
    const otherTab = new FakeBroadcastChannel('sign-in')
    const watcher = watchActivity({
      onActivity: () => false,
      onSignedOut: () => {},
    })

    window.dispatchEvent(new KeyboardEvent('keydown'))

    expect(otherTab.received).toEqual([])
    watcher.stop()
  })

  it('hears nothing after it stops', () => {
    const otherTab = new FakeBroadcastChannel('sign-in')
    const onActivity = vi.fn(() => true)
    const onSignedOut = vi.fn()

    watchActivity({ onActivity, onSignedOut }).stop()
    window.dispatchEvent(new KeyboardEvent('keydown'))
    otherTab.postMessage('activity')
    otherTab.postMessage({ signedOutSession: 'session-1' })

    expect(onActivity).not.toHaveBeenCalled()
    expect(onSignedOut).not.toHaveBeenCalled()
  })
})
