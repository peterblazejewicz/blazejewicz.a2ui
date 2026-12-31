# A2UI agent source of truth (AGENTS.md)

This document is the authoritative guide for AI assistants and contributors working within the `Blazejewicz.A2Ui` repository. It outlines architecture, repository structure, and .NET engineering standards.

## 1. What is A2UI?

A2UI (Agent-to-User Interface) is an open, declarative, streaming-first protocol that allows Large Language Models (LLMs) and autonomous agents to generate and update user interfaces.

Key capabilities:

* Streaming UI: Progressive rendering of components and values to minimize perceived latency.
* Two-way data binding: Synchronization between client data models and agent payloads via RFC 6901 JSON Pointers.
* Local function evaluation: Client-side evaluation of registered functions and validation rules.
* Remote procedure calls: Bidirectional agent-to-renderer and renderer-to-agent function invocation.

## 2. Protocol versioning and authority

The repository supports three versions of the A2UI protocol:

* `v0.9`: Baseline JSON specification with single-operation envelopes, `path`/`call` binding objects, `AccessibilityAttributes`, and `Checkable` validation rules.
* `v0.9.1`: Refines `v0.9` by standardizing the `application/a2ui+json` MIME type, relaxing `surfaceId` lifetime uniqueness so surfaces can be recreated after deletion, and removing `List.listStyle` from the Basic Catalog.
* `v1.0` (`"version": "1.0"` on the wire): Typed `AgentToRendererMessage` / `RendererToAgentMessage` envelopes, `@path` / `@call` / `@index` string expressions, `ObjectValue` dictionaries, bidirectional RPC (`CallAgentFunction`, `CallRendererFunction`), and UAX 31 identifier validation.

Authority rule:
* Base implementation logic on formal schemas and catalogs in `specification/v0_9_1/`, `specification/v1_0/`, and `catalogs/basic/v1/`.
* Files under `specification/`, `catalogs/basic/v1/`, `conformance/core/`, `conformance/e2e/`, and `conformance/adapter/markdown_subset.yaml` are read-only upstream references and must not be modified directly (except the local pointer `README.md` files at the top of `specification/`, `catalogs/`, and `conformance/`).
* The `Blazejewicz.A2Ui.Core` engine handles version scoping via `IVersionAdapter`, normalizing messages into unified surface state.

## 3. Codebase and repository structure

The repository is structured around the .NET 11 SDK (`11.0.101` via `global.json`, outputting `net10.0` LTS) with native Avalonia desktop and ASP.NET Core Blazor web renderers:

