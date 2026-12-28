# DOWNS Look Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use executing-plans to implement this plan task-by-task.

**Goal:** Every Operations Portal page has one readable DOWNS look, defined in one theme file and explained in brand guidelines.

**Architecture:** `theme.css` holds every color and font as a CSS custom property, and the other stylesheets use only those. A `Header` component shows the logo above the page's content. Fonts, logo and icon are files inside the `web` folder, so the portal serves them itself.

**Tech Stack:** React 19, TypeScript, Vite 8, Vitest 5, plain CSS, nginx. No new dependencies.

**Spec:** [design.md](design.md)

**Issue:** #17 "The portal has a consistent DOWNS look"

**Branch:** `feature/17-portal-downs-look`

## Global Constraints

- Paths are relative to `src/apps/operations-portal/web/` unless they start with `docs/` or `README.md`.
- Colors: DOWNS blue `#0574a6`, Deep blue `#055f88`, Turquoise `#15bec7`, Ink `#0b2f42`, Slate `#4a6472`, Mist `#f3f8fa`, White `#ffffff`, Error red `#d32f2f`, Divider gray `#c5d6de`. Only `theme.css` and the SVG files contain color values.
- Turquoise is never used for text or as the only sign of state.
- Divider gray is used only for the line between the logo and "Operations Portal".
- Text contrast is at least 4.5:1.
- Nothing loads from another address.
- Don't change the logo's shapes or colors.
- "Loading…" uses the single `…` character. The friendly message's wording doesn't change.
- Don't build the left navigation, dark mode or anything for the tracker.
- Zero warnings. Run Prettier only on changed files.

## Review Focus

1. A font is slow or fails to load: the text shows straight away in the device's own sans-serif font (Task 1).
2. A place name uses extended Latin letters, such as "Łódź": every letter shows in the same font (Task 1).
3. The logo fails to load: the link still shows and announces "DOWNS Operations Portal home" (Task 2).
4. Someone zooms to 200% on a phone: the header wraps, and nothing is cut off or scrolls sideways (Task 2).
5. Windows high contrast mode is on: the button's edge and the keyboard outline are still visible (Task 1).

---

### Task 1: Theme, fonts and page styles

**Files:**

- Create in `src/theme/`: `theme.css`, `fonts.css`, `theme.test.ts`
- Create in `src/theme/fonts/`: `nunito-latin.woff2`, `nunito-latin-ext.woff2`, `nunito-LICENSE.txt`, `inter-latin.woff2`, `inter-latin-ext.woff2`, `inter-LICENSE.txt`
- Modify: `src/main.tsx`, `src/App.tsx`, `src/App.css`, `src/App.test.tsx`, `vite.config.ts`, `README.md`

**Interfaces:**

- Produces, on `:root` in `theme.css`:
  - `--color-downs-blue`, `--color-deep-blue`, `--color-turquoise`, `--color-ink`, `--color-slate`, `--color-mist`, `--color-white`, `--color-error-red`, `--color-divider-gray`
  - `--font-heading` (`'Nunito', system-ui, sans-serif`) and `--font-body` (`'Inter', system-ui, sans-serif`)

- **Step 1: Set `css: true`** under `test` in `vite.config.ts`, with a comment saying why: without it, Vitest gives tests empty text for CSS files.
- **Step 2: Write the failing theme tests** in `theme.test.ts`. Read the CSS with Vite's `?raw` imports, and `import.meta.glob('../**/*.css', …)` for the third test. A small helper in the test file works out the WCAG contrast ratio.

| Test                                    | Asserts                                                                                                                                |
| --------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------- |
| `keeps <text> on <background> readable` | At least 4.5 for Ink, Slate, DOWNS blue, Deep blue and Error red, each on White and on Mist, and for White on DOWNS blue and Deep blue |
| `measures contrast correctly`           | Black on white is 21, and `#15bec7` on white is below 3                                                                                |
| `defines colors only in the theme`      | No CSS file except `theme.css` contains a hex, `rgb(` or `hsl(` color                                                                  |
| `shows text before the fonts load`      | Every `@font-face` in `fonts.css` has `font-display: swap`, and both font properties end in `sans-serif`                               |

