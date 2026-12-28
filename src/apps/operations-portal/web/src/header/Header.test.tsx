import { render, screen, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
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
})
