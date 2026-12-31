# Implementation Plan: Website Redesign

**Branch**: `feat/website-overhaul` | **Date**: 2026-12-30 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `/specs/013-site-redesign/spec.md`

## Summary

Redesign the four public surfaces of the GitHub Pages site: the landing page, the Playground, a site bar and preview frame on the Composer page, and the page shown when a renderer host is opened directly.

Three choices carry the work:

1. **One shared stylesheet.** `site/css/site-shared.css` holds the fonts, colours and header. Each colour is written once with `light-dark()`, and every page already has something that sets `color-scheme`, so no page repeats a dark value. The gallery and hosts link the file with the repository's existing linked-asset mechanism.
2. **One header, inserted during assembly.** `site/header.html` replaces a marker in each page, with the version from the build. The Composer bar uses the same step.
3. **The Playground stays one component.** `GalleryWorkspace.razor` gets the new layout and controls, and one record replaces seven loosely connected fields.

Decisions and evidence are in [research.md](research.md).

## Technical Context

**Language/Version**: C# 14 on .NET SDK `11.0.101`, targeting `net10.0` (`net10.0-browser` for the Avalonia host); Razor; HTML and CSS; browser JavaScript modules without a build step; Bash and PowerShell 5.1+

**Primary Dependencies**: Existing packages only: `Microsoft.AspNetCore.Components.WebAssembly`, `bunit`, `xunit.v3`, `Microsoft.Playwright` `1.66.1`, `Deque.AxeCore.Playwright` `4.14.0` (newly referenced by `A2Ui.Wasm.E2E.Tests`, already in `Directory.Packages.props`). New files: Inter and JetBrains Mono as WOFF2, SIL OFL 1.1

**Storage**: N/A (static files)

**Testing**: xUnit v3 on Microsoft Testing Platform. Tier 0/1 (`A2Ui.Core.Tests`, `A2Ui.Blazor.Tests`), Tier 2 (`A2Ui.Blazor.E2E.Tests`), Tier 3 (`A2Ui.Wasm.E2E.Tests`, including `Layer=PagesStaticSite`), and `tools/visual-diff`

**Target Platform**: GitHub Pages (no custom response headers), current evergreen browsers; the hosted gallery on ASP.NET Core

**Project Type**: Static site and sample web apps in a .NET library repository (no new project)

**Performance Goals**: Inside Composer, both hosts stay within today's budgets: `_framework` 2,936,012 bytes and total 3,145,728 for Blazor, 7,864,320 for Avalonia, and Brotli 2,240,049 and 5,423,711. They request no new stylesheet or font

**Constraints**: Content security policies unchanged character for character; no script or inline style on the landing page; no external requests; no motion; usable from 320px and at 200% zoom; WCAG 2.2 AA; same output from both assemble scripts; no changes under `src/`; upstream folders read-only; no emoji; no planning IDs in source comments

**Scale/Scope**: 5 pages, 1 Razor component of about 700 lines, 5 stylesheets, 2 assemble scripts, 4 test projects, 79 examples

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principle or standard | Before research | After design | Notes |
| :--- | :---: | :---: | :--- |
| **I. Upstream Protocol Authority** | PASS | PASS | `catalogs/`, `specification/` and `conformance/` are only read. Example data on the landing page comes from `flight-status.json` |
| **II. Renderer-Agnostic Core, AOT and Browser Portability** | PASS | PASS | No change under `src/` |
| **III. Test-First and Cross-Renderer Verification** | PASS | PASS | Tests are changed or added before the code they cover. Blazor UI changes run Tier 2; host and assembly changes run Tier 3, including `Layer=PagesStaticSite`. Tier 0/1 stay free of browser and network |
| **IV. Security, Strict CSP and Input Safety** | PASS | PASS | No `MarkupString`, no inline styles, policies unchanged. Pasted JSON and share links still go through `GalleryPayloadCodec` (64 KiB limit) and `SurfaceManager.TryProcess` |
| **V. Simplicity, YAGNI and Package Train Discipline** | PASS | PASS | No new project, framework, build step or runtime dependency. Reuses the linked-asset item, `SurfaceManager`, the payload codec and the existing JavaScript module. Unused controls, styles and state are removed. No package versions change |
| **VI. Observability and Public API Hygiene** | PASS | PASS | No public API or telemetry change |
| **Human-facing documentation** | PASS | PASS | No emoji; versions come from the build; the changed docs are updated in the same phase as the change |
| **Deterministic real visuals** | PASS | PASS | The four existing captures stay, and none is added |
| **Landing page illustrations** | PASS | PASS | Drawn in the page, data from one example, not presented as screenshots, announced at most once ([contracts/pages.md](contracts/pages.md)) |
| **Source comments** | PASS | PASS | Comments explain behaviour and do not cite planning files or IDs |

All gates pass, so there is nothing to justify under Complexity Tracking.

## Project Structure

### Documentation (this feature)

