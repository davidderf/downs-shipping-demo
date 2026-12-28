import downsLogo from '../brand/downs-logo.svg'
import './Header.css'

export function Header() {
  return (
    <header className="portal-header">
      <a href="/">
        <img src={downsLogo} alt="DOWNS Operations Portal Home" />
      </a>
      <h1>Operations Portal</h1>
    </header>
  )
}
