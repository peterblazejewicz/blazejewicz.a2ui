# Research: Website Redesign

**Feature**: [spec.md](spec.md) | **Plan**: [plan.md](plan.md) | **Date**: 2026-12-30

Each entry settles one open question from the plan's Technical Context. "Checked" says what was looked at or run. "Assumption" marks what still has to be proven, with the test that proves it.

## R1. One definition of colours for light and dark

**Decision**: Declare every `--site-*` colour once, in `site/css/site-shared.css`, as `light-dark(<light>, <dark>)` on `:root`. That file never sets `color-scheme`. Each page decides light or dark by its own `color-scheme`:

| Surface | Who sets `color-scheme` | Result |
| --- | --- | --- |
| Landing page | `site/css/site.css` (`light dark`) | Follows the system |
| Host pages, opened directly | `site/css/host-page.css` (`light dark`) | Follows the system |
| Playground, hosted gallery | `a2ui-tokens.css` in `src/A2Ui.Blazor`, from `data-a2ui-theme` on `<html>` (exists today) | Follows the theme button |
| Composer page | Composer's own styles: `light` on `:root`, `dark` on `.dark-theme` | Follows Composer's theme button |

**Rationale**: FR-002 (one definition) allows a surface to choose light or dark but not to repeat values. With `light-dark()` the choice is one existing property, so no surface needs a copy of the dark values, and `gallery.css` loses its two parallel sets of dark rules.

**Checked**:

- In headless Chromium 161, one custom property declared on `:root` resolved to the light value on the page, and to the dark value inside an element with `color-scheme: dark` and in its `::after`.
- On a scratch copy of the built Composer, the bar and frame changed from `#e0f1ee` / `#0b736d` to `#17332f` / `#5fcdc4` when Composer's own theme button was clicked, with no extra rule for dark.
- The library's `color-scheme` rules are inside `@layer a2ui.base`. An unlayered `color-scheme` on `:root` would override them, which is why the shared file must not set it.

**Alternatives considered**:

- *The media query block in hand-off 4.4 plus overrides for `data-a2ui-theme` and `body.dark-theme`*: repeats the dark values up to three times, which FR-002 forbids.
- *Generating the CSS with `tools/A2Ui.TokenGen`*: that tool serves library tokens. Fifteen site colours do not justify a second pipeline.

**Trade-off**: browsers from before mid-2024 do not know `light-dark()` and fall back to plain browser colours. The pages stay readable there.

## R2. Where the shared files live, and how the Playground and hosts get them

**Decision**: The source is `site/css/` and `site/fonts/`. The gallery client and both Composer hosts link the files they need with the existing `A2UiLinkedStaticWebAsset` item, under the same relative paths (`css/…`, `fonts/…`). The assemble scripts copy them to the site root for the landing page and Composer.

**Rationale**: `Directory.Build.targets` already stages linked files for `dotnet run` and `dotnet publish`, and both hosts already use it for `catalog.json`. Local runs then have every file, so a missing font cannot cause a console error (spec, Edge Cases).

**Alternatives considered**:

- *Link to `../css/site-shared.css` from the Playground and hosts*: no copies, but every local run would get a 404 and a console error.
- *Copy the files into each project*: breaks FR-002 (one definition).
- *A new Razor class library*: a project for one stylesheet and four fonts.

**Trade-off**: the assembled site holds up to four copies of the fonts (186 KB each set), and a visitor who moves between pages downloads them again. Accepted, because removing the copies would need path rewriting in both scripts.

**Assumption**: the item works in `A2Ui.Blazor.Gallery.Client` when the server project hosts it. It is proven today for a WebAssembly app and a Razor class library, but not for a client project hosted by a server. The hosted gallery E2E tests fail on any console error, so a missing stylesheet or font would show there.

## R3. The header, and the version in it

**Decision**: Write the header markup once, in `site/header.html`. Each page holds the marker `<!-- site-header -->` where the header goes. The assemble scripts replace the marker and fill in the version, the relative root and the current page.

**Rationale**:

- FR-005 (version from the build) forbids typed versions and visible placeholders. A page run locally shows no header at all, rather than a raw `{{VERSION}}`.
- The header's links (`../`, `../composer/`) lead nowhere in a local run, so nothing useful is lost there.
- Five pages share one piece of markup, so FR-004 (site header) cannot drift.

**Alternatives considered**:

- *Header markup in every page with a `{{VERSION}}` placeholder*: five copies, and local runs of the Playground and hosts would show the placeholder.
- *A Razor component for the Playground header*: does not help the four static pages, and needs the version at run time.
- *Stamping the version with MSBuild*: a third place that knows about the header, for the same result.

