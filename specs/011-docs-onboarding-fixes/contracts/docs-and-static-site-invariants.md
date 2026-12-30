# Contract: Documentation Hygiene, Static Landing Page, and Pack Scripts

**Feature**: `011-docs-onboarding-fixes` | **Date**: 2026-12-30

## 1. `README.md`

- **Line count**: `<= 140` lines (enforced by new Tier 0 test `Readme_DoesNotExceedMaximumLineCount` in `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs`).
- **Section order**:
  1. Title + badges
  2. Opening: plain-language purpose, A2UI open data-not-code protocol, `"independent .NET implementation"`, pre-1.0 status, not yet on nuget.org (link to `docs/getting-started.md`)
  3. Two demo links: Playground and Composer (with one-line explanation of Composer)
  4. One light-theme screenshot pair (`blazor-fluent2-light-forms.png`, `avalonia-fluent2-light-forms.png`) captioned as the same A2UI JSON rendered by Blazor and Avalonia
  5. Brief "why this project" statement (one core, two native renderers, matching look; no exclusivity claim)
  6. Benefit-first highlights (proof second)
  7. Install table: repeat not-yet-on-nuget.org, `Version` column (no `lock-step:a2ui`), live versions `0.8.0` and `0.2.0-preview.1`
  8. Quick start: synchronized Blazor & Avalonia snippets + Avalonia prerequisites (`Microsoft.Extensions.DependencyInjection`, `MyApp` namespace, Avalonia `12.2.2` minimum, host theme)
  9. Inline one-line definitions of `surface`, `catalog`, and `data model`
  10. Documentation list grouped under **Use**, **Extend**, and **Contribute** (no `AGENTS.md` link; `CONTRIBUTING.md` summary reflects extracted `docs/visual-qa.md`)
  11. Feedback / Contributing / Credits / License

## 2. `src/PackageReadme.md`

- Install table 4th column renamed from `Train` to `Status` with values `Pre-1.0` / `Preview` (version-agnostic, no `lock-step:a2ui`).
- Continues to pass `ArchitectureInvariantTests.PackageReadme_IsNuGetCommonMarkSafe`: zero Mermaid fences, zero raw HTML/comments, absolute `https://` / `http://` / `mailto:` links only, and `https://raw.githubusercontent.com/peterblazejewicz/blazejewicz.a2ui/` image URLs only.
- Synchronized quickstart snippets match `GalleryHostCodeSamples` verbatim.

## 3. `site/index.html`

- Plain-language opening reusing README framing; removes `"trimmed"`, `"same-origin"`, `"Chrome Local Network Access prompts"`, and `Base URL: <code>{{SITE_BASE_URL}}</code>`.
- Keeps **exact** meta CSP:
  `default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:`
- Keeps all required anchors verified by `GitHubPagesStaticSiteE2eTests.VerifyLandingPageAsync`:
  - Bare `./composer/` anchor (must stay present when rewriting the lead!)
  - `./playground/`, `./blazor-composer/`, `./avalonia-composer/`, `./catalogs/basic/v1/catalog.json`
  - 4 `./composer/?renderer={{SITE_BASE_URL_ENCODED}}...` deep links
  - 4 `https://github.com/peterblazejewicz/blazejewicz.a2ui/blob/main/docs/...` links
- Keeps all 4 `./images/*.png` elements (`site/images/` retains all 4 committed PNGs).
- Local-feed install section uses two-source `nuget.config` and `dotnet add package <id> --version {{VERSION}}-local.` **without** `--source`, while retaining all 11 tokens required by `VerifyLandingPageAsync`:
  `expectedVersion` (`0.8.0`), `"0.2.0-preview.1"`, `"tools/pack.sh --local"`, `"tools/pack.ps1 -Local"`, `"dotnet pack -o ./artifacts/local-feed"`, `"dotnet add package Blazejewicz.A2Ui.Blazor --version 0.8.0-local."`, `"dotnet add package Blazejewicz.A2Ui.Avalonia --version 0.8.0-local."`, `"Core included transitively"`, `"canvas"`, `"ARIA"`, `"WCAG 2.2 AA"`; and must **not** contain `"dotnet add package Blazejewicz.A2Ui.Core"`.
- Truthfully calls the quick-start snippets `"compile-checked"` once compiled fixture tests are in place.

## 4. `tools/pack.ps1` and `tools/pack.sh`

- **stderr (human guidance)**: print `nuget.config` snippet (both `nuget.org` and `"$outDir"` / `"$OUT"`) and `dotnet add package <id> --version <version>` **without** `--source`.
- **stdout (machine-readable)**: unchanged (`<id> <version>` per line).

## 5. `CONTRIBUTING.md`, `docs/visual-qa.md`, and Cross-References

- `CONTRIBUTING.md` retains human contributor onboarding: prerequisites (`.NET 11.0.101` SDK + `.NET 10` runtime + ASP.NET Core 10 runtime), `tools/verify.{ps1,sh}`, human vs. `AGENTS.md` agent rules separation, repository map including `specs/`, `.specify/`, `.agents/`, "Your first change" (with `dotnet run --project samples/A2Ui.Blazor.Gallery/A2Ui.Blazor.Gallery.csproj`, `dotnet test tests/A2Ui.Blazor.Tests -- --filter-query "/*/*/BlazorControlCompositionTests/*"`, `--filter` warning, and changelog expectations), "Where things live" component path table, `"Failed! - Total: 0"` note, Test Tiers 0–3 glossary, and `tools/` index.
- `docs/visual-qa.md` receives extracted `CONTRIBUTING.md` §§5–6 (visual QA, unused-token allowlists, behavioral parity, `ThemeShowcaseMatrix`, Skia visual tests, `visual-diff.{ps1,sh}`, screenshot regeneration).
- Cross-references updated in `CONTRIBUTING.md`, `docs/theming.md` (line 41), `README.md` (line 109), and `AGENTS.md` §3 (`docs/visual-qa.md`).
- Zero decorative emojis, zero stale `github.com/google/A2UI` URLs, zero broken relative links (`ArchitectureInvariantTests`).
