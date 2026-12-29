# Contract: Automated Documentation Invariants & E2E Checks

**Feature**: `010-human-facing-docs-overhaul` | **Date**: 2026-12-29 | **Spec**: [spec.md](../spec.md) (`FR-003`, `FR-009`, `FR-013`–`FR-016`)

All 4 new `ArchitectureInvariantTests` execute deterministically offline with zero network calls and fail with file/line-specific violation lists.

---

## 1. `ArchitectureInvariantTests.OwnedDocsAndComments_DoNotContainDecorativeEmojis`

- **Location**: `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs`
- **Detection method**: Decode text into `System.Text.Rune` scalars (never `\p{So}` or generic non-ASCII). Flag scalar values matching hex constants (no literal emojis in test code):
  - `0x1F300..0x1FAFF` (pictographs, symbols, extended symbols)
  - `0x1F1E6..0x1F1FF` (regional indicator flags)
  - `0xFE0F` (variation selector-16)
  - `0x20E3` (combining enclosing keycap)
  - Decorative dingbats: `0x2705`, `0x274C`, `0x2728`, `0x26A0`, `0x26A1`, `0x2B50`, `0x2757`, `0x2753`
- **Scope**:
  - Owned human-facing files: `README.md`, `CONTRIBUTING.md`, `CHANGELOG.md`, `TELEMETRY.md`, `AGENTS.md`, `NOTICE`, `docs/**/*.md` (excluding `docs/ideas/`), `src/PackageReadme.md`, `samples/**/README.md`, `site/index.html`, `.specify/memory/constitution.md`, `.github/ISSUE_TEMPLATE/**`, `.github/PULL_REQUEST_TEMPLATE.md`
  - Comments only (via existing `ExtractComments`) in `.cs`, `.razor`, `.js` files under `src/`, `tests/`, `samples/`, `tools/` (skipping `*.g.cs`)
- **Exclusions**: Read-only upstream trees (`specification/`, `catalogs/`, `conformance/`), string literals in source/test fixtures (e.g., `weather-current.json`, `Uax31Validator`, `BuiltInFunctions`), standard technical/typographic Unicode (`—`, `–`, `→`, `↔`, `⇔`, `×`, `·`, `§`, `°`, `∞`, `€£¥¤`, box-drawing `─`), and author diacritics (`Błażejewicz`). `CHANGELOG.md` is scanned in full in Tier 0 because the repository baseline has 0 decorative emojis across all existing entries (only future exempted historical entries would require an explicit delimiter).

## 2. `ArchitectureInvariantTests.LivingDocs_MatchBuildVersionsAndUpstreamUrls`

- **Location**: `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs`
- **Build truth sources**:
  - Lock-step version: `<VersionPrefix>` from `Directory.Build.props` (currently `0.8.0`)
  - Composer preview version: `<VersionPrefix>-<VersionSuffix>` from `src/A2Ui.Composer/A2Ui.Composer.csproj` (currently `0.2.0-preview.1`)
- **Assertions**:
  1. Canonical package-table rows in `README.md` and `docs/getting-started.md` contain the exact live lock-step version for `Blazejewicz.A2Ui.Blazor`, `Blazejewicz.A2Ui.Avalonia`, and `Blazejewicz.A2Ui.AgUi` rows, and the exact live Composer preview version for the Composer bridge row.
  2. No owned living doc contains stale `github.com/google/A2UI` (case-insensitive).
- **Exclusions**: `CHANGELOG.md`, `specs/`, `docs/ideas/`, `specification/`, `catalogs/`, `conformance/` (excluded from stale URL check; prose outside canonical package tables is not regex-scanned for version numbers).

## 3. `ArchitectureInvariantTests.OwnedMarkdownDocs_HaveValidRelativeLinks`

