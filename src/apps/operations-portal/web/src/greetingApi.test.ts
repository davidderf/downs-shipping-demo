import { describe, expect, it, vi } from 'vitest'
import { fetchGreeting } from './greetingApi'

function stubFetch(response: Response) {
  const fakeFetch = vi.fn<typeof fetch>().mockResolvedValue(response)
  vi.stubGlobal('fetch', fakeFetch)
  return fakeFetch
}

describe('fetchGreeting', () => {
  it.each(['http://localhost:5080', 'http://localhost:5080/'])(
    'requests the greeting from the API at %s',
    async (apiBaseUrl) => {
      window.downsConfig = { apiBaseUrl }
      const fakeFetch = stubFetch(Response.json({ message: 'Hello' }))

      await expect(fetchGreeting()).resolves.toBe('Hello')

      expect(String(fakeFetch.mock.calls[0][0])).toBe(
        'http://localhost:5080/api/greeting',
      )
    },
  )

  it.each([
    [
      'an error status',
      () => Response.json({ message: 'Hello' }, { status: 500 }),
    ],
    ['an HTML page', () => new Response('<!doctype html><p>Hello</p>')],
    ['no message', () => Response.json({})],
    ['a message that is not text', () => Response.json({ message: 5 })],
    ['an empty message', () => Response.json({ message: '' })],
    ['an empty reply', () => Response.json(null)],
  ])('rejects %s', async (_case, createResponse) => {
    stubFetch(createResponse())

    await expect(fetchGreeting()).rejects.toThrow()
  })

  it('rejects when the page settings did not load', async () => {
    delete window.downsConfig
    stubFetch(Response.json({ message: 'Hello' }))

    await expect(fetchGreeting()).rejects.toThrow()
  })
})
