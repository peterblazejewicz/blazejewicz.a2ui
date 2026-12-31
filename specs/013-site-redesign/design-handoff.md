# Blazejewicz.A2Ui website redesign: design handoff

- **Date:** 2026-12-30
- **For:** the agent implementing the redesign in the `blazejewicz.a2ui` repository
- **Live site today:** https://peterblazejewicz.github.io/blazejewicz.a2ui/
- **Repo state checked:** commit `714fb7a` on `feat/website-overhaul`, with specs 011 and 012 finished
- **Design canvas:** https://claude.ai/code/artifact/08515cb0-7ad2-4c1f-9b84-20304764377b (version `1798656442-0270`). It is private to the owner, so this document is written to stand alone.

How to read this document:

- **Unmarked statements** describe the agreed design.
- **[Added]** marks a detail the canvas doesn't show. It was filled in here so you don't have to guess, and Piotr has not reviewed it.
- **[Open]** marks a decision that belongs to Piotr. Section 13 collects them, each with a default.

If this document and the canvas disagree on appearance, follow the canvas. If either disagrees with a passing repo test or an accepted spec, check section 11.

---

## 1. Read this first

1. **Spec 011 is done, and its rules still apply.** The canvas now follows it: the Playground heading, Login Form as the first example, the two-feed install and the share link fix. Don't undo any of these.
2. **Blazor Hybrid is supported and documented, with limits.** The landing page may name it. Section 5.2 says which claims the repo backs up.
3. **The strict CSP applies.** The canvas uses inline styles because of its file format. The site must have no `<style>`, no `style=""`, and no `<script>` on the landing page. Don't copy canvas markup.
4. **Nothing loads from another origin.** The canvas loads fonts from Google. The site must self-host them.
5. **Three palettes meet on the Composer page.** Site chrome is teal, rendered components stay Fluent blue, and Composer's own UI stays indigo. Don't re-theme Composer or the component tokens.

## 2. Scope

| Surface | Path on the site | Source in the repo | Work |
|---|---|---|---|
| Landing | `/` | `site/index.html`, `site/css/site.css` | Full redesign |
| Playground | `/playground/` | `samples/A2Ui.Blazor.Gallery.Client/` (`Components/GalleryWorkspace.razor`, `wwwroot/css/gallery.css`, `wwwroot/playground.html`) | New layout and styling |
| Composer | `/composer/` | Upstream build, changed by `tools/assemble-pages.sh` and `.ps1` | Add a site bar, and a teal frame round the preview |
| Host pages | `/blazor-composer/`, `/avalonia-composer/` | `samples/A2Ui.{Blazor,Avalonia}.Composer.Host/wwwroot/` | Restyle the page shown when opened directly |

Out of scope: `tokens/fluent2.tokens.json`, the library's component styles, `.composer-src/`, `specification/`, `catalogs/` and `conformance/`.

`GalleryWorkspace.razor` also serves the hosted gallery (`/server`, `/wasm`, `/auto`). That gallery was not designed separately. Keep its "Render modes" navigation, mode badge and `A2UI Blazor Gallery` heading working in the new layout.

## 3. Principles

The audience is .NET developers deciding whether to use the library. The page should read like good documentation.

1. **Show the protocol working.** Real messages next to the real result explain A2UI better than feature claims. Use real example data, never placeholder text.
2. **Light and quiet.** White panels on a barely tinted page, 1px lines, no shadows, no gradients, no decorative icons.
3. **Colour carries meaning.** Teal means "this site" or "our renderer": links, current item, primary button, preview frame. Don't use it as decoration.
4. **Type does the structuring.** Use size, weight and space before adding boxes. Cards are only for things that are really surfaces or code.
5. **State limits plainly.** Pre-1.0, not on nuget.org, Avalonia's partial ARIA support and download sizes all stay visible.
6. **No motion.** State changes are instant. This also keeps the landing page free of scripts.
7. **Light and dark are equals.** Each has its own chosen values.

Avoid:

- Hero gradients, icon-card grids, badges, callout boxes and multi-column link footers. Earlier footer drafts were rejected as "bootstrappy" and "like an online shop".
- Segoe UI on the web.
- Blue as the site colour. It was rejected as dated.
- Emoji in any owned file. The repo tests for this.

## 4. Tokens

### 4.1 Colour

Names are suggestions. `site.css` uses `--color-*` today. Use one set of names across all site surfaces, and don't use the `--a2ui-` prefix, which belongs to the library.

