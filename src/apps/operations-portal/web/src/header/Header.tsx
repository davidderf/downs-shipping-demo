import downsLogo from '../brand/downs-logo.svg'
import type { SignedInPerson } from '../signIn/signInClient'
import './Header.css'

export function Header({
  person,
  onSignOut,
}: {
  person?: SignedInPerson
  onSignOut?: () => void
}) {
  return (
    <header className="portal-header">
      <a href="/">
        <img src={downsLogo} alt="DOWNS Operations Portal Home" />
      </a>
      <h1>Operations Portal</h1>
      {person && (
        <div className="portal-header-person">
          <span>
            {person.firstName} {person.lastName}
          </span>
          <button type="button" onClick={onSignOut}>
            Sign out
          </button>
        </div>
      )}
    </header>
  )
}
