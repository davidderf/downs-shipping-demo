declare global {
  interface Window {
    /** Set by /config.js, which is separate from the build so each environment can have its own. */
    downsConfig?: { apiBaseUrl: string }
  }
}

// Long enough for an idle API to start. It also covers a reply that starts but never finishes
const requestTimeLimitMs = 60_000

export async function fetchGreeting(accessToken: string): Promise<string> {
  if (!window.downsConfig) {
    throw new Error('The page settings did not load')
  }

  const response = await fetch(
    new URL('/api/greeting', window.downsConfig.apiBaseUrl),
    {
      headers: { Authorization: `Bearer ${accessToken}` },
      signal: AbortSignal.timeout(requestTimeLimitMs),
    },
  )
  if (!response.ok) {
    throw new Error('The API returned an error status')
  }

  const body: { message?: unknown } | null = await response.json()
  if (typeof body?.message !== 'string' || !body.message) {
    throw new Error('The API reply has no greeting')
  }

  return body.message
}