* `src/`: Library packages (all 8 declare `<IsAotCompatible>true</IsAotCompatible>` and `<SupportedPlatform Include="browser" />`).
  * `lock-step:a2ui` train (5 packages, `<LockStepTrain>a2ui</LockStepTrain>`):
    * `A2Ui.Core/` (`Blazejewicz.A2Ui.Core`): Core protocol DTOs, version adapters, `SurfaceManager`, RFC 6901 `DataModel`, `DynamicValue` evaluation, 14 Basic Catalog `v1` functions by default (13 registered in `FunctionRegistry.CreateDefault()` + `formatString` in `ExpressionParser`, plus 12 opt-in helpers via `FunctionRegistryExtensions.RegisterExtendedHelpers(FunctionRegistryBuilder)`), `RpcHandler`, validation engines (`CompositionValidator`, `Uax31Validator`, `RegexSubset`), and shared renderer-agnostic engine (`Blazejewicz.A2Ui.Core.Rendering`: `IUiDispatcher`, `IUrlLauncher`, `CatalogRegistry<TEntry>`, `SurfaceEvaluationSession`, `SurfaceRpcCache`, `CheckEvaluator`, `ActionDispatcher`, `AccessibilityProjection`, `MediaUrlPolicy`, `IconResolver`, `InputValueCodec`, `DataModelChangedEventArgs`) (`net10.0`).
    * `AgUi.Protocol/` (`Blazejewicz.AgUi.Protocol`): Streaming SSE parser (`SseEventParser`) and tool-call accumulator (`ToolCallArgsAccumulator`) built on `AGUI.Abstractions` (`1.0.1`) (`net10.0`).
    * `A2Ui.AgUi/` (`Blazejewicz.A2Ui.AgUi`): Framework-agnostic AG-UI event bridge (`AgentEventBridge`, `AgentEventBridgeOptions`, `AddA2UiAgUi`) parameterized by `IUiDispatcher` (`net10.0`).
    * `A2Ui.Avalonia/` (`Blazejewicz.A2Ui.Avalonia`): Native Avalonia `12.2.2` renderer over `A2Ui.Core.Rendering` with 18 Basic Catalog controls (`CatalogRegistry`, `Controls/A2UiSurface.cs`, `AvaloniaUiDispatcher`, `AvaloniaUrlLauncher`), compiled `A2UiDefaultStyles`, platform-safe `IA2UiImageLoader` (`HttpA2UiImageLoader`), render-time version scoping, media URL security filtering, and `AutomationId` node markers (`net10.0`; no `AgUi.Protocol` dependency).
    * `A2Ui.Blazor/` (`Blazejewicz.A2Ui.Blazor`): ASP.NET Core Blazor (Server, WebAssembly, Auto, Static SSR) and Blazor Hybrid (MAUI, WPF, WinForms) Razor Class Library (`Microsoft.NET.Sdk.Razor`, `net10.0`) over `A2Ui.Core.Rendering` with 18 Basic Catalog `v1` controls, pure-C# `MarkdownSubsetRenderer` (zero `MarkupString`), standalone CSP-safe ES module (`wwwroot/js/a2ui-interop.js` for `<dialog>`, `openUrl`, and CSSOM `data-a2ui-weight`), opt-in `@layer a2ui.base, a2ui.composer;` stylesheet, and scoped `AddA2UiBlazor()` DI (no `AgUi.Protocol` dependency).
  * Preview A2UI Composer bridge packages (3 packages, `0.2.0-preview.1`, outside `lock-step:a2ui`):
    * `A2Ui.Composer/` (`Blazejewicz.A2Ui.Composer`): Iframe bridge contract, `ComposerBridgeSession`, `A2UiComposerOptions`, and origin-checked JS transport (`Js/a2ui-composer-bridge.js`) (`net10.0`).
    * `A2Ui.Composer.Blazor/` (`Blazejewicz.A2Ui.Composer.Blazor`): Blazor `IJSRuntime` transport and `<A2UiComposerHost>` component (`net10.0`).
    * `A2Ui.Composer.Avalonia/` (`Blazejewicz.A2Ui.Composer.Avalonia`): Avalonia WASM `[JSImport]` transport and `A2UiComposerHost` view (`net10.0`).
* `tests/`: Automated test projects and shared non-test libraries (see `A2Ui.slnx` and `A2Ui.Wasm.slnx` for live inventories and counts).
  * `A2Ui.Core.Tests/`: Unit tests and telemetry scenario tests for core functionality (`net10.0`).
  * `AgUi.Protocol.Tests/`: Unit tests for AG-UI streaming and accumulator logic (`net10.0`).
  * `A2Ui.AgUi.Tests/`: Unit, lifecycle, and telemetry tests for `AgentEventBridge` using a deterministic fake `IUiDispatcher` (`net10.0`).
  * `A2Ui.Avalonia.Tests/`: Headless Avalonia UI tests and specification integration suites (`net10.0`).
  * `A2Ui.Avalonia.VisualTests/`: Isolated real-Skia headless Avalonia visual tests, Theme Showcase capture hooks, and `A2Ui.VisualDiff` unit tests (`net10.0`, `[Trait("Category", "Visual")]`).
  * `A2Ui.Blazor.Tests/`: bUnit component, security, DI, reactivity, telemetry, and shared contract tests (`net10.0`).
  * `A2Ui.Composer.Tests/`: Unit, bUnit, and headless Avalonia tests for the Composer bridge packages (`net10.0`).
  * `A2Ui.Blazor.E2E.Tests/`: Tier 2 real-browser Playwright + AxeCore E2E tests (`net10.0`, `[Trait("Category", "E2E")]`).
  * `A2Ui.Wasm.E2E.Tests/`: Multi-origin Playwright E2E tests for trimmed standalone WASM Composer hosts and assembled GitHub Pages static-site smoke checks (`Layer=PagesStaticSite`) (`net10.0`, in `A2Ui.Wasm.slnx`, `[Trait("Category", "E2E")]`).
  * `A2Ui.Renderer.ContractTests/`: Shared non-test library (`IsTestProject=false`) holding cross-renderer contract and upstream E2E test suites (`net10.0`).
  * `A2Ui.TestHelpers/`: Shared non-test library (`IsTestProject=false`) providing `TestLoggerProvider` and `TestActivityListener` capture utilities (`net10.0`).
