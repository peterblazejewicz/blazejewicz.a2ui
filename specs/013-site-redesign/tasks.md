---

description: "Task list for the website redesign"
---

# Tasks: Website Redesign

**Input**: Design documents from `/specs/013-site-redesign/`

**Prerequisites**: [plan.md](plan.md), [spec.md](spec.md), [research.md](research.md), [data-model.md](data-model.md), [contracts/](contracts/), [quickstart.md](quickstart.md). Exact copy, colours and sizes are in [design-handoff.md](design-handoff.md), called "hand-off" below.

**Tests**: Included. FR-023 (frame check), FR-026 (accessible) and FR-030 (tests keep their purpose) ask for them, and the constitution's Principle III (test-first) applies. In each phase the tests come first and must fail before the change, unless the task says otherwise.

**Organization**: One phase per user story, after a shared foundation. Each phase ends with the three gates below.

## Format: `[ID] [P?] [Story?] Description`

- **[P]**: can run in parallel with its neighbours (different files, no dependency on an unfinished task)
- **[Story]**: the user story from spec.md (US1 to US4)

## Conventions

- **Names used below**: "static-site test" is `tests/A2Ui.Wasm.E2E.Tests/Suites/GitHubPagesStaticSiteE2eTests.cs`. "Both scripts" are `tools/assemble-pages.sh` and `tools/assemble-pages.ps1`. "The workspace" is `samples/A2Ui.Blazor.Gallery.Client/Components/GalleryWorkspace.razor`.
- **Do not change** anything under `src/`, `specification/`, `catalogs/` or `conformance/`.
- **Source comments** describe behaviour and never cite planning IDs or planning file names.
- **Reuse first**: search the repository before adding a helper, constant or check.

### The three gates

Every phase ends with these, in this order.

1. **Verification gate.** Run what the task lists. "Static-site run" means [quickstart.md](quickstart.md) scenario 2: assemble with `tools/assemble-pages.ps1` (the Composer build from T001 is reused), run `Layer=PagesStaticSite`, then confirm that both scripts give identical output. Everything passes with zero warnings.
2. **Review gate.** One fresh-context, read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against its tasks, the cited spec and contract sections, and `.specify/memory/constitution.md`. It also checks (a) whether a test fails when each changed argument, constant or branch changes, and (b) whether a new constant, format or check already exists in the repository. Fix blocking findings and run the verification gate again. Record the others, or a one-line reason for rejecting them, in the implement report.
3. **Commit.** Check `git status --short`, stage only this phase's files by explicit path (never `git add -A`, `git add .` or `git commit -a`), and commit with a descriptive message. Never use `--no-verify` and never push. Leave the untracked `Claude outputs/` folder alone. `tasks.md` also shows as modified, because tasks are ticked along the way; it is committed in T070.

---

## Phase 1: Setup

**Purpose**: A known starting point.

- [X] T001 Check the baseline: `git status --short` shows only `specs/013-site-redesign/` and `Claude outputs/`, `.specify/feature.json` points to `specs/013-site-redesign`, and the prerequisites in `specs/013-site-redesign/quickstart.md` are installed. Run the static-site test once on the unchanged site, building Composer with `-BuildComposer` if `.composer-src/shell/dist/a2ui-composer-pages/` is missing, so that later failures are known to be new
- [X] T002 Commit the design documents on their own, staging only `specs/013-site-redesign/`, with a message in the form earlier features used: `docs(specs): add 013-site-redesign spec, plan, contracts, and tasks`

---

## Phase 2: Foundation (blocks all user stories)

**Purpose**: The shared look, the shared header, and the assembly step that inserts it. The landing page is the first page to use them.

### Tests first

