import { useEffect, useState } from 'react'
import './App.css'
import { fetchGreeting } from './greetingApi'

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
    <main>
      <h1>Operations Portal</h1>
      {isLoading ? (
        <p role="status">Loading…</p>
      ) : hasFailed ? (
        <>
          <p role="alert">
            We&apos;re having trouble loading this page. Please try again in a
            few minutes.
          </p>
          <button type="button" onClick={loadGreeting}>
            Try again
          </button>
        </>
      ) : (
        <p>{greeting}</p>
      )}
    </main>
  )
}