```text
specs/013-site-redesign/
├── spec.md
├── design-handoff.md            # Copy, colours, sizes and states
├── plan.md                      # This file
├── research.md                  # Decisions and evidence
├── data-model.md                # Workspace state, page values
├── quickstart.md                # How to validate
├── contracts/
│   ├── site-assembly.md         # Both assemble scripts
│   ├── site-styles.md           # Stylesheets and who loads them
│   ├── playground-workbench.md  # Structure, hooks, copy, test changes
│   └── pages.md                 # Landing page and host pages
├── checklists/requirements.md
└── tasks.md                     # Created by /speckit-tasks
```

### Source Code (repository root)

```text
site/
├── index.html                   # Rewritten
├── header.html                  # New: shared header
├── composer-bar.html            # New: bar for the Composer page
├── css/
│   ├── site-shared.css          # New: fonts, colours, header, buttons
│   ├── site.css                 # Rewritten: landing page only
│   ├── host-page.css            # New: hosts opened directly
│   └── composer.css             # New: bar layout and preview frame
├── fonts/                       # New: 4 WOFF2 files, 2 licences
└── images/                      # Unchanged

samples/
├── A2Ui.Blazor.Gallery.Client/
│   ├── A2Ui.Blazor.Gallery.Client.csproj   # Links shared CSS and fonts
│   ├── Components/GalleryWorkspace.razor   # New layout, controls and state
│   └── wwwroot/
│       ├── playground.html                 # Shared CSS, skip link, header marker
│       ├── css/gallery.css                 # Rewritten on shared colours
│       ├── js/gallery-theme.js             # Tab keys, reveal selected row
│       └── js/playground-boot.js           # Skip link address
├── A2Ui.Blazor.Gallery/
│   ├── Components/App.razor                # Loads the shared stylesheet
│   └── README.md
├── A2Ui.Blazor.Composer.Host/              # .csproj, index.html, host.css, host-boot.js
└── A2Ui.Avalonia.Composer.Host/            # .csproj, index.html, host.css, main.js

tools/
├── assemble-pages.sh                       # Header step, Composer bar, fonts, checks
└── assemble-pages.ps1                      # The same

tests/
├── A2Ui.Core.Tests/ArchitectureInvariantTests.cs
├── A2Ui.Blazor.Tests/GalleryWorkspaceTests.cs
├── A2Ui.Blazor.E2E.Tests/Suites/           # CSP and accessibility, render modes
└── A2Ui.Wasm.E2E.Tests/                    # .csproj, GitHubPagesStaticSiteE2eTests.cs

docs/composer-dx.md, NOTICE, CONTRIBUTING.md, CHANGELOG.md, AGENTS.md,
.agents/skills/project-structure/SKILL.md   # Kept true to the changes
```

**Structure Decision**: Extend the existing folders. `site/` becomes the single source of the shared look, and the sample projects link to it. No project or solution entry is added.

## Delivery Order

Each phase ends with the constitution's three gates: verification, fresh-context review and a commit of that phase's files by explicit path.

| Phase | Content | Verification beyond `tools/verify` |
| --- | --- | --- |
| Foundation, with setup | Fonts, `site-shared.css`, header fragment, render step with both version placeholders, self-checks in both scripts, `NOTICE` | `-Wasm`, static-site tests; both scripts give identical output |
| User Story 1 (landing page) | `index.html`, `site.css`, accessibility and width checks, stylesheet test for `site-shared.css` and `site.css` | `-E2E`, `-Wasm`, static-site tests |
| User Story 2 (Playground) | State and layout, controls and tabs, tests, hosted gallery, gallery README | `-E2E`, `-Wasm`, static-site tests, visual diff |
| User Story 3 (Composer) | Bar and frame together, insertion with its error, browser checks | `-Wasm`, static-site tests with Composer |
| User Story 4 (host pages) | Direct-open page, stylesheet loaded on demand | `-Wasm`, static-site tests |
| Polish | Remaining docs, leftovers search, comparison with the canvas | Full [quickstart.md](quickstart.md) |

`-Wasm` is in every phase because each one changes `A2Ui.Wasm.E2E.Tests`, the assemble scripts or a WebAssembly app, and only that option checks `A2Ui.Wasm.slnx`. User Story 1 also needs `-E2E`, because it moves the shared accessibility scan out of `A2Ui.Blazor.E2E.Tests`. The stylesheet test starts in User Story 1, and each later phase adds its own stylesheet, because the old files still contain colours until they are rewritten.

After the foundation the old landing page already shows the new header. The Playground and hosts get their markers and links in User Stories 2 and 4, so the scripts' checks for those pages are added there.

## Risks

| Risk | Handling |
| --- | --- |
| A new Composer version renames the elements the frame uses | A browser check fails (FR-023, frame check). A missing insertion point stops the assembly |
| Linked assets do not reach the hosted gallery through its client project | Not proven yet (research R2, shared files). Its E2E tests fail on a missing file, and User Story 2 starts with this step |
| The shared gallery stylesheet changes the showcase captures | New rules are limited to the workspace, and the visual diff proves it (research R17, showcase captures) |
| The static-site tests are not part of `tools/verify` | Listed per phase above, and run by `pages.yml` on pull requests |

## Complexity Tracking

No violations.
