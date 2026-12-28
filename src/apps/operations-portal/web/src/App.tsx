import { useEffect, useState } from 'react'
import './App.css'
import { fetchGreeting } from './greetingApi'
import { Header } from './header/Header'

export function App() {
  const [greeting, setGreeting] = useState<string>()
  const [hasFailed, setHasFailed] = useState(false)
  const [isLoading, setIsLoading] = useState(true)

  async function loadGreeting() {
    setIsLoading(true)
    try {
      setGreeting(await fetchGreeting())
      setHasFailed(false)
    } catch (error) {
      console.warn('Could not load the greeting', {
        errorType: error instanceof Error ? error.name : typeof error,
      })
      setHasFailed(true)
    }
    setIsLoading(false)
  }

  useEffect(() => {
    void loadGreeting()
  }, [])

  return (
    <>
      <Header />
      <main>
        {isLoading ? (
          <p role="status">Loading…</p>
        ) : hasFailed ? (
          <>
            <p role="alert">
              <svg viewBox="0 0 24 24" aria-hidden="true">
                <path
                  fill="currentColor"
                  fillRule="evenodd"
                  d="M12 2 1 21h22L12 2Zm-1.2 7h2.4v6h-2.4V9Zm0 7.6h2.4V19h-2.4v-2.4Z"
                />
              </svg>
              <span>
                We&apos;re having trouble loading this page. Please try again in
                a few minutes.
              </span>
            </p>
            <button type="button" onClick={loadGreeting}>
              Try again
            </button>
          </>
        ) : (
          <p>{greeting}</p>
        )}
      </main>
    </>
  )
}
