# Contract: Site Styles

Which stylesheet owns what, and who loads it. Values come from [design-handoff.md](../design-handoff.md) sections 4, 5.1, 7 and 9 and are not repeated here.

Requirements: FR-001 (shared look), FR-002 (one definition), FR-003 (self-hosted fonts), FR-006 (nothing external), FR-019 (showcase captures unchanged), FR-020 (site bar), FR-025 (embedded hosts unchanged), FR-028 (no motion).

## Files

| File | Holds | Loaded by |
| --- | --- | --- |
| `site/css/site-shared.css` | Fonts, tokens, header, skip link, buttons | Every surface |
| `site/css/site.css` | Landing page | Landing page |
| `site/css/host-page.css` | The page shown when a host is opened directly | Both hosts, only when opened directly |
| `site/css/composer.css` | Layout under the bar, bar colours, preview frame | Composer page |
| `samples/A2Ui.Blazor.Gallery.Client/wwwroot/css/gallery.css` | Workbench | Playground, hosted gallery, `/wasm-stream`, capture page |

Load order in the Playground and hosted gallery: library stylesheets, `site-shared.css`, `gallery.css`. `gallery-theme.js` finds `gallery.css` by name to place the Composer preset before it, so that file keeps its name.

## `site-shared.css`

It may contain only:

- `@font-face` rules for Inter and JetBrains Mono, with addresses relative to the stylesheet (`../fonts/…`).
- Custom properties on `:root`: the `--site-*` names from hand-off 4.1, plus `--site-font` and `--site-font-mono`. Colours that differ by theme use `light-dark()`.
- Rules whose selectors start with a `.site-` class: `site-header`, `site-header-row`, `site-name`, `site-version`, `site-nav`, `site-skip-link`, `site-button`, `site-button-primary`.

It must not contain element selectors or `color-scheme`. Both would reach Composer and the capture page.

`.site-header` sets its own font, size, line height and colour, so nothing is inherited from Composer.

## Light and dark

| Stylesheet | Rule |
| --- | --- |
| `site.css` | `color-scheme: light dark` on `:root` |
| `host-page.css` | `color-scheme: light dark` on `:root` |
| `gallery.css` | None. The library's token stylesheet sets it from `data-a2ui-theme` |
| `composer.css` | None. Composer sets it on `:root` and `.dark-theme` |

None of the other stylesheets above contains a colour value. That means hex values, colour functions such as `rgb()` or `light-dark()`, and named colours such as `white`. `transparent`, `currentColor` and system colours such as `Highlight` are allowed. .NET's `System.Drawing.Color.FromName` tells named and system colours apart. `gallery.css` uses the library's `--a2ui-color-danger-*` tokens for errors.

## `composer.css`

The rules from hand-off 7.2 without the two blocks that set colours and without the rules for `html`, `body` margin and `a2ui-composer-root`, plus the bar from hand-off 7.1. Those rules change nothing: Composer already sets full height without margins, and its root element shrinks to the space below the bar. The frame's selectors match the start of the renderer's address, `{{SITE_BASE_URL}}/blazor-composer/` and `{{SITE_BASE_URL}}/avalonia-composer/`, where hand-off 7.2 matches folder names. They also rely on these names from the pinned Composer: `a2ui-composer-workspace`, `a2ui-composer-guest-frame`.

The bar's own classes are `a2ui-site-bar` and `a2ui-site-bar-note`. The bar wraps on narrow screens, and Composer takes the space that is left.

## `gallery.css`

- `body` may set margin, background and colour. It must not set anything else that a surface would inherit (research R17, showcase captures).
- The capture page keeps its own page background in `samples/A2Ui.Blazor.Gallery/wwwroot/css/test-harness.css`, because the last row of an image can show it.
- `--a2ui-font-family-base` is set on `.gallery-shell` only.
- The two parallel sets of dark rules are removed.
- One `@media (forced-colors: active)` rule keeps the selected row, selected tab and applied messages recognisable.

## No motion

None of the five files uses `transition`, `animation` or smooth scrolling.

## Tests

| Check | Where |
| --- | --- |
| Colour values only in `site-shared.css`; no `transition` or `animation` in the five files. Each file joins the test in the phase that writes or rewrites it | `ArchitectureInvariantTests` (new) |
| `site-shared.css` has only `:root`, `@font-face` and `.site-*` selectors, and no `color-scheme` | `ArchitectureInvariantTests` (new) |
| Content security policies unchanged | `ArchitectureInvariantTests` (existing, unchanged) |
| No external request, no console error, fonts loaded, "Błażejewicz" covered by Inter | `GitHubPagesStaticSiteE2eTests` |
| Captures unchanged | `tools/visual-diff`, [quickstart.md](../quickstart.md) scenario 7 |