**Consequence**: to see the header while working on it, assemble the site. With existing publish output this takes about two seconds (`--skip-publish`).

## R4. Compressed copies of changed pages

**Decision**: Every published HTML file that the scripts change loses its `.br` and `.gz` copies. `playground.html` is renamed to `index.html` instead of copied.

**Rationale**: `dotnet publish` writes compressed copies next to each file. After the header is inserted they hold the old page. The scripts already delete them for `composer-config.json` for the same reason. Today `playground/playground.html` stays behind as a second, unlinked page; it would be a page of the site without a version (SC-014, version on every page).

**Alternatives considered**: compressing again (needs a Brotli tool in both scripts, and GitHub Pages ignores these files).

## R5. The Composer bridge version

**Decision**: Add the placeholder `{{COMPOSER_VERSION}}`, filled from `<VersionPrefix>` and `<VersionSuffix>` in `src/A2Ui.Composer/A2Ui.Composer.csproj`. The static-site test reads the same file instead of its typed `0.2.0-preview.1`.

**Rationale**: FR-005 covers this version too, and the constitution names that project file as its truth. The scripts already read `<VersionPrefix>` from `Directory.Build.props` the same way.

## R6. Same result from both assemble scripts

**Decision**: Keep the twin scripts. Text pages that the scripts change are written as UTF-8 without BOM, with LF line endings and exactly one final newline, in both.

**Checked**: both scripts were run on the current repository from the same publish output, with Composer included. `diff -r` found no difference, so SC-011 (same pages on Windows and Linux) holds today and only has to be kept.

**Risks to handle**:

- A Composer build made on Windows can have CRLF line endings, as the cached one does.
- In Bash, `&` in a replacement can stand for the matched text. The script already turns this off (`patsub_replacement`); the replacement should also be quoted.
- PowerShell must use `String.Replace`, not `-replace`, so `$` in the markup stays literal.

**Alternatives considered**: one script in Node or .NET. Better in the long run, but a rewrite of about 700 lines that this feature does not need.

## R7. The Composer bar and frame

**Decision**: Before the analytics-free `composer/index.html` is copied to `404.html`, both scripts insert two stylesheet links before `</head>` and the content of `site/composer-bar.html` after the `<body>` tag. The normal header step (R3) then fills the header inside that bar. If `</head>` or `<body>` is not found exactly once, the script stops with an error. The layout and frame rules from hand-off 7.2 go in `site/css/composer.css`, without the colour values.

**Checked** on a scratch copy of the pinned build (`00a78e4`), at 1280 by 900, with the Blazor host in the workspace:

- The bar was 58px and Composer 842px, which fills the 900px window exactly. The page had no second scrollbar, in light and dark.
- The frame showed at 2px round the preview.
- `../playground/` in the bar resolved to the Playground through Composer's `<base href>`.
- `a2ui-composer-workspace` and `a2ui-composer-guest-frame` exist at the pin, and Composer uses no class that starts with `site-`.

**Not checked here**: the Avalonia frame and the Demos page. The hand-off reports both from the live site, and the new browser check covers them (FR-023, frame check).

**Isolation**: `site-shared.css` holds only custom properties, `@font-face` rules and `.site-*` classes. It has no element selectors, so it cannot restyle Composer. In the other direction, Composer sets fonts on `body` and on `code`; the header sets its own font, size, line height and colour by class, which wins over both.

**Alternatives considered**: a script on the Composer page (not needed), or a patch to `.composer-src/` (FR-022 forbids it).

## R8. Host pages: no cost inside Composer

**Decision**: The new content sits in the existing hidden `#a2ui-standalone-notice` element. In the branch that already handles direct opening, `host-boot.js` (Blazor) and `main.js` (Avalonia) add one stylesheet, `css/host-page.css`, and show the notice when it has loaded or failed. That stylesheet imports `site-shared.css`.

**Rationale**: FR-025 (embedded hosts unchanged). Inside Composer neither the stylesheets nor the fonts are requested, and no new rule can reach the rendered surface. The old notice rules leave both `host.css` files.

**Checked**: the embedded budgets count downloaded bytes. The Blazor `_framework` is about 2.75 MiB against a limit of 2.80 MiB, so fonts loaded there would matter. The page itself should grow by a few KB. That test counts HTML uncompressed, but only towards the 3 MiB total, and it will show the real number.

**Alternatives considered**: a normal `<link>` (downloads in every embedded host), or a `<link disabled>` in the page (depends on browser details for the same result).

