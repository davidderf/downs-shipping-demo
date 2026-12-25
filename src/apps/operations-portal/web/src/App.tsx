import { useEffect, useState } from 'react'
import './App.css'
import { fetchGreeting } from './greetingApi'

export function App() {
  const [greeting, setGreeting] = useState<string>()
  const [hasFailed, setHasFailed] = useState(false)
  const [isRetrying, setIsRetrying] = useState(false)

  async function loadGreeting() {
    try {
      setGreeting(await fetchGreeting())
      setHasFailed(false)
    } catch (error) {
      console.warn('Could not load the greeting', {
        errorType: error instanceof Error ? error.name : typeof error,
      })
      setHasFailed(true)
    }
  }

  async function tryAgain() {
    setIsRetrying(true)
    await loadGreeting()
    setIsRetrying(false)
  }

  useEffect(() => {
    void loadGreeting()
  }, [])

  return (
    <main>
      <h1>Operations Portal</h1>
      {hasFailed ? (
        <>
          <p role="alert">
            We&apos;re having trouble loading this page. Please try again in a
            few minutes.
          </p>
          <button type="button" onClick={tryAgain} disabled={isRetrying}>
            Try again
          </button>
        </>
      ) : (
        greeting && <p>{greeting}</p>
      )}
    </main>
  )
}
