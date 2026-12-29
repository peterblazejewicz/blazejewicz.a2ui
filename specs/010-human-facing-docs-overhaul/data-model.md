# Data Model: Human-Facing Documentation Overhaul

**Feature**: `010-human-facing-docs-overhaul` | **Date**: 2026-12-29 | **Spec**: [spec.md](spec.md)

This feature modifies documentation, MSBuild packaging metadata, curated image assets, static-site assembly scripts, a visual-framing CLI subcommand, and automated verification tests. The entities below capture the authoritative file/schema contracts and their relationships.

---

## Entities

### 1. `ConsumerFrontDoorDoc` (`README.md`)

- **Path**: `README.md` (repository root)
- **Audience**: First-time .NET package consumers on GitHub
- **Constraints**:
  - Line count `<= 140` lines
  - Zero decorative emojis (`FR-013`)
  - Contains: plain-language purpose, GitHub-only badges (CI, Live Showcase, `.NET 10`, Apache-2.0), curated showcase screenshots (`site/images/...`), live demo links, Highlights, Overview/Author/Credits, consumer-only Installation (`0.8.0` lock-step train from `Directory.Build.props`, `0.2.0-preview.1` Composer preview from `src/A2Ui.Composer/A2Ui.Composer.csproj`; zero `git clone` or contributor build-script dumps), compile-checked Quick Start + Example Output, Documentation index, Feedback/Contributing links, and License
  - Contains all 4 verbatim `GalleryHostCodeSamples` fenced blocks (` ```csharp `, ` ```razor `, ` ```xml `)
  - Zero stale `github.com/google/A2UI` URLs (`FR-014`)
  - All relative Markdown links resolve to existing files or directories (`FR-015`)
  - **NOT** packed into `.nupkg` archives (`FR-002`)

### 2. `NuGetPackageReadme` (`src/PackageReadme.md`)

- **Source Path**: `src/PackageReadme.md`
- **Archive Path in `.nupkg`**: `README.md` (packed into all 8 `src/` library packages via `src/Directory.Build.props`)
- **Audience**: Package consumers browsing NuGet.org
- **Constraints**:
  - Concise (~60–80 lines), version-agnostic (no hard-coded release version that drifts)
  - Owned exclusively by `src/Directory.Build.props` (`<PackageReadmeFile>README.md</PackageReadmeFile>` + `<None Include="$(MSBuildThisFileDirectory)PackageReadme.md" Pack="true" PackagePath="README.md" Visible="false" />`); root `Directory.Build.props` must omit both
  - Contains all 4 verbatim `GalleryHostCodeSamples` fenced blocks
  - NuGet.org CommonMark-safe: zero Mermaid fences, zero raw HTML tags outside code, zero relative links or relative images, any Markdown image uses `https://raw.githubusercontent.com/peterblazejewicz/blazejewicz.a2ui/`
  - Zero decorative emojis

### 3. `CuratedShowcaseImage` (`site/images/*.png`)

| Output Filename | Source `ThemeShowcaseMatrix` Key | Renderer | Preset / Mode | Size Limit |
| :--- | :--- | :--- | :--- | :--- |
| `site/images/blazor-fluent2-light-forms.png` | `blazor-web-fluent2-light-forms` | Blazor | Fluent 2 / Light | `<= 150 KiB` |
| `site/images/avalonia-fluent2-light-forms.png` | `avalonia-fluent2-fluent2-light-forms` | Avalonia | Fluent 2 / Light | `<= 150 KiB` |
| `site/images/blazor-composer-dark-forms.png` | `blazor-web-composer-dark-forms` | Blazor | Composer / Dark | `<= 150 KiB` |
| `site/images/avalonia-composer-dark-forms.png` | `avalonia-fluent2-composer-dark-forms` | Avalonia | Composer / Dark | `<= 150 KiB` |

- **Relationships**:
  - Copied into `_site/images/` by both `tools/assemble-pages.ps1` and `tools/assemble-pages.sh`
  - Embedded via `./images/<name>` in `site/index.html` (same-origin, strict CSP `img-src 'self' data:`)
  - Referenced via `site/images/<name>` in `README.md`
  - Referenced via `../site/images/<name>` in `docs/theming.md`

### 4. `PngFramingRequest` & `PngFramingResult` (`tools/A2Ui.VisualDiff`)

- **`PngFramingRequest`**:
  - `InputPath` (`string`, required, existing PNG file)
  - `OutputPath` (`string`, required, parent directory created automatically)
  - `Padding` (`int`, optional, default `24`, must be `>= 0`)
  - `MaxWidth` (`int`, optional, default `0` = no resize; if `> 0`, downscale proportionally when wider)
  - `MaxBytes` (`long`, optional, default `153600` = `150 KiB`, must be `> 0`)
  - `Tolerance` (`int`, optional, default `2`, range `0..255`, per-channel RGBA delta threshold vs. corner `(0, 0)`)
- **`PngFramingResult`**:
  - `TrimX`, `TrimY`, `TrimWidth`, `TrimHeight` (`int`, clamped to full image if entire frame is uniform)
  - `OutputWidth`, `OutputHeight` (`int`)
  - `ByteSize` (`long`)
  - Exit code: `0` (success and `ByteSize <= MaxBytes`), `1` (output written/measured but `ByteSize > MaxBytes`), `2` (usage, missing input, or decode error)

### 5. `ContributorAndReferenceArtifact`

| Path | Role | Key Validation / Constraints |
| :--- | :--- | :--- |
| `CONTRIBUTING.md` | Contributor & reproducibility guide | Registered in `A2Ui.slnx` `/Solution Items/`; SDK `11.0.101`, explicit shells (`pwsh`, Windows PowerShell 5.1+, Bash), optional `wasm-tools-net10`/Node `24`, `tools/verify.{ps1,sh}` first, 6-line repo map deferring inventories to `.slnx`, **9-row paired `tools/` script index** (+ separate `.githooks/pre-commit` note), relocated `docs/theming.md` §1a QA/visual-diff content, screenshot regeneration recipe |
| `docs/architecture.md` | Architecture & catalog reference | Mermaid protocol-to-renderer pipeline, threading/lifecycle guarantees, 18 Basic Catalog `v1` components table, 14 default + 12 opt-in extended functions tables |
| `NOTICE` | Apache-2.0 §4(d) attribution | Copyright `2026 Piotr Błażejewicz` + upstream A2UI credits; root `LICENSE` remains verbatim |
| `.github/ISSUE_TEMPLATE/bug_report.md` | Bug report template | Minimal, zero decorative emojis |
| `.github/ISSUE_TEMPLATE/feature_request.md` | Feature request template | Minimal, zero decorative emojis |
| `.github/ISSUE_TEMPLATE/config.yml` | Issue chooser config | Minimal, zero decorative emojis |
| `.github/PULL_REQUEST_TEMPLATE.md` | PR checklist template | Minimal, zero decorative emojis |
| `.gitignore` | Ignore rules | Adds `/docs/ideas/` |
| `AGENTS.md` | Agent source of truth | §3 synchronized with newly created files |
| `docs/getting-started.md` | Onboarding tutorial | Differentiated from `README.md`; Blazor CSS `<link>`, interactive `@rendermode`, Avalonia host theme, `DataContext`, `UserAction`/`DataModel`, `pack -Local` output, AG-UI streaming; 4 verbatim `GalleryHostCodeSamples` fences |
| `docs/theming.md` | Consumer theming guide | QA internals moved to `CONTRIBUTING.md`; retains `Intentional Cross-Renderer Differences`; links `../site/images/...`; explicit shell prefixes; passes `DesignTokenTests` |
| `docs/custom-catalogs.md` | Custom catalog guide | §6 reframed for external consumers first |
| `docs/composer-dx.md` | Composer DX guide | Top 3-path routing note (*Try live*, *Run locally in this repo*, *Embed your own host*); consistent shell prefixes |
| `TELEMETRY.md` | Observability reference | OpenTelemetry quickstart (`A2UiTelemetry`, `AgUiTelemetry`, `A2UiAgUiTelemetry`, `A2UiAvaloniaTelemetry`, `A2UiBlazorTelemetry`); library vs. sample logger split; `GalleryDataLoaderLog` EventId `1` only (`SpecsDirectoryEmpty`) |
| `samples/A2Ui.Avalonia.Gallery/README.md` | Sample guide | Refreshed for `0.8.0` (`GalleryCorpusLoader`, filename title, JSON arrays, themes, custom catalog, Kitchen Sink, search, 4 inspector tabs) |
| `samples/A2Ui.Blazor.Gallery/README.md` | Sample guide | Refreshed for `0.8.0` (`--export-examples`, `/playground/`, workbench tabs/toggles) |
| `samples/A2Ui.Avalonia.Shell/README.md` | Sample guide | Links `https://github.com/a2ui-project/a2ui` and lists Python + `uv` prerequisites |
| `samples/A2Ui.CustomCatalog.Sample/README.md` | Pointer README | 5–8 lines (purpose, run command, link to `docs/custom-catalogs.md`) |
| `samples/A2Ui.Blazor.Composer.Host/README.md` | Pointer README | 5–8 lines (purpose, publish command, link to `docs/composer-dx.md`) |
| `samples/A2Ui.Avalonia.Composer.Host/README.md` | Pointer README | 5–8 lines (purpose, publish command, link to `docs/composer-dx.md`) |

### 6. `DocumentationInvariantRule`

Enforced offline across:
- `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs`:
  - `OwnedDocsAndComments_DoNotContainDecorativeEmojis`
  - `LivingDocs_MatchBuildVersionsAndUpstreamUrls`
  - `OwnedMarkdownDocs_HaveValidRelativeLinks`
  - `PackageReadme_IsNuGetCommonMarkSafe`
- `tests/A2Ui.Blazor.Tests/QuickstartSnippetTests.cs` & `tests/A2Ui.Avalonia.Tests/QuickstartSnippetTests.cs` (extended to `src/PackageReadme.md`)
- `tests/A2Ui.Wasm.E2E.Tests/Suites/GitHubPagesStaticSiteE2eTests.cs` (extended with `img[src]` HTTP 200 and `naturalWidth > 0`)

---

## Relationships Diagram

```mermaid
flowchart LR
    Props["Directory.Build.props (0.8.0)"] -->|"version truth"| Invariants["ArchitectureInvariantTests"]
    ComposerProj["A2Ui.Composer.csproj (0.2.0-preview.1)"] -->|"version truth"| Invariants
    SrcProps["src/Directory.Build.props"] -->|"packs README.md"| PkgReadme["src/PackageReadme.md"]
    SrcProps -->|"MSBuild source path"| Invariants
    Snippets["GalleryHostCodeSamples.cs"] -->|"verbatim 4 blocks"| Quickstart["QuickstartSnippetTests"]
    Quickstart --> Readme["README.md"]
    Quickstart --> GettingStarted["docs/getting-started.md"]
    Quickstart --> PkgReadme
    Showcase["ThemeShowcaseMatrix (forms)"] -->|"raw PNGs"| Framer["A2Ui.VisualDiff frame"]
    Framer -->|"4 framed PNGs <= 150 KiB"| SiteImages["site/images/*.png"]
    SiteImages -->|"assemble-pages.{ps1,sh}"| StaticSite["_site/images/*.png"]
    SiteImages --> Readme
    SiteImages --> Theming["docs/theming.md"]
    StaticSite --> PagesE2E["GitHubPagesStaticSiteE2eTests"]
```