- **Location**: `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs`
- **Scope**: Owned living Markdown docs (`README.md`, `CONTRIBUTING.md`, `TELEMETRY.md`, `AGENTS.md`, `docs/**/*.md` excluding `docs/ideas/`, `src/PackageReadme.md`, `samples/**/README.md`, `.github/ISSUE_TEMPLATE/*.md`, `.github/PULL_REQUEST_TEMPLATE.md`).
- **Exclusions**: `specification/`, `catalogs/`, `conformance/`, `specs/`, `docs/ideas/`, `CHANGELOG.md`.
- **Parsing rules**:
  1. Strip fenced code blocks (` ``` ` and `~~~`) while preserving line numbers.
  2. Scan remaining text so that inline code spans (`` `...` ``) outside a Markdown link are skipped, **while** links whose display text contains backticks (e.g., ``[`README.md`](../../README.md)``) are still parsed and validated.
  3. Ignore targets with URI schemes (`http:`, `https:`, `mailto:`, `tel:`, `data:`) or same-file anchors (`#...`).
  4. Strip `#fragment` and `?query`, URL-unescape path segments if needed, resolve relative to the containing file's directory, and assert `File.Exists(resolved) || Directory.Exists(resolved)`.
  5. Do **not** validate GitHub `#heading` slug existence.

## 4. `ArchitectureInvariantTests.PackageReadme_IsNuGetCommonMarkSafe`

- **Location**: `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs`
- **MSBuild coupling**:
  1. Assert root `Directory.Build.props` does **not** declare `<PackageReadmeFile>` and does **not** pack root `README.md`.
  2. Parse `src/Directory.Build.props` to extract `<PackageReadmeFile>` (must be non-empty, `README.md`) and the `<None Pack="true" ...>` element whose `PackagePath` matches `<PackageReadmeFile>`; resolve its `Include` relative to `src/` (expanding `$(MSBuildThisFileDirectory)`).
- **Content assertions** (against resolved `src/PackageReadme.md`):
  1. Zero ` ```mermaid ` fenced blocks.
  2. After stripping fenced and inline code, zero raw HTML opening tags (matching `<[A-Za-z][A-Za-z0-9-]*(?:\s|>|/)`, excluding Markdown autolinks `<https://...>` / `<http://...>`).
  3. Zero relative Markdown links (every `[...](target)` outside code uses `http://`, `https://`, or `mailto:`).
  4. Every Markdown image (`![...](target)`) starts with `https://raw.githubusercontent.com/peterblazejewicz/blazejewicz.a2ui/`.

## 5. `QuickstartSnippetTests` Extension

- **Locations**:
  - `tests/A2Ui.Blazor.Tests/QuickstartSnippetTests.cs` (`BlazorQuickstartSnippets_MatchReadmeAndGettingStartedExactly`)
  - `tests/A2Ui.Avalonia.Tests/QuickstartSnippetTests.cs` (`AvaloniaQuickstartSnippets_MatchReadmeAndGettingStartedExactly`)
- **Contract**: Extend the doc array from `["README.md", "docs/getting-started.md"]` to `["README.md", "docs/getting-started.md", "src/PackageReadme.md"]`, preserving exact fence extraction (` ```csharp\n `, ` ```razor\n `, ` ```xml\n `).

## 6. `GitHubPagesStaticSiteE2eTests.VerifyLandingPageAsync` Extension

- **Location**: `tests/A2Ui.Wasm.E2E.Tests/Suites/GitHubPagesStaticSiteE2eTests.cs`
- **Contract**: Keep every existing assertion (zero `<script>`/`<style>`/`[style]`, zero placeholders, all relative/GitHub `href`s, all required body tokens, forbidden `dotnet add package Blazejewicz.A2Ui.Core`, zero external requests, zero CSP violations, zero console/page errors; exact meta CSP content is enforced in Tier 0 by `ArchitectureInvariantTests.StaticHtmlPages_EnforceStrictMetaCspWithoutInlineScriptsOrStyles`) and add assertions verifying:
  1. At least 4 `img[src]` elements exist on the landing page (covering the 4 curated `forms` PNGs).
  2. Every `img[src]` uses a relative same-origin `./images/...` path, resolves over HTTP 200 via `context.APIRequest.GetAsync`, and reports `complete === true && naturalWidth > 0` in the rendered page.
