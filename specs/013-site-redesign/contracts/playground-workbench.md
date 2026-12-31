# Contract: Playground Workbench

The structure, names and copy of `GalleryWorkspace.razor` that visitors, assistive technology and tests rely on. It serves the Playground and the hosted gallery at `/server`, `/wasm` and `/auto`. State and transitions are in [data-model.md](../data-model.md); sizes and colours are in [design-handoff.md](../design-handoff.md) section 6.

Requirements: FR-011 to FR-018 (Playground and hosted gallery), FR-026 (accessible), FR-030 (tests keep their purpose).

## Structure, in reading order

| Part | Element and hooks | Playground | Hosted gallery |
| --- | --- | --- | --- |
| Root | `.gallery-shell` with `data-a2ui-theme`, `data-a2ui-preset` | Yes | Yes |
| Skip link | `a.site-skip-link` | In `playground.html` | First in the shell |
| Site header | `header.site-header` | In `playground.html`, from the assembly | No |
| Top row | `nav.gallery-nav` "Render modes", `.gallery-mode-badge` | No | Yes |
| Examples | `aside` named "Examples" | Yes | Yes |
| Page heading | `header.gallery-header h1`, inside Examples | "A2UI Blazor Playground" | "A2UI Blazor Gallery" |
| Surface column | `main#main.gallery-main`, `tabindex="-1"` | Yes | Yes |
| Inspector | `section` named "Inspector" | Yes | Yes |
| "Your JSON is not sent to a server" note | `p` | Yes | No |

## Examples

| Control | Hook | Copy |
| --- | --- | --- |
| Name filter | `input[type=search]`, name "Filter examples" | Placeholder "Filter by name" |
| Version select | `#gallery-version-filter`, name "Protocol version" | "v1.0 (36)", "v0.9 and v0.9.1 (43)", "All (79)", with counts from the loaded examples |
| Special entries | `.gallery-example-list button[data-example="kitchen-sink"]`, `[data-example="custom-catalog"]` | "Kitchen sink, all 18 components", "Custom catalog sample" |
| Rows | `.gallery-example-list button`, `aria-current="true"` when selected | `.example-title`, and `.example-version` when versions are mixed |
| No match | `p` | "No example matches that name." |

The two special entries come first, use `.example-title` like every row, and are not affected by the filters. A line separates them from the examples.

## Surface column

| Control | Hook | Copy |
| --- | --- | --- |
| Title and description | `.gallery-preview-header h2`, `p` | From the selection |
| Preset | `select.gallery-preset-select`, name "Theme preset" | "Fluent 2", "Composer look" |
| Theme | `button.gallery-theme-toggle`, `aria-pressed` | "Dark mode" while light, "Light mode" while dark |
| Messages | `button.gallery-message`, `aria-pressed="true"` when applied | "1 createSurface", and so on. A message with no known name shows its number and "message" |
| Next | `button[data-action="step-one"]`, disabled at the end | "Next message" |
| Reset | `button[data-action="step-reset"]`, disabled at the start | "Reset" |
| Counter | `.gallery-step-count`, `aria-live="polite"` | "2 of 3 messages applied" |
| Share link error | `.gallery-payload-error`, `role="alert"` | Existing messages |
| Surface | `.gallery-surface-frame` | Hints from hand-off 6.2 |

`.gallery-surface-frame` is absent when nothing has been selected, for example after a bad share link on a fresh page.

## Inspector

Tabs are `button[role=tab]` with `data-tab`, in this order:

| `data-tab` | Label | Panel content and hooks |
| --- | --- | --- |
| `live-json` (open first) | JSON | `textarea.gallery-json-input`, `button.gallery-json-render`, `button.gallery-share` |
| `data-model` (new) | Data model | `.gallery-data-model-json` |
| `log` | Events | `ol.gallery-event-log`, or the empty text |
| `telemetry` | Telemetry | `.gallery-telemetry-panel`, `.gallery-telemetry-table`, Refresh, Clear |
| `host-code` | Host code | `.gallery-host-code` with the two Blazor snippets, and the link to Getting Started |

- Only the selected tab is in the tab order. Each tab has `aria-controls`, and the panel has `role="tabpanel"` and `aria-labelledby`. Only the selected panel is rendered, with one constant `id`, so `aria-controls` always points to an element that exists.
- The arrow keys move to the next or previous tab and wrap round. Home and End go to the first and last. Moving opens the tab. With Alt, Ctrl or Meta these keys keep their browser meaning, so Alt+Left still goes back.
- An error from rendering or sharing uses `.gallery-json-error` with `role="alert"` under the textarea, and the textarea points to it with `aria-describedby` and `aria-invalid`.
- Sharing uses a `role="status"` element that is always present. It says "Link copied". If copying is not possible, the link is shown in `input.gallery-share-link`, read-only.
- Code blocks and the telemetry table can scroll sideways, so they have `tabindex="0"` and a name.

## `gallery-theme.js`

Existing functions keep their names and behaviour, including `OnHashChangedAsync` as the callback. Only `getLocationInfo` loses `baseUrl`, which nothing reads any more. Added:

| Function | Does |
| --- | --- |
| `revealSelected(list)` | Scrolls the list so the selected row is visible. Never scrolls the page |
| `connectTabs(tablist)` | Handles the arrow, Home and End keys |

## Tests that change

Each keeps what it proves (FR-030).

| Today | After |
| --- | --- |
| Counter "0 / 3" | "0 of 3 messages applied" |
| `[data-action='step-all']` | Choose the last message |
| `input.gallery-payload-input` and `button.gallery-payload-load` | Call `OnHashChangedAsync`, including the oversized payload |
| `button.gallery-kitchen-sink-btn`, `button.gallery-custom-catalog-toggle` | The two special entries. Turning the custom catalog off becomes choosing another row |
| `button.gallery-preset-toggle` | `select.gallery-preset-select` |
| Data model in the `log` tab | `data-model` tab |
| Host code shows `AddA2UiAvalonia` | Host code shows `AddA2UiBlazor` and the Getting Started link. The Avalonia snippets stay covered by `QuickstartSnippetTests` |
| `#gallery-version-filter` "All (2)" | Same check, with the filter set to "All" where a test needs a v0.9.1 example |
| Login Form opens first, in `GalleryWorkspaceTests` and the Playground check of `GitHubPagesStaticSiteE2eTests` | Flight Status opens first, with "New York" as a heading in the surface |
| `RenderModeAndHydrationE2eTests` clicks the first row with another title | Same check on `.gallery-example-list button:not([data-example])`. Kitchen sink would come first, and its video address (`https://example.com/…`) can cause a console error |

New checks: message N equals N single steps for all 79 examples; no two rows look the same with "All" selected; JSON that cannot be read, or has no `createSurface`, leaves the text, the surface and the values typed into it in place; sharing JSON over 64 KiB shows the error next to the editor; a second bad link keeps the current surface; the JSON tab is open first; the Events tab with and without entries; both surface hints and the load error; tabs by keyboard in a real browser.