| Token | Light | Dark | Use | Source |
|---|---|---|---|---|
| `--site-bg` | `#fafdfc` | `#1f1f1f` | Page | Site only |
| `--site-panel` | `#ffffff` | `#292929` | Code, cards, inputs | `--a2ui-color-bg-surface` |
| `--site-band` | `#eaf6f4` | `#17201f` | Tinted section, footer, surface backdrop, list hover | Site only |
| `--site-text` | `#242424` | `#ffffff` | Text | `--a2ui-color-fg-default` |
| `--site-muted` | `#5c5c5c` | `#adadad` | Secondary text, JSON keys, comments | `--a2ui-color-fg-muted` |
| `--site-line` | `#d6e7e4` | `#3d3d3d` | Dividers, panel borders | Site only |
| `--site-control` | `#788b88` | `#8a8a8a` | Input, select and textarea borders | Site only |
| `--site-accent` | `#0b736d` | `#5fcdc4` | Links, current item, focus ring, message names | Site only |
| `--site-primary` | `#0b736d` | `#0f6f69` | Primary button, with white text in both themes | Site only |
| `--site-primary-hover` [Added] | `#095f5a` | `#0d625d` | Primary button hover | Site only |
| `--site-selected` | `#e0f1ee` | `#17332f` | Selected list item, Composer site bar, preview label | Site only |
| `--site-footer-rule` | `#b9d8d3` | `#2f4a46` | Lines above the footer facts | Site only |
| `--site-diagram` | `#55aaa3` | `#55aaa3` | Diagram connectors | Site only |
| `--site-diagram-frame` | `#93c4bf` | `#42706b` | Dotted runtime frames | Site only |
| `--site-empty` | `#93c4bf` | `#93c4bf` | Dashed "Empty surface" outline | Site only |

Contrast ratios (text needs 4.5:1, control borders 3:1):

| Pair | Light | Dark |
|---|---|---|
| Text on page | 15.17 | 16.48 |
| Muted on page / band / selected | 6.53 / 6.05 / 5.73 | 7.34 / 7.41 / 6.03 |
| Accent on page / band / selected | 5.57 / 5.15 / 4.88 | 8.65 / 8.72 / 7.10 |
| White on primary / hover | 5.70 / 7.51 | 6.00 / 7.19 |
| Control border on panel | 3.59 | 4.21 |

`--site-line` and the diagram colours are decorative. Never use them as the only boundary of an input.

### 4.2 Type

| Family | Use | Weights | Licence |
|---|---|---|---|
| Inter | All text | 400, 500, 600 | SIL OFL |
| JetBrains Mono | Code, message names, paths, version | 400 (500 loaded, not needed) | SIL OFL |

- Fallbacks: `Inter, system-ui, sans-serif` and `"JetBrains Mono", ui-monospace, monospace`.
- Self-host as WOFF2 with `font-display: swap`. Include the Latin Extended range, because the footer contains "Błażejewicz".
- Turn ligatures off in code (`font-feature-settings: "calt" 0`) so `=>` and `!=` look as typed.
- Ship each font's OFL licence file with it. Check whether `NOTICE` needs an entry.

| Role | Size / line height | Weight | Letter spacing |
|---|---|---|---|
| Landing h1 | `clamp(36px, 3.8vw, 54px)` / 1.1 | 600 | -0.025em |
| Host page h1 | `clamp(30px, 3.2vw, 40px)` / 1.12 | 600 | -0.02em |
| Section h2 | 32 / 1.2 | 600 | -0.02em |
| Playground example title | 28 / 1.2 | 600 | -0.02em |
| h3 | 20 | 600 | none |
| Footer statement | 20 / 1.4 | 500 | -0.01em |
| Lead | 19 / 1.55 | 400 | none |
| Body | 16 / 1.6 (Playground 1.5) | 400 | none |
| Small text | 15 | 400 | none |
| Footer labels, AI note | 14 / 1.6 | 400 | none |
| Install code | 14 / 24px | 400 | none |
| Other code | 13 / 22px | 400 | none |

### 4.3 Space, shape and layout

| Item | Value |
|---|---|
| Content width | 1216px maximum, centred |
| Side padding | `clamp(16px, 2.2vw, 32px)` |
| Section padding | Hero 88 top, 96 bottom. Band 80/88. Renderers 88/88. Install 80/80. Docs 80/96. Footer 56/64 |
| Column gaps | 64 for text and figure or code, 32 for equal columns |
| Heading to content | 40, or 24 before the docs list |
| Corners | Buttons and inputs 4, code 6, cards, captures and surfaces 8, runtime frames 12 |
| Lines | 1px. Current item and focus 2px |
| Shadows | None |
| Buttons and inputs | At least 40px high. Example rows at least 36px |

### 4.4 Tokens as CSS

```css
:root {
  color-scheme: light dark;
  --site-bg: #fafdfc;
  --site-panel: #ffffff;
  --site-band: #eaf6f4;
  --site-text: #242424;
  --site-muted: #5c5c5c;
  --site-line: #d6e7e4;
  --site-control: #788b88;
  --site-accent: #0b736d;
  --site-primary: #0b736d;
  --site-primary-hover: #095f5a;
  --site-selected: #e0f1ee;
  --site-footer-rule: #b9d8d3;
  --site-diagram: #55aaa3;
  --site-diagram-frame: #93c4bf;
  --site-empty: #93c4bf;
  --site-font: Inter, system-ui, sans-serif;
  --site-font-mono: "JetBrains Mono", ui-monospace, monospace;
}

@media (prefers-color-scheme: dark) {
  :root {
    --site-bg: #1f1f1f;
    --site-panel: #292929;
    --site-band: #17201f;
    --site-text: #ffffff;
    --site-muted: #adadad;
    --site-line: #3d3d3d;
    --site-control: #8a8a8a;
    --site-accent: #5fcdc4;
    --site-primary: #0f6f69;
    --site-primary-hover: #0d625d;
    --site-selected: #17332f;
    --site-footer-rule: #2f4a46;
    --site-diagram-frame: #42706b;
  }
}
```