- [X] T003 Add a header check to `tests/A2Ui.Wasm.E2E.Tests/Suites/GitHubPagesStaticSiteE2eTests.cs`. It takes a list of pages with the root and current link of each, starting with `index.html` only. For each page it asserts one `.site-header`, the build version in `.site-version`, the five links from `contracts/site-assembly.md` (Header fragment), `aria-current="page"` on the expected link only, and no `{{` in the HTML. Also assert that `css/site-shared.css`, the four fonts and the two licence files exist in the assembled site
- [X] T004 [P] Add `site/header.html` to the HTML files scanned by `EnumerateOwnedLivingDocs` in `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs`, so the emoji and upstream-address checks cover it (passes from the start)

### Implementation

- [X] T005 [P] Add the four WOFF2 files from research R9 (fonts) to `site/fonts/`, taken from the npm packages `@fontsource-variable/inter@6.0.2` and `@fontsource-variable/jetbrains-mono@6.0.2` (`npm pack`, no new dependency), with their licences as `site/fonts/inter-LICENSE.txt` and `site/fonts/jetbrains-mono-LICENSE.txt`. The file sizes must equal the table in R9
- [X] T006 [P] Add Inter and JetBrains Mono, with their source and the SIL Open Font License 1.1, to `NOTICE`
- [X] T007 [P] Create `site/css/site-shared.css` as defined in `contracts/site-styles.md` (`site-shared.css`): `@font-face` rules with the packages' `unicode-range` values, the `--site-*` properties from hand-off 4 with `light-dark()`, and the listed `.site-*` classes with the states from hand-off 5.1 and 9. No element selectors and no `color-scheme`
- [X] T008 [P] Create `site/header.html` with the markup in `contracts/site-assembly.md` (Header fragment)
- [X] T009 Put the marker `<!-- site-header -->` and a link to `css/site-shared.css` (before `site.css`) in `site/index.html`. The old intro block already uses `class="site-header"`: turn it into a `<section>` with another class, in `site/index.html` and `site/css/site.css`, so the page has one site header. The rest of the old page stays until User Story 1
- [X] T010 Add the render step from `contracts/site-assembly.md` to `tools/assemble-pages.sh` as one function, and use it for `index.html` in place of the current loop. It replaces every placeholder in `data-model.md` section 2.1 (`{{VERSION}}`, `{{COMPOSER_VERSION}}`, `{{SITE_BASE_URL}}`, `{{SITE_BASE_URL_ENCODED}}`, `{{ROOT}}`) and sets root and current link per page from `data-model.md` section 2.2. Copy `site/css/site-shared.css` and `site/fonts/`. Add the contract's self-checks for the shared files and for `index.html`; later phases add their own pages
- [X] T011 [P] Make the same changes in `tools/assemble-pages.ps1`. Use `String.Replace`, not `-replace`, and write UTF-8 without BOM with LF (research R6, same result from both scripts)
- [X] T012 [P] Update the docs that describe the assembly: the version bullet in `docs/composer-dx.md` section 7 (shared header, both version placeholders), the `tools/assemble-pages.{ps1,sh}` row in `CONTRIBUTING.md`, and the `site/` entries in `AGENTS.md` and `.agents/skills/project-structure/SKILL.md` (shared header, `site/css/`, `site/fonts/`)

### Gates

- [X] T013 Verification gate (Foundation): `pwsh tools/verify.ps1 -Wasm`, then the static-site run
- [X] T014 Review gate (Foundation): T003 to T012 against `contracts/site-assembly.md`, `contracts/site-styles.md`, FR-001 to FR-005 (shared look, one definition, fonts, header, version)
- [X] T015 Commit (Foundation): the files from T003 to T012, which are `site/`, both scripts in `tools/`, `NOTICE`, `AGENTS.md`, `CONTRIBUTING.md`, `docs/composer-dx.md`, `.agents/skills/project-structure/SKILL.md`, and the two test files

**Checkpoint**: The old landing page shows the new header with the build version. All stories can start.

---

## Phase 3: User Story 1 - Understand the project from the landing page (Priority: P1, MVP)

**Goal**: A new landing page that explains A2UI, compares the renderers, and gives install steps that work.