* `samples/`: Desktop and web sample applications.
  * `A2Ui.Gallery.Shared/`: Non-packable shared corpus loader, `#payload=` codec, in-process telemetry collector, Kitchen Sink, and quickstart snippets (`net10.0`, in `A2Ui.slnx`).
  * `A2Ui.Avalonia.Gallery/`: Offline specification replay gallery with 79 examples across `v0.9`, `v0.9.1`, and `v1.0` (`net10.0`).
  * `A2Ui.Avalonia.Shell/`: Connected desktop client communicating with A2A agents over JSON-RPC via `A2A.V0_3` (`1.0.0-preview4`) (`net10.0`).
  * `A2Ui.Blazor.Gallery/` & `A2Ui.Blazor.Gallery.Client/`: Blazor Web App gallery sample supporting `/server` (`InteractiveServer`), `/wasm` (`InteractiveWebAssembly`), `/auto` (`InteractiveAuto`), and `/wasm-stream` over the 79 golden examples with strict CSP headers (`net10.0`).
  * `A2Ui.CustomCatalog.Sample/`, `A2Ui.CustomCatalog.Sample.Avalonia/`, & `A2Ui.CustomCatalog.Sample.Blazor/`: Non-packable (`<IsPackable>false</IsPackable>`), zero-`InternalsVisibleTo` 2-component custom `@catalogId` dogfood sample (`MetricCard`, `RatingBar`) split by renderer boundary (`net10.0`, in `A2Ui.slnx` and `A2Ui.Wasm.slnx`).
  * `A2Ui.Blazor.Composer.Host/`: Standalone static Blazor WebAssembly host for A2UI Composer (`net10.0`, in `A2Ui.Wasm.slnx`).
  * `A2Ui.Avalonia.Composer.Host/`: Standalone static Avalonia WebAssembly host for A2UI Composer (`net10.0-browser`, in `A2Ui.Wasm.slnx`; requires `wasm-tools-net10`).
* `A2Ui.slnx` / `A2Ui.Wasm.slnx`: Authoritative plain-XML project inventories and counts for the main solution and the isolated WASM host/E2E solution.
* `tools/A2Ui.TokenGen/`: Zero-dependency pure-.NET DTCG `2025.10` token generator (`--check`, `--watch`, `--root`).
* `tools/A2Ui.VisualDiff/` & `tools/visual-diff.{ps1,sh}`: Pure `.NET` SkiaSharp PNG pixel-diff CLI, self-contained HTML report generator, and warm-worktree cached before/after visual diff wrapper scripts (`.visual-cache/`).
* `tools/pack.sh` & `tools/pack.ps1`: Lockstep NuGet packaging scripts for the `lock-step:a2ui` train supporting committed (`<VersionPrefix>-dev.<count>.g<sha7>`) and local inner-loop (`--local` / `-Local`, `<VersionPrefix>-local.<count>.g<sha7>.<ms>`) pack modes.
* `tools/verify.ps1` & `tools/verify.sh`: Single-command verification gates running format verification, Release build, and Tier 0/1 tests (with optional `-E2E`/`--e2e`, `-Visual`/`--visual`, and `-Wasm`/`--wasm` flags).
* `tools/composer-dev.mjs`, `tools/assemble-pages.{ps1,sh}`, `tools/verify-real-composer.mjs`, & `tools/verify-behavioral-parity.mjs`: Local single-origin A2UI Composer dev proxy, static GitHub Pages showcase assembler, and Layer 4 Composer/behavioral parity runners.
* `tokens/`: Canonical W3C DTCG `2025.10` semantic design tokens (`fluent2.tokens.json`, `composer.tokens.json`).
* `site/`: Static GitHub Pages showcase: landing page (`site/index.html`), shared header and Composer site bar inserted at assembly (`site/header.html`, `site/composer-bar.html`), stylesheets (`site/css/`, with fonts, colours, and header in `site-shared.css`), self-hosted fonts (`site/fonts/`), the tab icon (`site/favicon.svg`), and captures (`site/images/`).
* `.github/`: CI/Pages workflows plus zero-emoji issue and PR templates (`.github/ISSUE_TEMPLATE/`, `.github/PULL_REQUEST_TEMPLATE.md`).
* `.githooks/pre-commit`: Opt-in staged-copy check blocking commits when a staged build input also has unstaged working-tree edits (enable per clone via `git config core.hooksPath .githooks`).
* `README.md`, `CONTRIBUTING.md`, `NOTICE`, `src/PackageReadme.md`, `CHANGELOG.md`, `TELEMETRY.md`, `docs/`: Consumer front door, contributor guide, Apache-2.0 attribution, shared NuGet README, changelog, observability reference, and guides (`docs/getting-started.md`, `docs/architecture.md`, `docs/theming.md`, `docs/composer-dx.md`, `docs/custom-catalogs.md`, `docs/visual-qa.md`).
* `specification/`: Versioned upstream protocol schemas, catalogs, and documentation (`v0_9/`, `v0_9_1/`, `v1_0/`).
* `catalogs/basic/v1/`: v1.0 Basic Catalog specification and golden example payloads.
* `conformance/`: Upstream conformance schema and test suites (`core/`, `e2e/`, `adapter/markdown_subset.yaml`).
* `.specify/`: SpecKit (`v1.5.0`) configuration, project constitution (`.specify/memory/constitution.md`), agent-executed hooks (`.specify/extensions.yml`), template overrides (`.specify/templates/overrides/`), and bug triage reports (`.specify/bugs/`).
* `specs/`: Per-feature Spec-Driven Development artifacts (`spec.md`, `plan.md`, `research.md`, `data-model.md`, `contracts/`, `quickstart.md`, `tasks.md`).
* `.agents/skills/`: Project-scoped agent skills (`build-and-test`, `project-structure`, `review-spec`, `sync-upstream-specs`, and `spec-fact-check`).
* `.claude/skills/`: SpecKit-generated `speckit-*` workflow skills, plus thin wrappers that point to each skill in `.agents/skills/` (edit the `.agents/skills/` copy).

