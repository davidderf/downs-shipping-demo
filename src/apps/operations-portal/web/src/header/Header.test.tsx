import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import downsLogoSvg from '../brand/downs-logo.svg?raw'
import { Header } from './Header'

describe('Header', () => {
  it('links the logo to the home page', () => {
    render(<Header />)

    const logoLink = screen.getByRole('link', {
      name: 'DOWNS Operations Portal Home',
    })

    expect(logoLink).toHaveAttribute('href', '/')
    // The name must come from the image, so that it shows if the logo can't load
    expect(
      within(logoLink).getByAltText('DOWNS Operations Portal Home'),
    ).toBeVisible()
  })

  it("keeps the logo's space free while it loads", () => {
    const [, , logoWidth, logoHeight] = downsLogoSvg
      .match(/viewBox="([^"]+)"/)![1]
      .split(' ')
      .map(Number)
    render(<Header />)

    const link = screen.getByRole('link')
    const imageHeight = parseFloat(
      getComputedStyle(within(link).getByRole('img')).height,
    )

    // If this space is too small, the portal's name jumps when the logo arrives
    expect(parseFloat(getComputedStyle(link).minWidth)).toBeCloseTo(
      (imageHeight * logoWidth) / logoHeight,
      1,
    )
  })

  it('leaves other headers on the page unstyled', () => {
    render(
      <>
        <Header />
        <article>
          <header data-testid="article-header" />
        </article>
      </>,
    )

    const articleHeader = getComputedStyle(screen.getByTestId('article-header'))

    expect(articleHeader.display).toBe('block')
    expect(articleHeader.borderBottomStyle).toBe('none')
  })

  it("shows the portal's name", () => {
    render(<Header />)

    const header = screen.getByRole('banner')

    expect(
      within(header).getByRole('heading', {
        level: 1,
        name: 'Operations Portal',
      }),
    ).toBeVisible()
  })

  it('shows who is signed in, and signs out with the keyboard', async () => {
    const signOut = vi.fn()
    render(
      <Header
        person={{ firstName: 'Zo�', lastName: "O'Example" }}
        onSignOut={signOut}
      />,
    )

    expect(
      within(screen.getByRole('banner')).getByText("Zo� O'Example"),
    ).toBeVisible()
    await userEvent.tab()
    await userEvent.tab()
    expect(screen.getByRole('button', { name: 'Sign out' })).toHaveFocus()
    await userEvent.keyboard('{Enter}')

    expect(signOut).toHaveBeenCalledTimes(1)
  })

  it('has no Sign out button when nobody is signed in', () => {
    render(<Header />)

    expect(screen.queryByRole('button')).not.toBeInTheDocument()
  })
})
