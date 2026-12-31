import { useEffect, useState } from 'react'
import './App.css'
import { fetchGreeting } from './greetingApi'
import { Header } from './header/Header'
import type { SignedIn } from './signIn/signInClient'
import { SignInGate } from './signIn/SignInGate'
import { TroubleMessage } from './trouble/TroubleMessage'

export function App() {
  if (!window.downsConfig) {
    return (
      <>
        <Header />
        <main>
          <TroubleMessage onTryAgain={() => window.location.reload()} />
        </main>
      </>
    )
  }

  return (
    <SignInGate
      settings={{
        apiBaseUrl: window.downsConfig.apiBaseUrl,
        clientId: 'operations-portal',
      }}
    >
      {(signedIn) => <HomePage {...signedIn} />}
    </SignInGate>
  )
}

function HomePage({ person, getAccessToken, signOut }: SignedIn) {
  const [greeting, setGreeting] = useState<string>()
  const [hasFailed, setHasFailed] = useState(false)
  const [isLoading, setIsLoading] = useState(true)

  async function loadGreeting() {
    setIsLoading(true)
    try {
      setGreeting(await fetchGreeting(await getAccessToken()))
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
      <Header person={person} onSignOut={signOut} />
      <main>
        {isLoading ? (
          <p role="status">Loading…</p>
        ) : hasFailed ? (
          <TroubleMessage onTryAgain={loadGreeting} />
        ) : (
          <p>{greeting}</p>
        )}
      </main>
    </>
  )
}