## 4. Engineering standards and tooling

All projects in this repository build on the .NET 11 SDK (`11.0.101` via `global.json`) and target .NET 10 LTS exclusively:

* Solution format: Microsoft Solution File (`A2Ui.slnx` and `A2Ui.Wasm.slnx`).
* Target frameworks: Defer live project counts and inventories to `A2Ui.slnx` and `A2Ui.Wasm.slnx`. Projects in `A2Ui.slnx` target .NET 10 (`net10.0`) exclusively using C# 14 language version (built and tested with the .NET 11.0.101 SDK; no `.NET 11`-only runtime APIs). `A2Ui.Wasm.slnx` isolates the standalone WASM Composer host projects (`A2Ui.Blazor.Composer.Host` on `net10.0`, `A2Ui.Avalonia.Composer.Host` on `net10.0-browser`, requiring `wasm-tools-net10`) and `A2Ui.Wasm.E2E.Tests` (`net10.0`) alongside their referenced `src/` libraries.
* Central Package Management (CPM): Dependencies and package versions are managed centrally in `Directory.Packages.props`. Do not declare package versions in individual `.csproj` files.
* Build and packaging settings: Shared build configuration in `Directory.Build.props` enforces `Nullable` reference types, `TreatWarningsAsErrors=true` and `EnforceCodeStyleInBuild=true` on `Release` and `CI` (`ContinuousIntegrationBuild=true`) builds (keeping warnings visible in local `Debug` inner loops without aborting `dotnet watch` or Hot Reload), and lockstep `0.x` versioning (`VersionPrefix` + `VersionSuffix`). `src/Directory.Build.props` enables `GenerateDocumentationFile=true` on all 8 packable `src/` libraries (while `Directory.Build.targets` suppresses Roslyn's `EnableGenerateDocumentationFile` meta-diagnostic on non-packable projects), and `Directory.Build.targets` applies `lock-step:<train>` tagging and exact `[version]` intra-repository `<ProjectReference>` pinning in generated `.nuspec` files only when `<LockStepTrain>` is set (`a2ui`); preview Composer packages omit `<LockStepTrain>`.
* Testing platform: Tests run on the Microsoft Testing Platform (MTP) with xUnit v3.
* Static analysis: Managed by Roslyn analyzers (`Microsoft.CodeAnalysis.NetAnalyzers` and `Roslynator.Analyzers`).

Canonical verification commands (wrapped by `tools/verify.ps1` and `tools/verify.sh`, with optional `-E2E`/`--e2e`, `-Visual`/`--visual`, and `-Wasm`/`--wasm` flags):

```bash
dotnet format A2Ui.slnx --verify-no-changes
dotnet build A2Ui.slnx --configuration Release
# Tier 0 + Tier 1 (browser-free, excludes Category=E2E and Category=Visual)
dotnet test A2Ui.slnx --configuration Release --no-build -- --filter-not-trait Category=E2E --filter-not-trait Category=Visual --ignore-exit-code 8
# Tier 2 (Avalonia Skia visual tests)
dotnet test tests/A2Ui.Avalonia.VisualTests/A2Ui.Avalonia.VisualTests.csproj --configuration Release --no-build -- --filter-trait Category=Visual
# Tier 2 (real-browser Playwright E2E; install Chromium once)
pwsh tests/A2Ui.Blazor.E2E.Tests/bin/Release/net10.0/playwright.ps1 install chromium
dotnet test tests/A2Ui.Blazor.E2E.Tests/A2Ui.Blazor.E2E.Tests.csproj --configuration Release --no-build -- --filter-trait Category=E2E
# Cached same-OS before/after visual diff (pure .NET SkiaSharp, self-contained HTML report)
pwsh tools/visual-diff.ps1 -Base HEAD -Renderer all -FailOnDiff
bash tools/visual-diff.sh --base HEAD --renderer all --fail-on-diff
# Standalone WASM Composer hosts and Playwright E2E (requires `dotnet workload install wasm-tools-net10`)
dotnet format A2Ui.Wasm.slnx --verify-no-changes
dotnet publish samples/A2Ui.Blazor.Composer.Host/A2Ui.Blazor.Composer.Host.csproj --configuration Release
dotnet publish samples/A2Ui.Avalonia.Composer.Host/A2Ui.Avalonia.Composer.Host.csproj --configuration Release
dotnet build tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj --configuration Release
pwsh tests/A2Ui.Wasm.E2E.Tests/bin/Release/net10.0/playwright.ps1 install chromium
dotnet test tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj --configuration Release --no-build -- --filter-trait Category=E2E --filter-not-trait Layer=PagesStaticSite
```

To run individual sample applications:

```bash
dotnet run --project samples/A2Ui.Avalonia.Gallery/A2Ui.Avalonia.Gallery.csproj --configuration Release
dotnet run --project samples/A2Ui.Avalonia.Shell/A2Ui.Avalonia.Shell.csproj --configuration Release
dotnet run --project samples/A2Ui.Blazor.Gallery/A2Ui.Blazor.Gallery.csproj --configuration Release
```

## 5. Core guidelines for agents

* Prioritize authoritative specifications: Base protocol models and renderer behaviors on the formal schemas and examples under `specification/` and `catalogs/basic/v1/`.
* Maintain agent-agnostic documentation: Write instructions, documentation, and skill recipes in a vendor-neutral manner under `.agents/skills/` and `.mcp.json`.
* Enforce compiler and analyzer cleanliness: All code changes must build with zero warnings in `Release` and `CI` builds (under `TreatWarningsAsErrors=true` and `EnforceCodeStyleInBuild=true`), pass `dotnet format` checks, and keep XML documentation clean on all packable `src/` library packages (`GenerateDocumentationFile=true`).
* Keep shared rendering code platform-agnostic: Avoid `#if BROWSER` divergence in shared rendering code. Limit `OperatingSystem.IsBrowser()` checks to default service creation (such as `HttpA2UiImageLoader`) and browser interop packages (`A2Ui.Composer.Avalonia`), and maintain zero IL/trimming warnings under `TreatWarningsAsErrors=true` in `Release`, pack, publish, and `CI` builds.
* Known IDE XAML false positive: JetBrains Rider / ReSharper may report `"Invalid markup extension type: expected X, actual CompiledBinding"` in `.axaml` files that set `x:DataType` (`ShellWindow.axaml`, `GalleryWindow.axaml`). The Avalonia XAML compiler resolves `{CompiledBinding}` at build time; treat `dotnet build A2Ui.slnx --configuration Release` as authoritative.

### Blazor engineering conventions

* Prefer composable project-level configuration (for example, per-project `.editorconfig` files without `root = true`): Blazor projects override `[*.{razor,razor.cs,razor.g.cs}]` with `CA2007 = none` so Razor component lifecycle methods use bare `await` and stay on the renderer `SynchronizationContext`; library `.cs` files keep `CA2007` and `.ConfigureAwait(false)`.
* Manual `RenderTreeBuilder` sequence numbers must be compile-time literals scoped with `OpenRegion`/`CloseRegion` (never `sequence++`, per Microsoft Blazor `ASP0006`).
* Blazor `[Inject]` ignores C# nullable annotations (`?`); keep `@inject` for required services only and resolve optional services through `IServiceProvider.GetService<T>()`.
* Maintain strict CSP (`style-src 'self'` without `'unsafe-inline'`): zero `MarkupString` and zero inline `style="..."` attributes; apply dynamic numeric styles (such as `data-a2ui-weight`) via CSSOM in `a2ui-interop.js`.

### Human-facing documentation standards

Follow `.specify/memory/constitution.md` ("Human-facing documentation and communication"):

* **No decorative emojis** in owned human-facing docs, `site/index.html`, `.github/` templates, or source/XML comments (standard technical/typographic Unicode, author diacritics, upstream trees, and test string literals are excluded).
* **Audience separation:** Keep root `README.md` concise and consumer-first; place contributor setup, tool tables, and verification workflows in `CONTRIBUTING.md`, and deep architecture/reference tables in `docs/`.
* **NuGet README hygiene:** Keep the `<PackageReadmeFile>` source (`src/PackageReadme.md`) valid CommonMark for NuGet.org (zero Mermaid diagrams, zero raw HTML, zero relative links or relative images; absolute GitHub or trusted-host URLs only).
* **Reproducibility, freshness, and real visuals:** State complete prerequisites (CSS, host themes, render modes, explicit shell versions), keep package versions and `https://github.com/a2ui-project/a2ui` URLs synchronized with build truth, verify relative Markdown links resolve, and use only curated, deterministically captured showcase PNGs (`<= 4` PNGs, `<= 150 KiB` each under `site/images/`) to show the UI, except for landing page illustrations.
* **Landing page illustrations:** `site/index.html` may use drawn illustrations to explain how A2UI works. Draw them in the page (HTML, CSS, or inline SVG, no image files), take protocol messages and surface data from one example in `catalogs/basic/v1/examples/`, never present them as screenshots or as proof of how a renderer looks, and expose each to assistive technology at most once.

## 6. Spec-Driven Development (SpecKit)

The repository uses SpecKit (`v1.5.0`) with project governance in `.specify/memory/constitution.md`:

* **Authority order**: Upstream references (`specification/`, `catalogs/basic/v1/`, `conformance/`) → `AGENTS.md` → `.specify/memory/constitution.md` → build/package config (`global.json`, `Directory.Build.*`, `Directory.Packages.props`, `A2Ui.slnx`, `A2Ui.Wasm.slnx`) → feature/bug artifacts (`spec.md`, `plan.md`, `assessment.md`).
* **Agent-executed hooks (`.specify/extensions.yml`)**: Hooks are executed by the agent following SpecKit skill instructions (not by the Specify CLI).
  * `spec-fact-check` (`.agents/skills/spec-fact-check/SKILL.md`, mandatory one-pass fresh-context subagent): runs on `after_specify`, `after_clarify`, `after_plan`, and `after_bug_assess`.
  * `cupid` `guard` (mandatory): runs on `before_implement` and `before_bug_fix` before the first edit.
  * `cupid` `review` via `cupid-reviewer` (mandatory): runs on `after_implement` and `after_bug_fix`; verify every finding against code, tests, and spec/assessment (`confirmed` or `refuted` with `file:line`) before applying or recommending changes.
  * `code-review-and-quality` (optional): offered on `after_implement`.
* **Vertical-slice delivery cadence (`/speckit-implement`)**: Each standalone phase (Setup + Foundational, each User Story, and Polish) completes three steps before the next begins:
  1. Verification gate: `tools/verify.ps1` / `tools/verify.sh` passes with zero warnings (add `-E2E`/`--e2e`, `-Visual`/`--visual`, and/or `-Wasm`/`--wasm` when Blazor UI/interop, Avalonia Skia visual, or WASM/Composer paths change).
  2. Fresh-context review gate: read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against its tasks, cited spec/contract sections, and `.specify/memory/constitution.md`, checking (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run the verification gate.
  3. Auto-commit: stage only that phase's files by explicit path (never `git add -A`, `git add .`, or `git commit -a`), never use `--no-verify`, never push, and create no branch unless requested. Skip auto-commit only when the plan, tasks, or user prompt explicitly disables commits.
* **Template overrides**: Custom templates live under `.specify/templates/overrides/` (`spec-template.md`, `tasks-template.md`; do not edit vendored base templates in `.specify/templates/`).
* **No planning IDs in source comments**: C#, Razor, and JS comments must describe behavior or constraints without referencing SpecKit IDs or filenames (`FR-nnn`, `SC-nnn`, `US<n>`, `T001`, `research.md`, `plan.md`, `tasks.md`). Enforced alongside Blazor CSP, `#if BROWSER`, and `.csproj` metadata invariants by `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs`.
