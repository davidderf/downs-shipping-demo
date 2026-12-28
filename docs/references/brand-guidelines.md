# DOWNS Brand Guidelines

How to use the DOWNS logo, colors and fonts when you build a page.

Colors and fonts are defined once, in [theme.css](../../src/apps/operations-portal/web/src/theme/theme.css). In CSS, use the property names, such as `var(--color-ink)`, never the values. A test fails if any other CSS file defines a color.

## Logo

| File                                                                                        | Use                                                                           |
| ------------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------- |
| [downs-logo.svg](../../src/apps/operations-portal/web/src/brand/downs-logo.svg)             | The full-color logo, on white                                                 |
| [downs-logo-white.svg](../../src/apps/operations-portal/web/src/brand/downs-logo-white.svg) | The white logo, on DOWNS blue or darker                                       |
| [icon.svg](../../src/apps/operations-portal/web/public/icon.svg)                            | The browser tab icon, and anywhere the logo would be less than 48 pixels high |

- Don't recolor, stretch or redraw the logo.
- Don't show the full logo less than 48 pixels high. Its details blur together.
- The header already shows the logo on every page, so a page doesn't need its own.

## Colors

| Name         | Property               | Value     | Use                                                             | On White | On Mist |
| ------------ | ---------------------- | --------- | --------------------------------------------------------------- | -------- | ------- |
| DOWNS blue   | `--color-downs-blue`   | `#0574a6` | Buttons, links                                                  | 5.2:1    | 4.8:1   |
| Deep blue    | `--color-deep-blue`    | `#055f88` | Button hover, keyboard outline                                  | 7.0:1    | 6.5:1   |
| Turquoise    | `--color-turquoise`    | `#15bec7` | Decoration only                                                 | 2.3:1    | 2.1:1   |
| Ink          | `--color-ink`          | `#0b2f42` | Headings and main text                                          | 14.0:1   | 13.1:1  |
| Slate        | `--color-slate`        | `#4a6472` | Secondary text, such as "Loading…"                              | 6.3:1    | 5.8:1   |
| Mist         | `--color-mist`         | `#f3f8fa` | Page background                                                 | n/a      | n/a     |
| White        | `--color-white`        | `#ffffff` | Header background, and text on DOWNS blue or Deep blue          | n/a      | n/a     |
| Error red    | `--color-error-red`    | `#d32f2f` | Errors only                                                     | 5.0:1    | 4.7:1   |
| Divider gray | `--color-divider-gray` | `#c5d6de` | The header's line between the logo and "Operations Portal" only | n/a      | n/a     |

DOWNS blue and Turquoise come straight from the logo. Error red and Divider gray are not brand colors.

There is no dark mode. Pages look the same whatever the device's setting.

## Contrast

- Normal text needs at least 4.5:1 against its background. Large text needs at least 3:1. Large means 24 pixels or more, or bold and about 19 pixels or more.
- Turquoise is too light for text on White or Mist. Don't use it as the only sign of anything, such as which item is selected.
- Don't rely on color alone. An error always has the warning icon as well as Error red.
- When you put text on a new background, add the pair to [theme.test.ts](../../src/apps/operations-portal/web/src/theme/theme.test.ts), which checks it for you.
- Every link and button needs a visible outline when reached with the keyboard. The shared styles add one in Deep blue. On a blue background, use White instead.

## Fonts

| Font   | Property         | Use                            | License                                                                                               |
| ------ | ---------------- | ------------------------------ | ----------------------------------------------------------------------------------------------------- |
| Nunito | `--font-heading` | Headings and the portal's name | [SIL Open Font License](../../src/apps/operations-portal/web/public/font-licenses/nunito-LICENSE.txt) |
| Inter  | `--font-body`    | Everything else                | [SIL Open Font License](../../src/apps/operations-portal/web/public/font-licenses/inter-LICENSE.txt)  |

The portal serves both fonts itself. Don't load fonts from another address. Keep each license file in `public/font-licenses/`, because the font license requires every published copy to include it.

## Left navigation

Not built yet. The first feature that adds a menu follows these rules:

- DOWNS blue background, White text (5.2:1) and a White keyboard outline.
- Turquoise is only 2.3:1 on DOWNS blue, so don't use it for text there or as the only sign of the selected item.