The landing page follows the system theme through this media query and has no theme button. The Playground has a button, so it must switch on `data-a2ui-theme` instead.

## 5. Landing page

Order: header, hero, "Three messages, one screen", "Same JSON, two renderers", Install, Read the docs, footer.

### 5.1 Header (shared)

- One row, at least 56px high, 1px `--site-line` below, not sticky.
- Left: `Blazejewicz.A2Ui` (600), then the version in 13px mono, muted. 10px between them, aligned on the baseline.
- Navigation, 32px after the name: **Overview, Playground, Composer, Docs**, with **GitHub** pushed to the right edge. Gap `clamp(14px, 1.7vw, 24px)`, size `clamp(14px, 1.15vw, 16px)`.
- Links are muted. The current page is accent, weight 500, with `aria-current="page"`.
- On narrow screens the navigation wraps below the name. There is no menu button.
- Landing targets: Playground `./playground/`, Composer `./composer/` (exactly this, a test needs it), Docs `#docs`. Pages one level down use `../`.

**Version:** `site/index.html` is the only page with `{{VERSION}}` replacement today. On the others, either extend the replacement in both assemble scripts or leave the version out. Never hard-code it.

### 5.2 Hero

Two columns, vertically centred: text (basis 440px) and diagram (fixed 600px), 64px apart. The diagram moves below the text when they no longer fit side by side, and is hidden at 760px and below.

