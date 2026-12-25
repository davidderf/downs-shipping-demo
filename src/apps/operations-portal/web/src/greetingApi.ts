declare global {
  interface Window {
    /** Set by /config.js, which is separate from the build so each environment can have its own. */
    downsConfig?: { apiBaseUrl: string }
  }
}

export async function fetchGreeting(): Promise<string> {
  if (!window.downsConfig) {
    throw new Error('The page settings did not load')
  }

  const response = await fetch(
    new URL('/api/greeting', window.downsConfig.apiBaseUrl),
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