- **Step 3: Write the failing page test** in `App.test.tsx`: `hides the error icon from screen readers`. After a failure, the alert contains an `svg` with `aria-hidden="true"`, and its text is still exactly the friendly message.
- **Step 4: Run** `npm test`. Expected: the new tests fail and the existing ones pass.
- **Step 5: Add the fonts.** Download the npm archives of `@fontsource-variable/nunito` 6.0.1 and `@fontsource-variable/inter` 6.0.1 to a temporary folder, without installing them. From each, copy `files/<font>-latin-wght-normal.woff2`, `files/<font>-latin-ext-wght-normal.woff2` and `LICENSE`, renamed as listed above.
- **Step 6: Write `fonts.css`** with four `@font-face` rules. Take each file's `unicode-range` and `font-weight` range from the package's `index.css`, so that browsers download the extended file only when a page needs it. Name the families `Nunito` and `Inter`.
- **Step 7: Write `theme.css`,** and import both files in `main.tsx` before `App`.
- **Step 8: Style the page** in `App.css`, using only theme properties:
  - `color-scheme: only light` on `:root`. Mist background, Ink text, body font. Keep `overflow-wrap: anywhere`.
  - "Loading…" is Slate. The alert is Error red, with a warning triangle drawn as an inline SVG in `App.tsx` using `currentColor`.
  - **Try again** is DOWNS blue with White text, Deep blue on hover, and at least 44 pixels high. It has a 1-pixel transparent border, which high contrast mode makes visible.
  - `:focus-visible` on links and buttons is a 3-pixel Deep blue `outline` with a 3-pixel offset. Don't use `box-shadow`, which high contrast mode removes.
- **Step 9: Add a line to "Credits and license"** in `README.md`: Nunito and Inter are used under the SIL Open Font License, with links to the two license files.
- **Step 10: Run** `npm test` and `npm run build`. Expected: all pass with no warnings.
- **Step 11: Check in a browser** with `npm run dev`: all three states, dark mode, high contrast mode, the keyboard outline, and "Łódź" typed into the greeting with the developer tools. Block the font files and check that the text still shows.
- **Step 12: Format, stage and stop for review.** Commit: `#17 feature: Add DOWNS colors and fonts`

### Task 2: Header, logo and browser tab

**Files:**

- Create in `src/header/`: `Header.tsx`, `Header.css`, `Header.test.tsx`
- Create in `src/brand/`: `downs-logo.svg`, `downs-logo-white.svg`
- Create: `public/icon.svg`
- Modify: `index.html`, `src/App.tsx`, `src/App.css`, `src/App.test.tsx`, `container.test.sh`

**Interfaces:**

- Consumes: the theme properties from Task 1
- Produces: `export function Header()`, which takes no props

- **Step 1: Add the logo files.** The owner's originals are `downs-logo.svg` and `downs-logo-white.svg` in `D:\Downloads\Photos\downs`. Ignore the trial folder there. In each copy, remove the `<metadata>` element and the `xmlns:c2pa` attribute, and change `viewBox` to `586 716 876 606`. Change nothing else.
- **Step 2: Create `public/icon.svg`.** Use `viewBox="519 1068 290 290"`, a DOWNS blue square covering it with `rx="60"`, and the logo's `letter-d` path in White.
- **Step 3: Write the failing component tests.**

| File              | Test                                                        | Asserts                                                                                           |
| ----------------- | ----------------------------------------------------------- | ------------------------------------------------------------------------------------------------- |
| `Header.test.tsx` | `links the logo to the home page`                           | A link named exactly `DOWNS Operations Portal home` has `href="/"`. The name is the image's `alt` |
| `Header.test.tsx` | `shows the portal's name`                                   | A level 1 heading reads `Operations Portal`, inside the `banner` landmark                         |
| `App.test.tsx`    | `shows the header while loading, on success and on failure` | The `banner` is visible with the greeting, with `Loading…` and with the friendly message          |