**Independent Test**: Assemble the site, open the landing page in light and dark at the listed widths, and compare it with the canvas artboards "Landing, light", "Landing, dark" and "Landing, phone".

### Tests for User Story 1

- [X] T016 [US1] Make the accessibility scan reusable: move `RunWcag22AaScanAsync` and `AssertNoAxeViolations` from `tests/A2Ui.Blazor.E2E.Tests/Suites/CspAndAccessibilityAxeE2eTests.cs` to a new `tests/A2Ui.Blazor.E2E.Tests/Fixtures/AxeScan.cs`, and link that file into `tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj` with `<Compile Include>`, together with a reference to `Deque.AxeCore.Playwright` (the version is already in `Directory.Packages.props`). Behaviour does not change
- [X] T017 [US1] In `tests/A2Ui.Wasm.E2E.Tests/Suites/GitHubPagesStaticSiteE2eTests.cs`, add two helpers for any page: an accessibility scan of the page as it is now, run after the CSP assertions, and "no sideways scrolling" at 320, 390, 768, 1024, 1280 and 1440px. Use both in `VerifyLandingPageAsync`, scanning once with the browser's `prefers-color-scheme` set to light and once to dark, and add the landing checks from `contracts/pages.md`:
  - headline, lead, both buttons and the pre-1.0 note visible at 1280 by 900 without scrolling
  - the diagram exposed once with its text alternative, and hidden at 760px
  - flight number, origin, destination, status and both times (as `h:mm tt`) equal the values in `catalogs/basic/v1/examples/flight-status.json`
  - four distinct accessible names for the Composer links, each naming the renderer
  - "Błażejewicz" drawn with the site's Inter, with both Inter files loaded
  - the Composer bridge version read from `src/A2Ui.Composer/A2Ui.Composer.csproj` instead of the typed `0.2.0-preview.1`
  - no `--source` on the page, and the two `<add key=…>` feed lines equal those in `docs/getting-started.md`
- [X] T018 [P] [US1] Add a stylesheet test to `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs`: colour values appear only in `site/css/site-shared.css`, no listed file uses `transition`, `animation` or smooth scrolling, and `site-shared.css` has only the selectors allowed in `contracts/site-styles.md` and no `color-scheme`. What counts as a colour value is defined there too. List `site-shared.css` and `site.css` now; later phases add their own file

### Implementation for User Story 1

- [X] T019 [US1] Rewrite `site/index.html` to the structure in `contracts/pages.md` (Landing page) with the copy from hand-off 5.2 to 5.7, plus the sentence under "Same JSON, two renderers" from FR-007 (landing content). Draw the diagram and the three surface pictures in HTML and inline SVG with classes only. Follow the claim limits in hand-off 5.2 (Blazor Hybrid) and keep code strings free of extra spaces. Keep the content security policy unchanged
- [X] T020 [US1] Rewrite `site/css/site.css` for the new page: `color-scheme: light dark`, layout and sizes from hand-off 4, 5 and 10, wrapping layouts with 760px as the only fixed breakpoint. Remove every old rule, including the temporary one from T009

### Gates for User Story 1

- [X] T021 [US1] Verification gate (User Story 1): `pwsh tools/verify.ps1 -E2E -Wasm` (`-E2E` because T016 touches that project), then the static-site run
- [X] T022 [US1] Review gate (User Story 1): T016 to T020 against `contracts/pages.md`, FR-006 to FR-010 (landing page), FR-026 to FR-028 (accessible, responsive, no motion), and the claims against `docs/getting-started.md`, `docs/architecture.md` and `docs/composer-dx.md`
- [X] T023 [US1] Commit (User Story 1): the files from T016 to T020, which are `site/index.html`, `site/css/site.css`, and the changed files in `tests/A2Ui.Core.Tests/`, `tests/A2Ui.Blazor.E2E.Tests/` and `tests/A2Ui.Wasm.E2E.Tests/`

**Checkpoint**: The landing page is complete and can ship on its own.

---

## Phase 4: User Story 2 - Try examples in the Playground workbench (Priority: P2)

