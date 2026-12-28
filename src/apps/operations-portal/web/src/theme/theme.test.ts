import { describe, expect, it } from 'vitest'
import fontsCss from './fonts.css?raw'
import themeCss from './theme.css?raw'

const allCss = import.meta.glob<string>('../**/*.css', {
  query: '?raw',
  import: 'default',
  eager: true,
})

function themeValue(name: string) {
  const value = themeCss.match(new RegExp(`${name}:\\s*([^;]+);`))?.[1]
  if (!value) throw new Error(`theme.css does not define ${name}`)
  return value
}

// WCAG 2 relative luminance and contrast ratio
function luminance(hexColor: string) {
  const [red, green, blue] = [1, 3, 5].map((start) => {
    const channel = parseInt(hexColor.slice(start, start + 2), 16) / 255
    return channel <= 0.04045
      ? channel / 12.92
      : ((channel + 0.055) / 1.055) ** 2.4
  })
  return 0.2126 * red + 0.7152 * green + 0.0722 * blue
}

function contrast(firstColor: string, secondColor: string) {
  const [darker, lighter] = [
    luminance(firstColor),
    luminance(secondColor),
  ].sort((a, b) => a - b)
  return (lighter + 0.05) / (darker + 0.05)
}

function hasCharacter(fontFace: string, character: string) {
  const codePoint = character.codePointAt(0)!
  return [...fontFace.matchAll(/U\+([\dA-F]+)(?:-([\dA-F]+))?/gi)].some(
    ([, first, last = first]) =>
      codePoint >= parseInt(first, 16) && codePoint <= parseInt(last, 16),
  )
}

describe('theme', () => {
  it('measures contrast correctly', () => {
    expect(contrast('#000000', '#ffffff')).toBeCloseTo(21)
    expect(contrast('#15bec7', '#ffffff')).toBeLessThan(3)
  })

  it.each([
    ['ink', 'white'],
    ['ink', 'mist'],
    ['slate', 'white'],
    ['slate', 'mist'],
    ['downs-blue', 'white'],
    ['downs-blue', 'mist'],
    ['deep-blue', 'white'],
    ['deep-blue', 'mist'],
    ['error-red', 'white'],
    ['error-red', 'mist'],
    ['white', 'downs-blue'],
    ['white', 'deep-blue'],
  ])('keeps %s on %s readable', (text, background) => {
    expect(
      contrast(
        themeValue(`--color-${text}`),
        themeValue(`--color-${background}`),
      ),
    ).toBeGreaterThanOrEqual(4.5)
  })

  it('defines colors only in the theme', () => {
    const colorValue = /#[\da-f]{3,8}\b|\b(?:rgb|hsl)a?\(/i
    const filesWithColors = Object.keys(allCss).filter((file) =>
      colorValue.test(allCss[file]),
    )

    expect(filesWithColors).toEqual(['./theme.css'])
  })

  it('downloads the extended Latin fonts only for text that needs them', () => {
    const extendedFonts = (
      fontsCss.match(/@font-face\s*{[^}]*}/g) ?? []
    ).filter((fontFace) => fontFace.includes('-latin-ext.woff2'))

    expect(extendedFonts).toHaveLength(2)
    for (const fontFace of extendedFonts) {
      expect(hasCharacter(fontFace, 'Ł')).toBe(true)
      for (const character of ['a', '.', ' ', '\u00a0']) {
        expect(hasCharacter(fontFace, character)).toBe(false)
      }
    }
  })

  it('shows text before the fonts load', () => {
    const fontFaces = fontsCss.match(/@font-face\s*{[^}]*}/g) ?? []

    expect(fontFaces).toHaveLength(4)
    for (const fontFace of fontFaces) {
      expect(fontFace).toMatch(/font-display:\s*swap;/)
    }
    expect(themeValue('--font-heading')).toMatch(/, sans-serif$/)
    expect(themeValue('--font-body')).toMatch(/, sans-serif$/)
  })
})