## R9. Fonts

**Decision**: Add four WOFF2 files to `site/fonts/`: the Latin and Latin Extended variable files of Inter and JetBrains Mono, from the Fontsource packages `@fontsource-variable/inter` 6.0.2 and `@fontsource-variable/jetbrains-mono` 6.0.2, with both licence files. Declare them in `site-shared.css` with `font-display: swap` and the `unicode-range` values from the packages. Add both fonts to `NOTICE`.

| File | Size |
| --- | --- |
| `inter-latin-wght-normal.woff2` | 49,236 bytes |
| `inter-latin-ext-wght-normal.woff2` | 82,588 bytes |
| `jetbrains-mono-latin-wght-normal.woff2` | 39,540 bytes |
| `jetbrains-mono-latin-ext-wght-normal.woff2` | 15,084 bytes |

**Rationale**: one variable file covers weights 400, 500 and 600. The Latin Extended range holds `ł` (U+0142) and `ż` (U+017C), and the browser fetches it only on pages that use such letters. Both fonts are under the SIL Open Font License 1.1.

**Checked**: package contents, sizes, licences and ranges. The arrow `→` (U+2192) is in neither Inter range, so it comes from the system font, as with the Google Fonts version on the canvas.

**Alternatives considered**: the packages as npm dependencies (adds a build step, which FR-029 forbids), or the complete font files (several times larger).

## R10. Inter inside rendered components

**Decision**: Set `--a2ui-font-family-base: var(--site-font)` on `.gallery-shell`, for both presets.

**Rationale**: only the gallery workspace has that class. The capture page (`/test-harness/{id}`), the streaming demo and the embedded hosts do not, so FR-019 (showcase captures unchanged) and FR-025 hold without extra rules.

**Difference from the hand-off**: hand-off 11.3 limits this to the Fluent 2 preset "so it doesn't override the Composer preset". The Composer preset (`a2ui-composer.css`) sets no font family, so there is nothing to override. With the limit, "Composer look" would fall back to Segoe UI, which hand-off 3 rules out, and would not match the canvas, which shows Inter in both. The maintainer confirmed Inter for both presets on 2026-12-30.

## R11. Stepping through messages

**Decision**:

- Choosing message N always resets and replays the first N messages, also when moving forward.
- "Next message" applies one more message to the current surface, as today.

**Rationale**: FR-013 (message stepping) asks for exactly N messages. If a visitor has typed into the form, moving forward without a reset would mix their input into the result. Examples have at most six messages, so replaying is instant. `SurfaceManager.Clear()` and `SurfaceManager.TryProcess(string)` already do the work.

**Alternatives considered**: keeping a snapshot per step (more state, and no gain at six messages).

## R12. What is shown, as one value

**Decision**: Replace the seven fields that together describe the current example (`_activeExample`, `_activeTitle`, `_activeDescription`, `_activeMessages`, `_selectedKey`, `_isCustomPayloadActive`, `_useCustomCatalog`) with one private record, described in [data-model.md](data-model.md). Examples, Kitchen sink, Custom catalog, edited JSON and share links all go through one `Show` method.

**Rationale**: today four methods set these fields in slightly different combinations. Making the special entries normal list rows removes the custom catalog on/off state. The `fallbackSurfaceId` parameter goes too: it can never find a surface that the normal lookup missed.

**Failure rule** (FR-015, edit and share):

- New JSON is checked before anything is cleared: `GalleryPayloadCodec.TryParseMessages` splits it into messages, then the static `SurfaceManager.TryParse` reads each one. At least one must be a valid `createSurface`.
- If the check fails, nothing on screen changes, including values typed into the surface and the event log. The first error is shown.
- If it passes, the new messages are shown, and any message that fails is listed under Events, as today.

Errors get two separate fields, one for the editor and one for share links. Today they share one, so an editor error would appear above the surface.

**Checked**: `SurfaceManager.TryParse` changes no state and records no telemetry, and uses the same strict mode as the gallery's `SurfaceManager`. The gallery does not limit catalog ids, so after a reset the first valid `createSurface` always creates its surface.

**Alternatives considered**:

- *Clear, try, and replay the previous messages on failure*: loses what the visitor typed into the surface, so it is not "in place".
- *Try the messages in a second `SurfaceManager`*: its operations would be counted twice in the Telemetry tab.

## R13. Tabs by keyboard

**Decision**: Blazor renders the roles, `aria-selected`, `tabindex` and panel links. One function in the existing `gallery-theme.js` handles the arrow, Home and End keys: it moves focus, clicks the new tab and stops the page from scrolling.