**Goal**: One workbench with examples, surface and inspector, used by the Playground and the hosted gallery.

**Independent Test**: In the Playground, run the pick, step, edit, share and inspect flow in light and dark. Then confirm the same flow in the hosted gallery at `/server`, `/wasm` and `/auto`.

### Prove the shared files first

- [X] T024 [US2] Link `site/css/site-shared.css` and the four fonts into `samples/A2Ui.Blazor.Gallery.Client/A2Ui.Blazor.Gallery.Client.csproj` with `A2UiLinkedStaticWebAsset`, as `css\…` and `fonts\…`. Load the stylesheet before `gallery.css` in `samples/A2Ui.Blazor.Gallery/Components/App.razor` and `samples/A2Ui.Blazor.Gallery.Client/wwwroot/playground.html`. In `StrictCsp_NoViolationsConsoleErrorsOrPageErrorsAsync` (`tests/A2Ui.Blazor.E2E.Tests/Suites/CspAndAccessibilityAxeE2eTests.cs`), assert that `css/site-shared.css` answers 200 and that a `--site-*` property has a value. Run that test. This is the open assumption in research R2 (shared files): **if it fails, stop and report before building on it**

### Tests for User Story 2

- [X] T025 [US2] Move the existing tests in `tests/A2Ui.Blazor.Tests/GalleryWorkspaceTests.cs` to the new controls, following the table "Tests that change" in `contracts/playground-workbench.md`. Each test keeps what it proves, including the payload over 64 KiB, now through `OnHashChangedAsync`. The default-example test now expects Flight Status (v1.0): add it to the test examples after Login Form, so that the test proves the preference and not the order
- [X] T026 [US2] Add new tests to `tests/A2Ui.Blazor.Tests/GalleryWorkspaceTests.cs`:
  - for all 79 examples (`GalleryCorpusLoader.LoadAll()`), choosing message N gives the same surface and data model as N times "Next message"
  - choosing message 2 after typing into a field drops the typed value
  - counts in the version select come from the examples, v1.0 is selected first, no two rows have the same label with "All", and the no-match text appears
  - JSON that cannot be read, or has no `createSurface`, shows an error by the editor and keeps the text, the surface and a value typed into it
  - sharing JSON over 64 KiB shows the error by the editor; blocked copying shows the link
  - a bad link after a good selection keeps the surface; on a fresh page there is no `.gallery-surface-frame`
  - changing preset or theme keeps the example, the applied messages and the edited JSON
  - the JSON tab is open first
  - the Events tab shows its empty text, then `ACTION` and `DATA` entries with the newest first, and never more than the limit in `data-model.md` section 1.3
  - the surface area shows the hint for no applied messages, the hint for `createSurface` only, and the load error with no surface area when the examples cannot be loaded (`data-model.md` section 1.7)
  - the hosted gallery shows the render-mode links and badge but not the "not sent to a server" note, and the Playground the reverse
- [X] T027 [P] [US2] Update the browser tests in `tests/A2Ui.Blazor.E2E.Tests/Suites/`: in `RenderModeAndHydrationE2eTests.cs`, pick rows with `.gallery-example-list button:not([data-example])`. In `CspAndAccessibilityAxeE2eTests.cs`, add a keyboard test for the tabs (arrows wrap, Home, End, focus moves, the page does not scroll). In `WasmStreamingSseE2eTests.cs`, scan `/wasm-stream` with `AxeScan` once the stream is complete
- [X] T028 [P] [US2] Extend `VerifyPlaygroundAsync` in `tests/A2Ui.Wasm.E2E.Tests/Suites/GitHubPagesStaticSiteE2eTests.cs`: add `playground/index.html` to the header check, assert that `playground/playground.html` is gone, use the width helper, and scan in light and, after clicking `.gallery-theme-toggle`, in dark (the Playground ignores the system theme, so assert that `data-a2ui-theme` is `dark` before the second scan). Replace the checks for "Login Form" and "Welcome back" with the headings "Flight Status" and "New York". Also check that Flight Status is visible in the list while the page is at the top, that the columns stack as examples, surface, inspector at 390px, and that the skip link stays on the page
- [X] T029 [P] [US2] Add `samples/A2Ui.Blazor.Gallery.Client/wwwroot/css/gallery.css` to the stylesheet test in `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs`

