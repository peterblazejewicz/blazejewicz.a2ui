# Contract: Landing Page and Host Pages

The structure that tests and assistive technology rely on. The copy is in [design-handoff.md](../design-handoff.md) sections 5 and 8 and is not repeated here.

Requirements: FR-006 to FR-010 (landing page), FR-024 and FR-025 (host pages), FR-026 and FR-027 (accessible, responsive).

## Landing page (`site/index.html`)

No `<script>`, `<style>` or `style` attribute, and the content security policy stays as it is.

| Part | Structure |
| --- | --- |
| Skip link | First element, to `#main`. No script needed, because this page has no `<base>` |
| Header | Marker, filled by the assembly |
| `main#main` | Hero, then four sections with these ids on the heading or section: `messages`, `renderers`, `install`, `docs` |
| Hero diagram | One inline element with `role="img"` and the text alternative from hand-off 5.2. Everything inside it is hidden from assistive technology. Not shown at 760px and below |
| Three messages | `ol` with three items. Each surface picture is `aria-hidden="true"`, because the sentence beside it says the same |
| Renderers | Two `article` elements with the four existing captures, loaded normally (not lazily) |
| Install | Three numbered `h3` headings with code. `{{COMPOSER_VERSION}}` for the bridge packages |
| Docs | A list of five links |
| Footer | `footer` with a `dl` of four facts |

**Illustrations** (FR-008): messages and values come from `catalogs/basic/v1/examples/flight-status.json`. Values may be shortened or formatted (`10:15 AM`), but not invented. A source comment above the diagram names the example file.

**Links**:

- Relative: `./playground/`, `./composer/`, `./blazor-composer/`, `./avalonia-composer/`, `./catalogs/basic/v1/catalog.json`.
- The four Composer links from hand-off 5.4 have distinct accessible names, such as "Fluent 2, Blazor in Composer". The visible text comes first in the name.
- The Docs link is `./#docs`. It is the same address as `#docs` on this page, and lets all pages share one header.

**Text the test looks for**: unchanged from today's list, except that both versions are read from the build files. Colouring inside code must not split a command with extra spaces.

## Host pages

`samples/A2Ui.Blazor.Composer.Host/wwwroot/index.html` and the Avalonia counterpart.

```text
body
├── #app or #out                      # unchanged
├── div#a2ui-standalone-notice[hidden]
│   ├── a.site-skip-link
│   ├── <!-- site-header -->
│   └── main#main
│       ├── code      /blazor-composer/ or /avalonia-composer/
│       ├── h1, lead
│       ├── links     Composer with this renderer (primary), ../playground/
│       └── h2, table of address options
└── scripts                           # unchanged
```

| Opened | Behaviour |
| --- | --- |
| Directly | The script adds `css/host-page.css`, sets the skip link to the current address with `#main`, and shows the notice once the stylesheet has loaded or failed. The runtime does not start |
| Inside Composer | The notice stays hidden. `host-page.css`, `site-shared.css` and the fonts are not requested |

`#a2ui-standalone-notice` stays within 300px of the top and contains links to exactly `../composer/` and `../playground/`, as the existing test requires. The plain `../composer/` link is the one in the header. The primary link is `../composer/?renderer={{SITE_BASE_URL_ENCODED}}%2F<host>%2F`, as on the landing page, because Composer without a renderer opens its own sample.

The table wraps on narrow screens and does not scroll sideways.

`?preset=fluent2`, `?preset=composer` and `?catalog=sample` are the options both hosts accept today. The table only documents them.

## Tests

All in `GitHubPagesStaticSiteE2eTests`:

| Check | Pages |
| --- | --- |
| Accessibility scan (WCAG 2.2 AA tags), light and dark. Dark comes from the browser's `prefers-color-scheme` | Landing, both hosts |
| The same scan. Dark comes from the theme button, because the Playground ignores the system theme | Playground |
| No request to another origin, no CSP violation, no console error | Landing, Playground, both hosts |
| No sideways scrolling at 320, 390, 768, 1024, 1280 and 1440px | Landing, Playground, both hosts |
| Hero visible without scrolling at 1280 by 900 | Landing |
| Diagram exposed once, with its text alternative | Landing |
| Values on the page equal those in `flight-status.json` | Landing |
| Stylesheet and fonts not requested when embedded, existing budgets | Both hosts |
