import {
  useEffect,
  useState,
  useSyncExternalStore,
  type ReactNode,
} from 'react'
import { TroubleMessage } from '../trouble/TroubleMessage'
import {
  createSignInClient,
  type SignedIn,
  type SignInSettings,
} from './signInClient'

/** Shows its content only to someone who is signed in, and sends everyone else to sign in. */
export function SignInGate({
  settings,
  children,
}: {
  settings: SignInSettings
  children: (signedIn: SignedIn) => ReactNode
}) {
  const [client] = useState(() => createSignInClient(settings))
  const state = useSyncExternalStore(client.subscribe, client.getState)
  useEffect(() => client.connect(), [client])

  switch (state.name) {
    case 'loading':
      return (
        <main>
          <p role="status">Loading…</p>
        </main>
      )
    case 'trouble':
      return (
        <main>
          <TroubleMessage onTryAgain={client.tryAgain} />
        </main>
      )
    case 'signedIn':
      return children(state)
  }
}