### Implementation for User Story 2

- [X] T030 [US2] Rework the state in the workspace, `samples/A2Ui.Blazor.Gallery.Client/Components/GalleryWorkspace.razor`:
  - add the private records with `data-model.md` `Selection.Key`, `Selection.Title`, `Selection.Description`, `Selection.Messages`, and `data-model.md` `EventEntry.Kind`, `EventEntry.Text`. For examples, the description and messages come from `data-model.md` `GalleryExampleItem.Description` and `GalleryExampleItem.RawJsonMessages`
  - replace the seven old fields with `data-model.md` `Workspace state._selection`, and keep `Workspace state._processedCount`, `Workspace state._activeSurfaceId`, `Workspace state._surfaceRenderKey` and `Workspace state._eventLog` as defined there
  - open with `v1_0/basic/flight-status.json` instead of `login-form.json`
  - send every source through one `Show` method, with the transitions and the check for new JSON in `data-model.md` section 1.6
  - split the shared error into `data-model.md` `Workspace state._jsonError` and `Workspace state._linkError`, and keep `Workspace state._loadError`
  - remove the fields listed as removed in `data-model.md` section 1.3, `ToggleCustomCatalog`, `LoadFromPayloadInput`, `StepAll` and the `fallbackSurfaceId` parameters
- [X] T031 [US2] Build the examples column and the hosted top row in the workspace (`GalleryWorkspace.razor`) per `contracts/playground-workbench.md` (Structure, Examples): the hosted gallery's own skip link, the heading, the filters from `data-model.md` `Workspace state._searchText` and `Workspace state._versionFilter`, the two special entries, and rows sorted and labelled by `data-model.md` section 1.5 from `data-model.md` `GalleryExampleItem.Name`, `GalleryExampleItem.Title`, `GalleryExampleItem.Filename`, `GalleryExampleItem.ProtocolVersion` and `GalleryExampleItem.IsBasic`. Call `revealSelected` from T034 after the first selection
- [X] T032 [US2] Build the surface column in the workspace (`GalleryWorkspace.razor`) per `contracts/playground-workbench.md` (Surface column): title and description, preset select and theme button from `data-model.md` `Workspace state._useComposerPreset` and `Workspace state._isDarkTheme`, one button per message, "Next message", "Reset", the counter, and the surface area states in `data-model.md` section 1.7
- [X] T033 [US2] Build the inspector in the workspace (`GalleryWorkspace.razor`) per `contracts/playground-workbench.md` (Inspector) and hand-off 6.3: five tabs from `data-model.md` `Workspace state._activeTab`, the editor on `Workspace state._liveJsonText`, sharing with `Workspace state._shareStatus` and `Workspace state._shareUrl`, Data model and Events as separate tabs, Status as the third telemetry column, and the Blazor snippets from `GalleryHostCodeSamples` with the Getting Started link. Call `connectTabs` from T034 after the first render
- [X] T034 [P] [US2] Add `revealSelected(list)` and `connectTabs(tablist)` to `samples/A2Ui.Blazor.Gallery.Client/wwwroot/js/gallery-theme.js` per research R13 and R14 (tab keys, selected row in view). Existing functions stay as they are
- [X] T035 [P] [US2] Add the skip link and the header marker to `samples/A2Ui.Blazor.Gallery.Client/wwwroot/playground.html`, and set the skip link's address in `samples/A2Ui.Blazor.Gallery.Client/wwwroot/js/playground-boot.js` (research R15, skip link). Keep the content security policy unchanged
- [X] T036 [US2] Rewrite `samples/A2Ui.Blazor.Gallery.Client/wwwroot/css/gallery.css` per `contracts/site-styles.md` (`gallery.css`) and hand-off 6 and 10: three wrapping columns, site colours only, library danger tokens for errors, Inter on `.gallery-shell` for both presets, one forced-colours rule. `body` sets only margin, background and colour. Keep the classes that `samples/A2Ui.Blazor.Gallery.Client/Pages/WasmStreamDemo.razor` uses, and remove both sets of dark rules
- [X] T037 [P] [US2] In `tools/assemble-pages.sh`, rename `playground/playground.html` to `playground/index.html` instead of copying it, run the render step on it, delete the `playground.html.br` and `.gz` copies, and add its self-checks
- [X] T038 [P] [US2] Make the same changes in `tools/assemble-pages.ps1`
- [X] T039 [P] [US2] Rewrite "Workbench Features & Routes" in `samples/A2Ui.Blazor.Gallery/README.md` for the new controls and the five tabs

