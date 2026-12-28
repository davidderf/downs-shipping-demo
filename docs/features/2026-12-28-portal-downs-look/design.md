# The portal has a consistent DOWNS look

**Issue:** #17 (task 1.4 of #1)

**Branch:** `feature/17-portal-downs-look`

**PHI, PII or money:** No. This changes only how the page looks. It adds no data, requests or storage.

## Why

The portal has no branding, so each later feature would have to invent its own look. One look, taken from the DOWNS logo and written down once, keeps later pages consistent and easy to read.

## Goals

- Every portal page has a header with the DOWNS logo and "Operations Portal".
- Colors and fonts are defined in one file, and every page uses them from there.
- Text meets WCAG AA contrast, and the page works on a phone and with a keyboard.
- Someone building a later feature can follow the brand guidelines without asking.

## Not included

- Dark mode, tables, forms and status labels.
- The left navigation. Only its colors are decided here (see [Left navigation](#left-navigation)).
- Anything for the public tracker (#11).

## Constraints

- The colors come only from the full-color logo. Error red and the header's Divider gray are the exceptions.
- The logo's shapes and colors are not changed.
- Fonts, logo and icon come from the portal's own address.
- The page's Docker image is built from the `web` folder alone, so it can use only files inside that folder.

## Approaches

Header:

| Approach                            | Trade-off                                                                              |
| ----------------------------------- | -------------------------------------------------------------------------------------- |
| **White, full-color logo (chosen)** | Shows the logo as designed, and leaves solid blue for buttons and the later navigation |
| DOWNS blue, white logo              | Bolder, but the logo loses its two colors on every page                                |

Shared theme:

| Approach                                       | Trade-off                                                                                    |
| ---------------------------------------------- | -------------------------------------------------------------------------------------------- |
| **One CSS file of custom properties (chosen)** | No new dependency, and the Angular tracker could use the same file later                     |
| A theme written in TypeScript                  | Checked by the compiler, but tied to the React app                                           |
| A styling library                              | Ready-made components, but a dependency and a second set of names for a page with one button |

Fonts:

| Approach                            | Trade-off                                                                              |
| ----------------------------------- | -------------------------------------------------------------------------------------- |
| **Font files in the repo (chosen)** | The license files sit beside them, as the issue asks. Updating a font is a manual copy |
| Font packages from npm              | Easier updates, but two more dependencies, and the licenses are not in the repo        |

## Design

### Colors

| Name         | Value     | Use                                                         | On white | On Mist |
| ------------ | --------- | ----------------------------------------------------------- | -------- | ------- |
| DOWNS blue   | `#0574a6` | Buttons, links, later the left navigation's background      | 5.2:1    | 4.8:1   |
| Deep blue    | `#055f88` | Button hover, keyboard outline                              | 7.0:1    | 6.5:1   |
| Turquoise    | `#15bec7` | Decoration only, never text or the only sign of state       | 2.3:1    | 2.1:1   |
| Ink          | `#0b2f42` | Headings and main text                                      | 14.0:1   | 13.1:1  |
| Slate        | `#4a6472` | Secondary text, such as "Loading…"                          | 6.3:1    | 5.8:1   |
| Mist         | `#f3f8fa` | Page background                                             | n/a      | n/a     |
| White        | `#ffffff` | Header background, text on DOWNS blue and Deep blue         | n/a      | n/a     |
| Error red    | `#d32f2f` | Error messages only                                         | 5.0:1    | 4.7:1   |
| Divider gray | `#c5d6de` | The thin line between the logo and "Operations Portal" only | n/a      | n/a     |

- DOWNS blue and Turquoise are the logo's own colors. Deep blue, Ink, Slate and Mist are shades chosen to match its blue.
- The logo's globe is a second, nearly identical turquoise (`#24b7c2`). It stays in the logo and is not a theme color.
- Error red is not a brand color. It is there because people already read red as an error. An icon always goes with it, so color is never the only sign.
- Divider gray is not a brand color either. The owner chose to keep the line from the mockup. It is decoration, so it has no contrast requirement.

### Fonts

- **Nunito** for headings and the "Operations Portal" name. Its rounded ends echo the logo's lettering.
- **Inter** for everything else, because it is clear at small sizes.
- Both use the SIL Open Font License. The files cover Latin and extended Latin characters, so names such as "Łódź" display in the same font.
- If a font can't load, the device's own sans-serif font is used and the text still shows.

### Header

- White, with a thin Turquoise line below it. The logo is on the left, then a thin Divider gray line, then "Operations Portal".
- The logo links to the home page (`/`). Screen readers announce the link as "DOWNS Operations Portal home".
- It shows in every state: greeting, "Loading…" and error.
- "Operations Portal" stays the page's main heading until pages have headings of their own.
- On a phone, the logo, name and spacing shrink so that everything fits in 375 pixels.

### Page

- Content sits on Mist. The greeting is Ink and "Loading…" is Slate.
- The error message is Error red with a warning icon, which screen readers skip because the text says the same thing.
- **Try again** is a DOWNS blue button with white text, at least 44 pixels high.
- Links and buttons show a Deep blue outline when reached with the keyboard.
- The page tells the browser that it is light only, so dark mode doesn't recolor it.

### Browser tab

- The title is "DOWNS Operations Portal".
- The icon is the logo's "d" in white on a rounded DOWNS blue square. The full logo and the plane are unreadable at 16 pixels.
- The icon is an SVG. Browsers that don't support SVG tab icons show their default icon instead.

### Logo files

- The full-color and white logos are cropped to remove the empty space around the artwork, and the embedded content-credentials metadata is removed.
- The white logo is kept for dark or blue backgrounds. No page uses it yet, so it is not included in the built page.

### Left navigation

Decided now so that the first feature with a menu doesn't have to. Nothing is built.

- DOWNS blue background with white text (5.2:1) and a white keyboard outline.
- Turquoise on DOWNS blue is only 2.3:1, so it can't be used for text there or be the only sign of the selected item.

### Brand guidelines

- `docs/references/brand-guidelines.md` covers the logo files and how to use them, each color with its value and purpose, the fonts and their licenses, the contrast rules and the left navigation colors.
- It points to the theme file as the source of the color values.
- `project-context.md` gets a line pointing to it.

### Tests

| Kind      | Covers                                                                                                                     |
| --------- | -------------------------------------------------------------------------------------------------------------------------- |
| Page      | Header, logo link's name and address in every state, and the error icon hidden from screen readers                         |
| Theme     | Reads the theme file and fails if an approved text and background pair drops below 4.5:1                                   |
| Container | The built image serves the page title, icon, logo and fonts, and the page and its styles load nothing from another address |

Checked by hand in a browser and recorded in the pull request: 375-pixel width, dark mode, keyboard use, the tab icon, network requests, and that changing one theme color changes every place that uses it.

## Left to the builder

- File and component names, exact spacing and font sizes, following the approved mockup: white header, 60-pixel-high logo on desktop and 48 on a phone.