| Element | Copy |
|---|---|
| h1 | Agent-sent UI, native in **Blazor and Avalonia** (the last three words in accent) |
| Lead, muted, max 44ch | A2UI is an open protocol where AI agents send UI as data, not code. This .NET library reads the messages and draws real controls. |
| Primary button | Open the Playground |
| Secondary button | Get started (links to `docs/getting-started.md` on GitHub) |
| Note, 15px, muted | Pre-1.0 and not on nuget.org yet. [Build it locally](#install). |

**Diagram, 600 x 476.** One message feeds four copies of the same screen, in two groups. It shows that the same JSON runs everywhere.

| Part | Position (x, y) | Size | Detail |
|---|---|---|---|
| Message | 170, 0 | 260 x 112 | `updateDataModel` in accent, then `"flightNumber": "OS 87"`, `"destination": "New York"`, `"status": "On Time"` |
| Connector | 300, 112 | | Down 24, across from x 145 to 455 at y 136, then down with an arrowhead into each frame. 1.5px |
| Browser frame | 0, 164 | 290 x 312 | 2px dotted, radius 12, label "Browser" 13px muted, inside at top left |
| Desktop frame | 310, 164 | 290 x 312 | Same, label "Desktop" |
| Upper cards | 12 and 322, 200 | 266 x 126 | Blazor and Blazor Hybrid |
| Lower cards | 12 and 322, 338 | 266 x 126 | Avalonia and Avalonia |

- Each card has a 32px title bar with the runtime name at 600. Browser cards show an address pill (`localhost:5000` for Blazor, `localhost:5001` for Avalonia). Desktop cards show minimise, maximise and close outlines.
- All four cards show the same screen: "Vienna → New York", "OS 87", Departs 10:15 AM, Status On Time, Arrives 2:30 PM.
- The connector colour must come from CSS classes or SVG attributes, because inline styles are not allowed.
- [Added] Mark the diagram as one figure with a text alternative: "One updateDataModel message updates the same flight screen in Blazor and Avalonia, in the browser and on the desktop." Hide its parts from assistive technology, so the flight isn't read out four times.

**What the site may say about Blazor Hybrid** (sources: spec 012, `docs/getting-started.md` section 2.4, the host matrix in `docs/architecture.md`):

| Claim | Status |
|---|---|
| The same `Blazejewicz.A2Ui.Blazor` package serves MAUI, WPF and WinForms through `BlazorWebView` | Documented. Fine to say |
| It runs on the native .NET runtime, not WebAssembly | Documented. Fine to say |
| It was tested | Only MAUI on Windows, as a local smoke test. Don't write "tested on" or "verified on" for macOS, iOS, Android, WPF or WinForms |
| WCAG 2.2 AA | Verified for the web renderer only. Keep "on the web" in that sentence |
| Live demo or sample | There is none. Don't link to one, and don't add a sample project: spec 012 rules it out |

### 5.3 Three messages, one screen

Full-width `--site-band` section. An ordered list of three equal columns, at least 320px each, gap 48 by 32. Each item has a message name (16px mono, accent), one sentence, a 122px code panel, and a 190px picture of the surface after that message.

| Step | Sentence | Code shown | Surface |
|---|---|---|---|
| `1 createSurface` | Opens a surface, a named region of UI, and picks the catalog of components it may use. | `surfaceId`, `catalogId` (shortened with …), `sendDataModel` | Dashed outline with "Empty surface" |
| `2 updateComponents` | Sends the layout as a flat list. Components point to each other by id. | One `Text` component bound to `/flightNumber` | Icon, arrow, divider and the labels Departs, Status, Arrives, with no values |
| `3 updateDataModel` | Fills in the values. Bound components redraw, and user input writes back. | `flightNumber`, `origin`, `status`, … | The finished flight card |

The content is the repo's v1.0 Flight Status example. JSON keys are muted and values are normal text, so values stand out. Don't add full syntax colouring. The heading and sentence block has a minimum height of 84px so the code panels line up. Remove that minimum, and the fixed code height, on phones.

### 5.4 Same JSON, two renderers

Two equal columns, at least 440px each. Each has a 270px capture frame (1px border, radius 8) split in half: Fluent 2 light on the left, Composer look dark on the right. Images use `object-fit: cover`, aligned left.

| | Blazor | Avalonia |
|---|---|---|
| Left image | `./images/blazor-fluent2-light-forms.png`, alt "Blazor form in Fluent 2, light" | `./images/avalonia-fluent2-light-forms.png`, alt "Avalonia form in Fluent 2, light" |
| Right image | `./images/blazor-composer-dark-forms.png`, alt "The same Blazor form in the Composer look, dark" | `./images/avalonia-composer-dark-forms.png`, alt "The same Avalonia form in the Composer look, dark" |
| Text | Semantic HTML that meets WCAG 2.2 AA on the web, so choose it for accessible web apps. First load on WebAssembly is about 2.75 MiB. MAUI, WPF and WinForms apps use the same package through Blazor Hybrid. | Native controls on Windows, macOS and Linux. In the browser it draws on a canvas, with only partial ARIA support and a first load of about 6.92 MiB. |
| Links | Open in Composer: Fluent 2 or Composer look. Direct host | Same |

Don't load these images lazily. The page test checks that all four have decoded.

Link targets, with `{{SITE_BASE_URL_ENCODED}}` written as `BASE`:

- Blazor, Fluent 2: `./composer/?renderer=BASE%2Fblazor-composer%2F`
- Blazor, Composer look: `./composer/?renderer=BASE%2Fblazor-composer%2F%3Fpreset%3Dcomposer`
- Avalonia, Fluent 2: `./composer/?renderer=BASE%2Favalonia-composer%2F`
- Avalonia, Composer look: `./composer/?renderer=BASE%2Favalonia-composer%2F%3Fpreset%3Dcomposer`
- Direct host: `./blazor-composer/` and `./avalonia-composer/`

[Added] "Fluent 2" and "Composer look" each appear twice as link text. Give each link an accessible name that includes the renderer, such as "Fluent 2, Blazor in Composer".

### 5.5 Install

Text on the left (basis 280px), code on the right, 64px apart, 1px line above.

> From a checkout of this repository, pack the libraries, list both feeds, then add one package. Core included transitively. [Full setup guide](docs/getting-started.md)

Three numbered code panels, 24px apart. Each has a 16px heading (`h3`, weight 500) 8px above it. Panel padding is 16 by 24, with 14px code on 24px lines.

**1. Pack**

```text
tools/pack.sh --local
# In PowerShell: tools/pack.ps1 -Local
```

**2. Add a nuget.config with both feeds**

```xml
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
    <add key="a2ui-local" value="<PATH-TO-REPO>/artifacts/local-feed" />
  </packageSources>
</configuration>
```

**3. Add one package**

```text
# Blazor, for the web and Blazor Hybrid
dotnet add package Blazejewicz.A2Ui.Blazor --version {{VERSION}}-local.<stamp>

# Avalonia, for the desktop and WebAssembly
dotnet add package Blazejewicz.A2Ui.Avalonia --version {{VERSION}}-local.<stamp>
```

Comments are muted and package names are accent. In `nuget.config`, only the two `<add>` lines use the normal text colour. The rest is muted, so the two feeds stand out. Never show `--source`: it breaks restore on a clean package cache.

Below the code, at 15px, muted:

> Hosting inside Composer? The `Blazejewicz.A2Ui.Composer.Blazor` and `.Avalonia` bridges are at `0.2.0-preview.1`. Pack the three `src/A2Ui.Composer*` projects one by one, for example `dotnet pack src/A2Ui.Composer -o ./artifacts/local-feed`.

This `nuget.config` must match the one in `docs/getting-started.md` and in the pack scripts' output.

### 5.6 Read the docs

Five full-width rows, 14px padding, 1px lines between them and below the last. Link (200px, weight 500), description (muted), file path (13px mono, muted, right). Hide the path at 760px and below.

| Link | Description | Path |
|---|---|---|
| Getting started | Local feed, compile-checked quick starts, Blazor Hybrid and streaming | `docs/getting-started.md` |
| Theming | Fluent 2 tokens, dark mode and replacing the theme | `docs/theming.md` |
| Custom catalogs | Adding your own components, AOT-safe | `docs/custom-catalogs.md` |
| Composer | Previewing your host inside A2UI Composer | `docs/composer-dx.md` |
| Telemetry | OpenTelemetry spans, metrics and logs | `TELEMETRY.md` |

All links start with `https://github.com/peterblazejewicz/blazejewicz.a2ui/blob/main/`.

### 5.7 Footer

Full-width `--site-band`. It has three parts, 40px apart:

1. **Statement row.** "An independent A2UI implementation by [Piotr Błażejewicz](https://github.com/peterblazejewicz)" at 20px, with "Open an issue" at the right.
2. **Four facts** as a `<dl>`, each with a 1px rule above, a 14px muted label and a 16px value. Four across on desktop, two by two on phones.
3. **AI note**, 14px, muted: "EU AI Act transparency note: parts of the text on this site were generated with AI tools."

| Label | Value |
|---|---|
| Version | [{{VERSION}}](CHANGELOG.md), pre-1.0 |
| Protocol | [A2UI](https://github.com/a2ui-project/a2ui) v0.9 to v1.0 |
| Catalog | [Basic v1](./catalogs/basic/v1/catalog.json), unmodified |
| License | [Apache 2.0](LICENSE) and [notice](NOTICE) |

`CHANGELOG.md`, `LICENSE` and `NOTICE` link to the files on GitHub. The catalog link must be the relative path. Don't add link columns, a logo or social icons.

## 6. Playground

A full-width workbench. The user picks an example, steps through its messages, and inspects what happened.

| Column | Flex | Content |
|---|---|---|
| Examples | `1 0 240px`, 1px line on the right | Filter, version select, list |
| Surface | `999 1 420px`, padding `clamp(16px, 2vw, 28px)`, gap 24 | Title, preset and theme, message stepper, rendered surface |
| Inspector | `400 1 440px`, 1px line on the left | Tabs and panel |

The columns wrap by themselves: three across from about 1100px, then the inspector goes below, then everything stacks in the order above. When stacked, the examples list keeps a 176px scrolling height so the surface isn't pushed far down.

### 6.1 Examples column

- `h1` "A2UI Blazor Playground" at 16px, weight 600. Then a search field with placeholder "Filter by name" and accessible name "Filter examples", then the version select.
- The version select offers "v1.0 (36)", "v0.9 and v0.9.1 (43)" and "All (79)", and opens on v1.0. The numbers come from the loaded examples.
- The hosted gallery uses the same place for its own `h1`, "A2UI Blazor Gallery".
- Two special entries come first: **Kitchen sink, all 18 components** and **Custom catalog sample**. A line separates them from the alphabetical list.
- Rows are buttons, at least 36px high, padding 7 by 16. Hover uses `--site-band`. The selected row uses `--site-selected`, accent text, weight 500 and `aria-current="true"`.
- On load, scroll the list so the selected row is visible, without moving the page.
- With no match, show: "No example matches that name."
- [Added] Long names wrap. Don't truncate them. When the version select shows more than one protocol version, show the version in muted 13px text on each row, because names can repeat.

### 6.2 Surface column

- The Playground opens on **Login Form** (`v1_0/basic/login-form.json`), unless the address has a `#payload=`.
- Example title at 28px as an `h2`, with its description in muted text below.
- At the right: a preset select ("Fluent 2", "Composer look") and a theme button. The button names the action: "Dark mode" while light, "Light mode" while dark.
- **Message segments.** One button per message, such as `1 createSurface`, with a 2px line on top: accent for applied messages, `--site-line` for the rest. Use `aria-pressed` for applied. Choosing segment N shows the surface after exactly N messages. Going back means resetting and replaying up to N.
- **Controls.** "Next message" (disabled at the end), "Reset" (disabled at the start), and a counter in an `aria-live="polite"` region: "3 of 3 messages applied".
- **Surface area.** `--site-band` backdrop, radius 8, padding `clamp(16px, 2vw, 32px)`, at least 260px high. The surface inside comes from the library and uses its own tokens. [Added] One exception: the Playground makes the surface's own background transparent, so that the backdrop shows around the cards.
- Note below, 15px, muted: "Runs in your browser on Blazor WebAssembly. Your JSON is not sent to a server." Show it only in the standalone Playground. It is untrue for the hosted server modes.

| State | What to show |
|---|---|
| Loading the page | Header and "Loading A2UI Blazor Playground…" as today. No animated skeleton [Added] |
| 0 messages | "Surface reset. Choose Next message to begin." |
| Only `createSurface` applied | "Empty surface, ready for components" |
| Examples failed to load | The existing message with `role="alert"`, in place of the surface [Added] |
| Bad or oversized `#payload=` | The existing message with `role="alert"`. If nothing was rendered yet, show no surface area at all, because a test checks this. Otherwise show the message above the current surface [Added] |
| More than 8 messages | Hide the segments. Keep Next message, Reset and the counter, and add "Apply all" [Added] |

[Added] For errors, use the library's danger colours (`--a2ui-color-danger-surface`, `-text`, `-border`). The site palette has no red.

### 6.3 Inspector column

Tabs: **JSON** (default), **Data model**, **Events**, **Telemetry**, **Host code**. 15px, 20px apart. The selected tab has accent text and a 2px accent line below. The tab row scrolls sideways if it doesn't fit.

| Tab | Content |
|---|---|
| JSON | Label "Edit the messages, then render them." Textarea, 480px high, resizable vertically, 13px mono. Primary button "Render JSON", secondary "Copy share link" |
| Data model | "The live values behind the surface. Components read them by path." Then the JSON. `{}` until values arrive |
| Events | The event log. When empty: "No events yet" (600), then "Actions, data changes and errors appear here." On Login Form, add "Type in the form or choose Sign up." Entries are newest first: the kind in accent (`ACTION`, `DATA`), then the text, 13px mono |
| Telemetry | Errors, Operations and Active surfaces as one line of counts. Table with Span, Duration, Status, Surface and Source, at least 720px wide, scrolling sideways. Refresh and Clear buttons |
| Host code | File name, then code, for each snippet. Link: "Avalonia setup is in Getting Started" |

- The JSON tab shows the current example's messages, formatted.
- "Render JSON" replaces the current surface. If the JSON is invalid, show the parser message under the textarea, keep the user's text and keep the last good surface [Added].
- "Copy share link" confirms in a polite live region: "Link copied". If the browser blocks copying, show the link in a read-only field [Added].
- Status sits third so it shows without scrolling. It is how a failed operation is recognised.
- Host code must come from `GalleryHostCodeSamples`. The repo checks that it matches in four places, and the Blazor one now has a guard that creates the surface only once. The canvas shows only the Blazor snippets, so if the Avalonia ones are removed here, update the tests that look for `AddA2UiAvalonia`.

### 6.4 Changes from today's controls

| Today | Redesign |
|---|---|
| `All` stepper button | Removed. Choosing the last segment does the same |
| `+1 Message` | "Next message" |
| `2 / 3` counter | "2 of 3 messages applied" |
| Preset button | Select with two options |
| Custom Catalog on/off button | "Custom catalog sample" entry in the list. Choosing any other entry turns it off |
| Kitchen Sink button | Entry in the list |
| Load `#payload=` field and button | Removed. Opening the link does the job. The fix that makes this safe is in |
| Events and DataModel in one tab | Two tabs |

## 7. Composer page

Composer is an upstream app. The redesign adds one bar above it, so visitors know whose site they are on and which part of the screen is this project.

### 7.1 Site bar

- Full width above Composer, at least 56px, background `--site-selected`, 2px `--site-accent` line below.
- Same name, version and links as the site header, with Composer marked current. GitHub follows the other links here and isn't pushed right.
- At the right, 14px: "A **teal frame** marks our renderer. Everything else is [A2UI Composer](https://github.com/a2ui-project/composer)." The words "teal frame" are 600 and accent. No icon or colour swatch: a square was tried and looked like a missing character. [Added] The canvas says "The teal frame is our renderer. Everything around it is A2UI Composer." The sentence changed because Composer can also open without our renderer, and then there is no frame.

Behaviour:

- Composer must fill the remaining height exactly, with no second page scrollbar.
- Composer has its own theme button, separate from the system theme. The bar must follow Composer's theme: Composer adds `dark-theme` to `<body>` for dark and removes it for light, so style light as the default and override under `body.dark-theme`.
- Give the bar its own prefixed class names so its styles and Composer's can't affect each other.
- **Release the bar and the frame in 7.2 together**, because the bar's text mentions the frame.

**How:** both assemble scripts already edit `composer/index.html` to remove analytics. Add the bar and its stylesheet in that step, before the file is copied to `composer/404.html`, so both copies match. Don't edit `.composer-src/`. Make the script fail if the insertion point is missing, so an upstream update can't silently drop the bar.

Links and the stylesheet address resolve against Composer's `<base href>`, so `../playground/` works on every Composer page, including `/composer/demos`.

A test of the bar on the live Composer page worked in both themes, with no extra scrollbar. Changing Composer's fonts was not tested and is not part of this design.

### 7.2 Preview frame

- A 2px `--site-accent` border round the rendered preview, with a 32px strip inside its bottom edge: `--site-selected` background, 13px text at weight 500, padding 6 by 24. The text is "Blazor renderer by Blazejewicz.A2Ui" or "Avalonia renderer by Blazejewicz.A2Ui".
- Show it in Composer's main workspace only. The Demos page shows many small previews, where it would repeat on every card.
- Other renderers opened in Composer must not get the frame.

**Draw it from the Composer page with CSS, not from the host pages.** Composer tells a host page nothing about where it is shown, but the frame's address is visible in Composer's own page. The stylesheet added for the site bar can do all of it, with no script and no change to the host pages or their size reports.

This was tested on the live site with both renderers. The Blazor frame was also checked in both themes and on the Demos page:

```css
body {
  --site-accent: #0b736d;
  --site-selected: #e0f1ee;
  --site-text: #242424;
}

body.dark-theme {
  --site-accent: #5fcdc4;
  --site-selected: #17332f;
  --site-text: #ffffff;
}

/* The site bar takes its height, Composer fills the rest. */
html,
body {
  height: 100%;
}

body {
  display: flex;
  flex-direction: column;
  margin: 0;
}

.a2ui-site-bar {
  flex: none;
}

a2ui-composer-root {
  display: block;
  flex: 1 1 auto;
  height: auto;
  min-height: 0;
  overflow: hidden;
}

/* The teal frame, for our two renderers in the workspace only. */
a2ui-composer-workspace a2ui-composer-guest-frame:has(> iframe:is([src*="/blazor-composer/"], [src*="/avalonia-composer/"])) {
  box-sizing: border-box;
  border: 2px solid var(--site-accent);
}

a2ui-composer-workspace a2ui-composer-guest-frame > iframe:is([src*="/blazor-composer/"], [src*="/avalonia-composer/"]) {
  height: calc(100% - 32px);
}

a2ui-composer-workspace a2ui-composer-guest-frame:has(> iframe:is([src*="/blazor-composer/"], [src*="/avalonia-composer/"]))::after {
  position: absolute;
  inset: auto 0 0;
  box-sizing: border-box;
  height: 32px;
  padding: 6px 24px;
  background: var(--site-selected);
  color: var(--site-text);
  font: 500 13px/20px Inter, system-ui, sans-serif;
  content: "Blazor renderer by Blazejewicz.A2Ui";
}

a2ui-composer-workspace a2ui-composer-guest-frame:has(> iframe[src*="/avalonia-composer/"])::after {
  content: "Avalonia renderer by Blazejewicz.A2Ui";
}
```

- [Added] The selectors above match folder names only. The site matches its full address instead, so that a page on another site cannot get the label.
- `.a2ui-site-bar` is a suggested class name for the bar.
- The element names come from the pinned Composer commit (`00a78e4`). A new pin could rename them, and the frame would then disappear without an error. Add an E2E check that the frame shows in the workspace and not on `/composer/demos`.
- Local renderers opened from the hosted Composer don't get the frame, because the stylesheet exists only on this site.

### 7.3 Colours on this page

| Part | Light | Dark |
|---|---|---|
| Site bar and frame | Teal `#0b736d`, `#e0f1ee` | `#5fcdc4`, `#17332f` |
| Composer's own UI, left as it is | Indigo `#3f51b5` | `#bac3ff` |
| Rendered components, left as they are | Fluent blue `#0f6cbd` | `#115ea3` |

## 8. Host pages opened directly

Shown when someone opens `/blazor-composer/` or `/avalonia-composer/` outside Composer. The runtime doesn't start.

Shared site header, then one column up to 1216px, padding 72 top and 80 bottom, gap 24.

| Element | Blazor page | Avalonia page [Added] |
|---|---|---|
| Path, 15px mono, muted | `/blazor-composer/` | `/avalonia-composer/` |
| h1, max 24ch | This page runs inside A2UI Composer | Same |
| Lead, 19px, max 62ch | It is the Blazor renderer that Composer loads in a frame. Opened on its own, it has no messages to draw, so it does not start. | Same, with "Avalonia" |
| Primary button | Open it in Composer | Same |
| Link | Try the Playground instead | Same |

Below that, h2 "Options in the address" and a table up to 860px wide:

| Query | Result |
|---|---|
| `?preset=fluent2` | Fluent 2 theme, used by default |
| `?preset=composer` | Matches the look of A2UI Composer |
| `?catalog=sample` | Adds the MetricCard and RatingBar custom components |

Constraints:

- Keep `id="a2ui-standalone-notice"`. A test needs it visible within 300px of the top, containing links to exactly `../composer/` and `../playground/`. The simplest structure is one wrapper with that id round the header and main.
- "Open it in Composer" goes to `../composer/`. A link that preselects this renderer would be better, but it needs the site address at build time. If you add one, keep a plain `../composer/` link too, for example in the header. [Added] The site has that better link; the plain one is in the header.
- None of this may show when the page is embedded.

## 9. Interaction, accessibility and motion

| Element | Default | Hover | Focus | Disabled |
|---|---|---|---|---|
| Text link | Accent. Underlined inside paragraphs | Text colour, underlined | 2px accent outline, 3px offset | |
| Navigation link | Muted | Text colour, underlined | Same | |
| Primary button | `--site-primary`, white text | `--site-primary-hover` [Added] | 2px accent outline, 2px offset | |
| Secondary button | Panel, 1px `--site-line` | Border `--site-control` | Same | 50% opacity |
| Input, select, textarea | Panel, 1px `--site-control` | Same | Same | |

- **Motion:** none. No transitions, scroll effects or entrance animations.
- **Structure:** one `h1` per page, no skipped heading levels, and `header`, `nav`, `main` and `footer` landmarks. The footer facts are a `<dl>` and the three messages an `<ol>`.
- **Focus order** follows reading order. In the Playground: header, examples, surface controls, surface, inspector.
- **Tabs** [Added]: standard pattern. Only the selected tab is in the tab order, arrow keys move between tabs, Home and End jump to the ends, and each tab is linked to its panel with `aria-controls` and `aria-labelledby`.
- **Scrolling code panels** [Added]: add `tabindex="0"` and a label where content overflows, so keyboard users can scroll them.
- **Skip link** [Added]: "Skip to content" as the first focusable element, visible on focus.
- **High contrast mode** [Added]: check that selected rows, tabs and segments are still recognisable in Windows contrast themes.
- **Zoom:** everything must work at 200% zoom and at 320px width.
- Target WCAG 2.2 AA. The page claims it for the Blazor renderer, so the site should meet it too.

## 10. Responsive behaviour

| Width | Landing | Playground |
|---|---|---|
| From about 1150px | Two-column hero, three message columns, two renderer columns | Three columns from about 1100px |
| 761 to 1150px | Diagram below the hero text. Columns wrap as they run out of room | Inspector below, then stacked |
| Up to 760px | Diagram and file paths hidden, hero top padding 56, single columns, footer facts two by two | Stacked: examples, surface, inspector |

Prefer wrapping layouts to extra breakpoints. 760px is the only fixed one on the canvas. Test at 320, 390, 768, 1024, 1280 and 1440px. Only code, tables and tab rows may scroll sideways, never the page.

## 11. Repo rules the redesign must keep

### 11.1 Spec 011 results the design depends on

The canvas already matches all of these. Tests now protect them:

| Rule | Protected by |
|---|---|
| The `h1` is "A2UI Blazor Playground" in the Playground and "A2UI Blazor Gallery" in the hosted gallery | bUnit looks for `header.gallery-header h1`. The heading moves to the examples column, so either wrap it there in `<header class="gallery-header">` or update that selector |
| Login Form opens first, and its card heading "Welcome back" is visible | bUnit (`.gallery-preview-header h2`) and Pages E2E |
| An option is named exactly "All (79)" | Pages E2E, plus bUnit through `#gallery-version-filter` |
| A valid `#payload=` stays rendered after the examples load | bUnit and Pages E2E |
| A bad `#payload=` keeps its error, with no `.gallery-surface-frame` | bUnit |
| Quick starts are described as compile-checked | Fixture tests in both renderer test projects back up the claim |

### 11.2 Other rules

- **CSP** is compared character by character in `ArchitectureInvariantTests.cs`. The landing page's is `default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:`. Self-hosted fonts are allowed through `default-src 'self'`, so no change is needed.
- **Landing page text** the E2E test looks for: the version, `0.2.0-preview.1`, `tools/pack.sh --local`, `tools/pack.ps1 -Local`, `dotnet pack src/A2Ui.Composer -o ./artifacts/local-feed`, both `dotnet add package … --version {version}-local.` commands, `Core included transitively`, `canvas`, `ARIA`, `WCAG 2.2 AA`. It must not contain `dotnet add package Blazejewicz.A2Ui.Core`. Code colouring must not break these strings with extra spaces.
- **Class names used by tests:** many `.gallery-*` names, including `gallery-shell`, `gallery-theme-toggle`, `gallery-surface-frame`, `gallery-preview-header h2`, `gallery-example-list button`, `gallery-step-count`, `gallery-data-model-json`, `gallery-json-input`, `gallery-json-render`, `gallery-telemetry-table`, `gallery-host-code` and `gallery-nav`, plus some `data-action` and `data-tab` attributes. Keep them where the control survives.
- **Tests that need updating** because a control changed: `GalleryWorkspaceTests.cs` (counter text, payload field, preset, custom catalog and kitchen sink buttons, combined tab) and `CspAndAccessibilityAxeE2eTests.cs` (tab and stepper selectors). Change the selector, not what the test proves. In particular, keep the oversized-payload test, using `OnHashChangedAsync` instead of the field, as the new payload tests do.
- **Font files:** the assemble scripts copy only `site/css/site.css` and `site/images`, so both need a step for fonts. The Playground and host pages also run locally without the assembled site, so a missing font must not cause a console error there. The tests fail on any.

### 11.3 Component font

The library's Fluent 2 theme lists Segoe UI first. On the website only, set `--a2ui-font-family-base` to Inter so rendered components match the page. Limit this to the Fluent 2 preset so it doesn't override the Composer preset. Leave the library token as it is, because apps using the package depend on it. Check that visual comparison baselines don't use a page you changed.

## 12. Suggested order of work

1. Fonts, colour tokens and the shared header.
2. Landing page.
3. Host pages opened directly.
4. Playground layout, then controls and tabs, then test updates.
5. Composer site bar and preview frame, together.

The repo works from numbered specs, and the next free number is 013. The branch `feat/website-overhaul` already exists for this work.

## 13. Decisions for Piotr

| # | Decision | Default until decided |
|---|---|---|
| 13.1 | Whether to add "and reviewed by the maintainer" to the AI note. Only Piotr can confirm that | Leave it out |
| 13.2 | Whether the Playground should start in the system theme, as the landing page does | Start light, as today |
| 13.3 | Login Form opens with three red error messages, because its checks run on empty fields. This is correct for the example, but it is the first thing visitors see. Alternatives: open on another example such as Flight Status, which means changing spec 011's rule and its tests | Keep Login Form |

## 14. Done when

- [ ] Landing, Playground, Composer and both host pages match sections 5 to 8 in light and dark.
- [ ] No request leaves the site's origin on the landing page or Playground, and no page has CSP or console errors.
- [ ] Inter and JetBrains Mono are self-hosted with their licences, and "Błażejewicz" renders fully in Inter.
- [ ] Version numbers come from the build, not from typed text.
- [ ] `assemble-pages.sh` and `assemble-pages.ps1` produce the same result, including `composer/404.html`.
- [ ] Every page works by keyboard, at 200% zoom and at 320px, and passes the repo's axe checks.
- [ ] The hosted gallery at `/server`, `/wasm` and `/auto` still works.
- [ ] Share links open the right surface, and bad links keep their error message.
- [ ] Composer has no extra page scrollbar, and the bar follows Composer's theme button.
- [ ] The teal frame shows round both renderers in the workspace, not on Demos cards and not round other renderers.
- [ ] Blazor Hybrid claims stay within the limits in 5.2.
- [ ] The repo's own checks pass (`tools/verify.sh` or `tools/verify.ps1`), plus the Pages E2E suite.
