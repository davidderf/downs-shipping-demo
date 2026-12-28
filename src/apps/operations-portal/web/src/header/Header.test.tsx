import { render, screen, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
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
})