**Rationale**: in Blazor, `@onkeydown:preventDefault` applies to every key or none. Blocking all keys would trap Tab, and blocking none would let Home and End scroll the page.

**Alternatives considered**: a Blazor-only handler (has the problem above), or a tab library (a dependency, which FR-029 forbids).

## R14. Selected example in view

**Decision**: After the first selection, a small function in `gallery-theme.js` sets the list's own `scrollTop`.

**Rationale**: FR-012 (example list) says the page must not move. `scrollIntoView` can also scroll the page.

## R15. Skip link

**Decision**: A static link to `#main` is the first element in the landing page, `playground.html` and both host pages. The last three have `<base href="./">`, so their existing start scripts set the link to the full current address with `#main`. Without that, the link would leave `/playground.html` in a local run and drop a query such as `?preset=composer`. The hosted gallery renders its own inside the workspace, with the current route in the address, because its base address is `/`. Composer gets none: with its `<base href>`, `#main` would leave the current page.

**Checked**: the workspace ignores address fragments that are not `#payload=`, so the link does not disturb the shown example.

**Known limit**: after using the skip link, the address of a shared Playground page ends in `#main` instead of the payload. The surface stays.

## R16. Tests

**Decision**:

| Level | What is added or changed |
| --- | --- |
| Tier 0, `ArchitectureInvariantTests` | Colour values may appear only in `site-shared.css`. Each other stylesheet joins this test in the phase that writes or rewrites it. The emoji scan also covers `site/header.html` and `site/composer-bar.html` |
| Tier 1, `GalleryWorkspaceTests` | Existing tests move to the new controls. New ones cover message N against N single steps for all 79 examples, list labels, separate errors and failures that leave the surface alone |
| Tier 2, `A2Ui.Blazor.E2E.Tests` | Tabs by keyboard, updated selectors, existing accessibility scans on the new layout |
| Tier 3, `Layer=PagesStaticSite` | Header and version on every page, accessibility scans of the landing page, Playground and both hosts in light and dark, no sideways scrolling at six widths, bar and frame in Composer |

`A2Ui.Wasm.E2E.Tests` gets a reference to `Deque.AxeCore.Playwright`, which `Directory.Packages.props` already lists (4.14.0) and `A2Ui.Blazor.E2E.Tests` already uses. It is a test-only package.

**Not covered by automated tests**: 200% zoom, using every control by keyboard, and contrast themes. They are steps in [quickstart.md](quickstart.md); the maintainer does the contrast themes. The six widths include 320px, which is what a 640px window shows at 200%. Axe does not check input borders. The planned `--site-control` values were calculated instead: 3.59:1 on panels in light and 4.21:1 in dark, above the required 3:1 (SC-004, contrast).

**Order inside a test**: assert zero CSP violations before the axe scan, because axe adds its own inline styles. The existing Blazor tests do the same.

**Frame on other renderers**: the check opens Composer with a page of the same site that is not a host, such as `playground/`, so it needs no external network.

**Where they run**: `pages.yml` already runs `Layer=PagesStaticSite` on pull requests that touch `site/`, `samples/`, `tests/` or `tools/`. `tools/verify` leaves that layer out, so it has to be run by hand before a commit (see [quickstart.md](quickstart.md)).

## R17. Showcase captures

**Decision**: Protect the captures by scope, and prove it with the existing visual diff.

**Checked**: the capture test photographs only the `.a2ui-surface` element on `/test-harness/{id}`. The surface sets its own background, colour, font family, size and line height. So `gallery.css` may set margin, background and colour on `body`, as today, but must not set letter spacing, font weight or font features there, because the surface would inherit them.

**Found during implementation**: some surfaces end in the middle of a pixel, so the last row of their image shows the page background. Ten of the 40 captures changed in that row. The capture page therefore keeps its old background in its own stylesheet, `samples/A2Ui.Blazor.Gallery/wwwroot/css/test-harness.css`. Two other captures can differ by one colour level in a few pixels between two runs of the same version. That is rendering noise.

**Proof**: `tools/visual-diff` for the Blazor renderer, against the commit before the feature, with `-FailOnDiff` (SC-010, captures and budgets unchanged).

## R18. Windows contrast themes

**Decision**: One `@media (forced-colors: active)` rule in `gallery.css` marks the selected row, selected tab and applied messages with the system `Highlight` colour.

**Rationale**: contrast themes replace backgrounds and border colours, so states that differ only by colour would look the same. The spec lists this as an edge case, checked by hand.

## Open questions

None. No item in the Technical Context is left as "NEEDS CLARIFICATION".