### Gates for User Story 2

- [X] T040 [US2] Verification gate (User Story 2): `pwsh tools/verify.ps1 -E2E -Wasm`, the static-site run, and `pwsh tools/visual-diff.ps1 -Base d2c955c -Renderer blazor -FailOnDiff`, which must find no difference (SC-010, captures and budgets unchanged)
- [X] T041 [US2] Review gate (User Story 2): T024 to T039 against `contracts/playground-workbench.md`, `contracts/site-styles.md`, `data-model.md` section 1, FR-011 to FR-019 (Playground and gallery), FR-026 to FR-028 (accessible, responsive, no motion) and FR-030 (tests keep their purpose)
- [X] T042 [US2] Commit (User Story 2): the files from T024 to T039, which are the changed files in `samples/A2Ui.Blazor.Gallery.Client/`, `samples/A2Ui.Blazor.Gallery/`, `tests/`, and both scripts in `tools/`

**Checkpoint**: Playground and hosted gallery work in the new layout, and the showcase captures are unchanged.

---

## Phase 5: User Story 3 - Know whose work is on screen in Composer (Priority: P3)

**Goal**: A site bar above Composer and a labelled teal frame round this project's two renderers, added at assembly.

**Independent Test**: Assemble the site with Composer, open each renderer in the workspace, switch Composer's theme, then open the Demos page.

### Tests for User Story 3

- [X] T043 [US3] Extend `VerifySameOriginComposerAsync` in `tests/A2Ui.Wasm.E2E.Tests/Suites/GitHubPagesStaticSiteE2eTests.cs`: add `composer/index.html` and `composer/404.html` to the header check. In the workspace, check for both hosts the bar text, the 2px frame and the right label, that bar plus Composer fill the window with no page scrollbar at 1280 by 900 and at 768 by 900 (where the bar wraps), and that the colours of bar and frame change with Composer's own theme button. Check that `/composer/demos` has the bar with working links and no frame, and that opening `playground/` as the renderer shows no frame
- [X] T044 [P] [US3] In `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs`, add `site/css/composer.css` to the stylesheet test and `site/composer-bar.html` to the scanned HTML files

### Implementation for User Story 3

- [X] T045 [P] [US3] Create `site/css/composer.css` per `contracts/site-styles.md` (`composer.css`): the rules from hand-off 7.2 without its two colour blocks, and the bar from hand-off 7.1
- [X] T046 [P] [US3] Create `site/composer-bar.html`: the `a2ui-site-bar` wrapper with the header marker and the sentence from hand-off 7.1
- [X] T047 [P] [US3] Add the Composer step from `contracts/site-assembly.md` to `tools/assemble-pages.sh`, in the given order, before the copy to `composer/404.html`, with the exact error message for a missing insertion point and the self-checks for both pages
- [X] T048 [P] [US3] Make the same changes in `tools/assemble-pages.ps1`. The built Composer page can have CRLF line endings
- [X] T049 [P] [US3] Describe the bar, the frame, the element names they rely on, and the error for a missing insertion point in `docs/composer-dx.md` section 7. Say that `tools/composer-dev.mjs` shows neither

