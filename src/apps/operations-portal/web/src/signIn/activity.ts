const activityEvents = ['pointerdown', 'keydown', 'scroll'] as const
const minMsBetweenMessages = 1000

/**
 * Returns a function that reads the milliseconds since now. It uses only differences, so a device
 * clock with the wrong time doesn't matter.
 */
export function startStopwatch(): () => number {
  const startDate = Date.now()
  const startTime = performance.now()
  // In some browsers, performance.now() stops while the computer sleeps. The date doesn't, but
  // someone can set it back
  return () => Math.max(Date.now() - startDate, performance.now() - startTime)
}

/** Reports activity and sign-outs, in this tab and in the browser's other tabs. */
export function watchActivity({
  onActivity,
  onSignedOut,
}: {
  /** Returns whether the activity counted. Other tabs hear only about activity that did. */
  onActivity: () => boolean
  /** Called when another tab signs out. */
  onSignedOut: () => void
}) {
  const otherTabs = new BroadcastChannel('sign-in')
  let readMsSinceMessage: (() => number) | undefined

  function reportActivity() {
    if (
      onActivity() &&
      (!readMsSinceMessage || readMsSinceMessage() >= minMsBetweenMessages)
    ) {
      readMsSinceMessage = startStopwatch()
      otherTabs.postMessage('activity')
    }
  }

  function handleMessage({ data }: MessageEvent) {
    if (data === 'activity') onActivity()
    if (data === 'signed-out') onSignedOut()
  }

  otherTabs.addEventListener('message', handleMessage)
  for (const event of activityEvents) {
    // Capture, because scrolling inside part of the page doesn't reach the window otherwise
    window.addEventListener(event, reportActivity, {
      capture: true,
      passive: true,
    })
  }

  return {
    reportActivity,
    reportSignOut: () => otherTabs.postMessage('signed-out'),
    stop: () => {
      otherTabs.removeEventListener('message', handleMessage)
      otherTabs.close()
      for (const event of activityEvents) {
        window.removeEventListener(event, reportActivity, { capture: true })
      }
    },
  }
}