- **Step 4: Write the failing container checks** in `container.test.sh`, using its `check` helper. Find the file addresses in the served page, stylesheet and script, because the build adds a hash to each name.

| Check                 | Expected                                                                                              |
| --------------------- | ----------------------------------------------------------------------------------------------------- |
| `title`               | The page contains `<title>DOWNS Operations Portal</title>` once                                       |
| `icon`                | The address in the page's `rel="icon"` link returns 200 and `image/svg+xml`                           |
| `logo`                | The `downs-logo` address in the script returns 200 and `image/svg+xml`                                |
| `fonts`               | The stylesheet names 4 different `.woff2` addresses, and each returns 200 and `font/woff2`            |
| `no-other-address`    | No `src`, `href`, `url(` or `@import` in the page or stylesheet starts with `http:`, `https:` or `//` |
| `white-logo-not-used` | The script doesn't contain `downs-logo-white`                                                         |

- **Step 5: Run** `npm test`. From the repo root, run `docker compose build web`, then `bash src/apps/operations-portal/web/container.test.sh downs-shipping-demo-web`. Expected: the new component tests and the `title`, `icon` and `logo` checks fail. `fonts` already passes because of Task 1.
- **Step 6: Implement.**
  - `Header` is a `<header>` with the logo link, then the `<h1>`. `App` shows it above `<main>`, and the `<h1>` moves out of `<main>`.
  - White background and a 3-pixel Turquoise bottom border. The logo is 60 pixels high, or 48 when the screen is 480 pixels wide or less. The name uses the heading font and has a 1-pixel Divider gray line on its left.
  - Let the header wrap (`flex-wrap: wrap`), so that zoomed text moves below the logo. The line moves with the name.
  - `index.html` gets the title `DOWNS Operations Portal` and `<link rel="icon" type="image/svg+xml" href="/icon.svg" />`.
- **Step 7: Run** `npm test`, `npm run build`, and the container commands from Step 5. Expected: all pass with no warnings.
- **Step 8: Check in a browser:** 375 pixels wide, 200% zoom at that width, the Tab key going to the logo and then the button, the tab icon, the network requests, and the logo's file blocked. Change `--color-downs-blue`, confirm that every use changes, then change it back. Record the results for the pull request.
- **Step 9: Format, stage and stop for review.** Commit: `#17 feature: Add DOWNS header, logo and tab icon`

### Task 3: Brand guidelines

**Files:**

- Create: `docs/references/brand-guidelines.md`
- Modify: `docs/references/project-context.md`

- **Step 1: Write the guidelines** for people building later features. Keep them to about one page:
  - **Logo:** links to both logo files and the icon. Use the full-color logo on white and the white logo on DOWNS blue or darker. Don't recolor, stretch or redraw it, and don't show the full logo below 48 pixels high. Use the icon for anything smaller.
  - **Colors:** the design's color table, with a link to `theme.css`. Use the property names in code, never the values.
  - **Contrast:** at least 4.5:1 for normal text and 3:1 for large text. Turquoise is decoration only. Error red is for errors only and always has an icon. Divider gray is only for the header's line. Add each new text and background pair to `theme.test.ts`.
  - **Fonts:** Nunito for headings and Inter for everything else, with links to their license files.
  - **Left navigation:** the design's rules, marked as not built yet.
- **Step 2: Add a row** to the Decisions table in `project-context.md`, after "Images": "Look" | "One DOWNS look, from the logo. Colors and fonts are CSS custom properties in one theme file, light mode only. See the [brand guidelines](brand-guidelines.md)".
- **Step 3: Check** that every link opens, and that every color value and name matches `theme.css`.
- **Step 4: Format, stage and stop for review.** Commit: `#17 task: Add brand guidelines`

## Closing Checks

- From the repo root: `dotnet clean`, `dotnet build` and `dotnet test`. In the `web` folder: `npm test` and `npm run build`. Then the container commands from Task 2. Expected: zero warnings, all pass.
- Go through each acceptance criterion in #17 and name the test or recorded browser check that proves it.
