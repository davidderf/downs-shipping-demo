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

      await expect(fetchGreeting('access-token')).resolves.toBe('Hello')

      expect(String(fakeFetch.mock.calls[0][0])).toBe(
        'http://localhost:5080/api/greeting',
      )
      const headers = new Headers(fakeFetch.mock.calls[0][1]?.headers)
      expect(headers.get('Authorization')).toBe('Bearer access-token')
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

    await expect(fetchGreeting('access-token')).rejects.toThrow()
  })

  describe('when the API is too slow', () => {
    const timeoutError = new DOMException('Took too long', 'TimeoutError')

    function stubTimeout() {
      const controller = new AbortController()
      const createTimeout = vi
        .spyOn(AbortSignal, 'timeout')
        .mockReturnValue(controller.signal)
      return { controller, createTimeout }
    }

    it('gives the request a 60-second limit', async () => {
      const { controller, createTimeout } = stubTimeout()
      const fakeFetch = stubFetch(Response.json({ message: 'Hello' }))

      await fetchGreeting('access-token')

      expect(createTimeout).toHaveBeenCalledWith(60_000)
      expect(fakeFetch.mock.calls[0][1]?.signal).toBe(controller.signal)
    })

    it('rejects when no response arrives in time', async () => {
      const { controller } = stubTimeout()
      vi.stubGlobal(
        'fetch',
        vi.fn<typeof fetch>(
          (_url, options) =>
            new Promise((_resolve, reject) => {
              options?.signal?.addEventListener('abort', () =>
                reject(options.signal?.reason),
              )
            }),
        ),
      )

      const greeting = fetchGreeting('access-token')
      controller.abort(timeoutError)

      await expect(greeting).rejects.toBe(timeoutError)
    })

    it('rejects when the response never finishes', async () => {
      const { controller } = stubTimeout()
      let markReadingStarted = () => {}
      const readingStarted = new Promise<void>((resolve) => {
        markReadingStarted = resolve
      })
      vi.stubGlobal(
        'fetch',
        vi.fn<typeof fetch>(async (_url, options) => {
          const unfinishedBody = new ReadableStream({
            start(stream) {
              options?.signal?.addEventListener('abort', () =>
                stream.error(options.signal?.reason),
              )
            },
            pull: () => markReadingStarted(),
          })
          return new Response(unfinishedBody)
        }),
      )

      const greeting = fetchGreeting('access-token')
      await readingStarted
      controller.abort(timeoutError)

      await expect(greeting).rejects.toBe(timeoutError)
    })
  })

  it('rejects when the page settings did not load', async () => {
    delete window.downsConfig
    stubFetch(Response.json({ message: 'Hello' }))

    await expect(fetchGreeting('access-token')).rejects.toThrow()
  })
})
