import { vi, type Mock } from 'vitest'

interface FakeSignInApi {
  person: { given_name: string; family_name: string }
  renewalAnswer: 'works' | 'offline' | 'unavailable' | 'refused'
  codeAnswer: 'works' | 'unavailable' | 'refused'
  exchangedCodes: string[]
  renewedTokens: string[]
  userInfoTokens: string[]
  /** Starts the API's 8 hours. */
  enterPassword: () => void
  fetch: Mock<typeof fetch>
}

/**
 * Stands in for the API's sign-in addresses. It has its own correct clock, so that tests can set
 * the device's clock wrong.
 */
export function createFakeSignInApi() {
  const correctTimeAtStart = Date.UTC(2027, 0, 4, 9) / 1000
  const readSeconds = () =>
    correctTimeAtStart + Math.floor(performance.now() / 1000)
  let passwordEnteredAt = readSeconds()
  let tokenCount = 0

  const api: FakeSignInApi = {
    person: { given_name: 'Pat', family_name: 'Example' },
    renewalAnswer: 'works',
    codeAnswer: 'works',
    exchangedCodes: [],
    renewedTokens: [],
    userInfoTokens: [],
    enterPassword: () => {
      passwordEnteredAt = readSeconds()
    },
    fetch: vi.fn<typeof fetch>(async (input, init) => {
      const address = new URL(String(input))
      if (address.pathname === '/connect/userinfo') {
        api.userInfoTokens.push(
          new Headers(init?.headers).get('Authorization') ?? '',
        )
        return Response.json({ sub: 'user-1', ...api.person })
      }

      const form = new URLSearchParams(String(init?.body))
      if (form.get('grant_type') === 'authorization_code') {
        api.exchangedCodes.push(form.get('code')!)
        switch (api.codeAnswer) {
          case 'works':
            return createTokens()
          case 'unavailable':
            return unavailable()
          case 'refused':
            return refused()
        }
      }

      api.renewedTokens.push(form.get('refresh_token')!)
      switch (api.renewalAnswer) {
        case 'works':
          return createTokens()
        case 'offline':
          throw new TypeError('Failed to fetch')
        case 'unavailable':
          return unavailable()
        case 'refused':
          return refused()
      }
    }),
  }

  function refused() {
    return Response.json({ error: 'invalid_grant' }, { status: 400 })
  }

  function unavailable() {
    return Response.json({ error: 'temporarily_unavailable' }, { status: 503 })
  }

  function createTokens() {
    tokenCount++
    const claims = {
      sub: 'user-1',
      sid: 'session-1',
      iss: 'http://localhost:5080/',
      aud: 'operations-portal',
      azp: 'operations-portal',
      auth_time: passwordEnteredAt,
      iat: readSeconds(),
      exp: readSeconds() + 1200,
    }
    return Response.json({
      access_token: `access-token-${tokenCount}`,
      refresh_token: `refresh-token-${tokenCount}`,
      id_token: `${encode({ alg: 'RS256' })}.${encode(claims)}.signature`,
      token_type: 'Bearer',
      scope: 'openid offline_access',
      expires_in: 300,
    })
  }

  return api
}

function encode(value: object) {
  return btoa(JSON.stringify(value))
    .replaceAll('+', '-')
    .replaceAll('/', '_')
    .replaceAll('=', '')
}

/** Delivers messages at once, and never to the channel that sent them. */
export class FakeBroadcastChannel extends EventTarget {
  static readonly openChannels = new Set<FakeBroadcastChannel>()
  readonly received: unknown[] = []

  constructor(readonly name: string) {
    super()
    FakeBroadcastChannel.openChannels.add(this)
  }

  postMessage(data: unknown) {
    for (const channel of FakeBroadcastChannel.openChannels) {
      if (channel !== this && channel.name === this.name) {
        channel.received.push(data)
        channel.dispatchEvent(new MessageEvent('message', { data }))
      }
    }
  }

  close() {
    FakeBroadcastChannel.openChannels.delete(this)
  }
}