### Gates for User Story 3

- [X] T050 [US3] Verification gate (User Story 3): `pwsh tools/verify.ps1 -Wasm`, the static-site run with Composer, and `quickstart.md` scenario 3, where both scripts must stop with the message
- [X] T051 [US3] Review gate (User Story 3): T043 to T049 against `contracts/site-assembly.md` (Composer step), `contracts/site-styles.md` and FR-020 to FR-023 (bar, frame, assembly, check)
- [X] T052 [US3] Commit (User Story 3): the files from T043 to T049, bar and frame together, which are `site/css/composer.css`, `site/composer-bar.html`, both scripts in `tools/`, `docs/composer-dx.md`, and the two test files

**Checkpoint**: Visitors can tell which part of the Composer page is this project.

---

## Phase 6: User Story 4 - Get a useful page when opening a renderer host directly (Priority: P4)

**Goal**: Both host pages explain themselves when opened directly, at no cost inside Composer.

**Independent Test**: Open `/blazor-composer/` and `/avalonia-composer/` directly in light and dark, then load each inside Composer and confirm nothing changed there.

### Tests for User Story 4

- [X] T053 [US4] In `tests/A2Ui.Wasm.E2E.Tests/Suites/GitHubPagesStaticSiteE2eTests.cs`, add both host pages to the header check. Extend `VerifyDirectTopLevelNoticeAsync` with no request to another origin and no CSP violation (as `VerifyLandingPageAsync` checks them), the heading, the three address options, the skip link staying on the page (also with `?preset=composer`), the width helper, and a scan in the browser's light and dark `prefers-color-scheme`. Extend `VerifyTrustedComposerFlowAsync` to assert that `host-page.css`, `site-shared.css` and fonts are not requested when embedded. The existing budgets stay as they are
- [X] T054 [P] [US4] Add `site/css/host-page.css` to the stylesheet test in `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs`

### Implementation for User Story 4

- [X] T055 [P] [US4] Create `site/css/host-page.css` per `contracts/site-styles.md` and hand-off 8: import `site-shared.css`, set `color-scheme: light dark`, and style the page and its table
- [X] T056 [P] [US4] Change the Blazor host in `samples/A2Ui.Blazor.Composer.Host/`: link `host-page.css`, `site-shared.css` and the fonts in `A2Ui.Blazor.Composer.Host.csproj`, replace the notice in `wwwroot/index.html` with the structure in `contracts/pages.md` (Host pages), load the stylesheet and set the skip link in the direct-open branch of `wwwroot/js/host-boot.js`, and remove the old notice rules from `wwwroot/css/host.css`
- [X] T057 [P] [US4] Make the same changes for Avalonia in `samples/A2Ui.Avalonia.Composer.Host/` (`A2Ui.Avalonia.Composer.Host.csproj`, `wwwroot/index.html`, `wwwroot/main.js`, `wwwroot/css/host.css`). Keep the `html.a2ui-standalone` rules, because this host turns page scrolling off when embedded
- [X] T058 [P] [US4] Run the render step on `blazor-composer/index.html` and `avalonia-composer/index.html` in `tools/assemble-pages.sh`, and add their self-checks
- [X] T059 [P] [US4] Make the same changes in `tools/assemble-pages.ps1`
- [X] T060 [P] [US4] Update the `#a2ui-standalone-notice` bullet in `docs/composer-dx.md` section 7 for the new page and its stylesheet, loaded only when opened directly

### Gates for User Story 4

- [X] T061 [US4] Verification gate (User Story 4): `pwsh tools/verify.ps1 -Wasm`, then the static-site run with the embedded budgets unchanged
- [X] T062 [US4] Review gate (User Story 4): T053 to T060 against `contracts/pages.md` (Host pages), FR-024 to FR-028 (direct-open page, embedded hosts unchanged, accessible, responsive, no motion)
- [X] T063 [US4] Commit (User Story 4): the files from T053 to T060, which are `site/css/host-page.css`, the changed files in both `samples/*.Composer.Host/` folders, both scripts in `tools/`, `docs/composer-dx.md`, and the two test files

**Checkpoint**: All four surfaces share one look, one header and one version.

---

## Phase 7: Polish

**Purpose**: Leftovers, the checks that need a person, and the release note.

- [X] T064 [P] Add an `Unreleased` section to `CHANGELOG.md` with a short entry for the redesigned site and gallery, including Flight Status as the new first example. No package changes
- [X] T065 Run `specs/013-site-redesign/quickstart.md` scenario 8 (leftovers) and remove what it finds. Read `docs/composer-dx.md` section 7 and `samples/A2Ui.Blazor.Gallery/README.md` once against the finished pages
- [X] T066 Run `specs/013-site-redesign/quickstart.md` scenarios 4 to 6 (look at the pages, Playground flow, hosted gallery), including the steps by hand for zoom and keyboard. Also run the Playground and both host projects locally, without the assembled site: they must work with no console errors, except the missing `examples.json` in the Playground
- [X] T067 Ask the maintainer to compare each page with its canvas artboards and to check the Playground in a Windows contrast theme, using the preview from `specs/013-site-redesign/quickstart.md` scenario 4 (SC-012, match with the canvas). The canvas shows the Playground with Login Form, so choose that example first. Only the maintainer can tick this. T068 to T070 do not wait for it; anything the maintainer finds is fixed in a follow-up commit
- [X] T068 Verification gate (Polish): `pwsh tools/verify.ps1 -E2E -Wasm`, the static-site run, and the visual diff in `specs/013-site-redesign/quickstart.md` scenario 7
- [X] T069 Review gate (Polish): the phase diff and `CHANGELOG.md` against FR-029 to FR-031 (plain code, tests, docs) and SC-013 (no leftovers)
- [X] T070 Commit (Polish): the files from T064 to T066 and the ticked `specs/013-site-redesign/tasks.md`

---

## Dependencies and order

```text
Setup -> Foundation -> US1 (landing page, MVP) -> US2 (Playground) -> US3 (Composer) -> US4 (host pages) -> Polish
```

- **Foundation blocks every story.** It brings the shared stylesheet, the fonts, the header and the render step.
- **The stories need each other in only two places.** US2 and US4 use the page helpers from T017, and US2, US3 and US4 add a file to the test from T018. If a story goes before US1, do T016 to T018 first.
- **They still run one after another**, because each changes both scripts, the static-site test and `ArchitectureInvariantTests.cs`, and each is its own commit.
- **Within US2**, T024 comes first and can stop the phase. T030 to T033 change the same file, in that order, and T034 comes before T031 because T031 and T033 call its functions. T036 follows the markup.

## Parallel examples

| Phase | Together |
| --- | --- |
| Foundation | T005, T006, T007 and T008 (fonts, notice, stylesheet, header), then T011 and T012 (PowerShell script, docs) after T010 |
| US1 | T018 (stylesheet test) beside T017 (page tests) |
| US2 | T027, T028 and T029 (three test projects), then T034 beside T030, and T035, T037, T038 and T039 beside the workspace tasks |
| US3 | T045 to T049 (five different files) |
| US4 | T055 to T060 (stylesheet, both hosts, both scripts, docs) |

Two agents working on both scripts at once must follow the contract text, not each other's code. The comparison in the static-site run shows any difference.

## Implementation strategy

1. **MVP**: Setup, Foundation and User Story 1. Stop, look at the landing page and decide whether to ship. The other pages keep working as they do today.
2. **Then one story at a time**, in priority order. Each leaves the site complete and publishable.
3. **Polish** last. T067 stays open until the maintainer has looked at the pages. The other tasks finish without it.

SpecKit's hooks add the `cupid` guard before the first edit and the `cupid` review after the last phase. They are not tasks here.
