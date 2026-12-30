# Research: Documentation Onboarding Fixes and Playground Polish

**Feature**: `011-docs-onboarding-fixes` | **Date**: 2026-12-30 | **Spec**: [spec.md](spec.md)

All technical unknowns were verified directly against the repository at `HEAD` (`ed816d7`). Zero unresolved clarifications remain.

## 1. Compiled Avalonia Quick-Start Fixture

- **Decision**: Replace the partial Avalonia snippet with complete `MainWindow.axaml` and `MainWindow.axaml.cs` files wired via `A2UiSurface.SetHostServices(this, hostServices)` and `<a2ui:A2UiSurface SurfaceId="hello" />`, omitting the unused `using Blazejewicz.A2Ui.Avalonia;` import. Compile both files directly in `tests/A2Ui.Avalonia.Tests/Fixtures/Quickstart/` with a folder-scoped `.editorconfig` (no `root = true`) marking `[*.cs]` as `generated_code = true`.
- **Rationale**:
  - The current Avalonia snippet fails to compile in three ways: `Microsoft.Extensions.DependencyInjection` is omitted (only `.Abstractions` is referenced by `A2Ui.Core` and `A2Ui.Avalonia`), `xmlns:a2ui` is declared on a non-root element, and `{Binding HostServices}` / `{Binding Surface}` lack `x:DataType` under Avalonia `12.2.2` default compiled bindings (`AvaloniaUseCompiledBindingsByDefault=true`).
  - `AddA2UiAvalonia()` lives in `namespace Microsoft.Extensions.DependencyInjection` (`src/A2Ui.Avalonia/DependencyInjection/A2UiAvaloniaServiceCollectionExtensions.cs:8`), so `using Blazejewicz.A2Ui.Avalonia;` is unused and would trigger `IDE0005` in strict consumer apps.
  - `A2UiSurface.HostServicesProperty` is registered with `inherits: true` (`src/A2Ui.Avalonia/Controls/A2UiSurface.cs:38-42`), and `A2UiSurface.SetHostServices(Control, IServiceProvider?)` propagates services to `<a2ui:A2UiSurface SurfaceId="hello" />`.
  - `tests/A2Ui.Avalonia.Tests` transitively imports `Avalonia.props` / `Avalonia.targets` (`EnableAvaloniaXamlCompilation=true`), and `TestApp.cs` registers `new FluentTheme()`. Compiling `new MyApp.MainWindow()` proves both XAML compilation and headless rendering.
  - `A2UiDefaultStyles` auto-attaches inside `A2UiSurface`, but `A2Ui.Avalonia` ships zero `Avalonia.Themes.*` packages, so docs must retain the host-theme prerequisite (`<Fluent2Theme />` or `<FluentTheme />` in `App.axaml`).
- **Alternatives considered**:
  - Keep anonymous `DataContext` advice with `x:DataType`: rejected because anonymous types cannot be named in `x:DataType`.
  - Create a separate sample `.csproj` to compile the quickstart: rejected as unnecessary project overhead when `A2Ui.Avalonia.Tests` already compiles `.axaml` natively.
  - Omit `generated_code = true` in the fixture folder: rejected because repository style rules (`file_scoped`, `this.` qualification, disposal, etc.) would force consumer-unfriendly noise into a copy-paste quickstart.

## 2. Compiled Blazor Quick-Start Fixture and Revisit Guard

- **Decision**: Add `if (Surfaces.GetSurface("hello") is not null) { return; }` as the first line of `OnInitialized()` in the Blazor quickstart snippet (braced to satisfy repository `csharp_prefer_braces = true:error` + `IDE0011` with zero suppressions). Compile the exact snippet as `tests/A2Ui.Blazor.Tests/Fixtures/Quickstart/HelloQuickstartPage.razor` and test render -> dispose -> re-render in `QuickstartSnippetTests` against the same scoped `SurfaceManager`.
- **Rationale**:
  - `AddA2UiBlazor()` registers `SurfaceManager` with `ServiceLifetime.Scoped` (`src/A2Ui.Blazor/DependencyInjection/A2UiBlazorServiceCollectionExtensions.cs:45`), which outlives individual page components in both Blazor Server circuits and Blazor WebAssembly sessions. Calling `createSurface` for `"hello"` on revisit throws `A2UiMessageValidationException`.
  - `SurfaceManager.GetSurface(string surfaceId)` (`src/A2Ui.Core/Surfaces/SurfaceManager.cs:709`) returns the existing surface when present.
  - `tests/A2Ui.Blazor.Tests` uses `Microsoft.NET.Sdk.Razor`, so compiling `HelloQuickstartPage.razor` requires no new project or package.
  - Root `.editorconfig` has `csharp_preserve_single_line_blocks = true` and `csharp_prefer_braces = true:error`, so the braced single-line guard passes `EnforceCodeStyleInBuild=true` and `dotnet format` cleanly.
- **Alternatives considered**:
  - Omit braces (`if (...) return;`) and suppress `IDE0011` in the fixture folder: rejected per owner decision (braced form matches repository style cleanly with zero suppressions).
  - Switch `SurfaceManager` to transient: rejected because A2UI surfaces are intentionally circuit/session-scoped.

## 3. Playground `#payload=` Race Fix, Heading Split, and v1.0 Default

- **Decision**: Update `samples/A2Ui.Blazor.Gallery.Client/Components/GalleryWorkspace.razor` in three minimal places:
  1. Line 21: `<h1>@(IsStandalonePlayground ? "A2UI Blazor Playground" : "A2UI Blazor Gallery")</h1>`.
  2. Default selection (lines 325–327): select `this._examples.FirstOrDefault(e => string.Equals(e.Name, "v1_0/basic/login-form.json", StringComparison.OrdinalIgnoreCase)) ?? this._examples.FirstOrDefault()`.
  3. Async overwrite guard (line 329): `if (initial is not null && !this._isCustomPayloadActive && this._payloadError is null) { this.SelectExample(initial); }`.
  Keep `GalleryCorpusLoader.DeriveTitleFromFilename` unchanged so `login-form.json` displays gallery heading `"Login Form"` and rendered card heading `"Welcome back"`. Update `tests/A2Ui.Wasm.E2E.Tests/Suites/GitHubPagesStaticSiteE2eTests.cs` (`VerifyPlaygroundAsync`) and add deterministic bUnit race tests in `tests/A2Ui.Blazor.Tests/GalleryWorkspaceTests.cs`.
- **Rationale**:
  - In the standalone Playground (`PlaygroundApp.razor`), there is no prerendered `PersistentComponentState`, so `ExampleSource.LoadAsync()` fetches `examples.json` asynchronously while `OnAfterRenderAsync(firstRender: true)` decodes `#payload=`. Without checking `!this._isCustomPayloadActive && this._payloadError is null`, the completing fetch calls `SelectExample(initial)`, overwriting valid custom payloads and clearing invalid/oversized `#payload=` error banners.
  - Falling back to `this._examples.FirstOrDefault()` preserves compatibility with existing single-item `FakeExampleSource` bUnit tests.
  - Zero existing unit or E2E tests assert `<h1>A2UI Blazor Gallery</h1>`; only `GitHubPagesStaticSiteE2eTests.VerifyPlaygroundAsync` (line 284) asserts `"Hello, Minimal Catalog!"`.
  - Keeping `GalleryCorpusLoader` unchanged avoids altering titles across all 79 golden examples.
- **Alternatives considered**:
  - Read JSON `"name"` inside `GalleryCorpusLoader`: rejected per owner decision (keeps corpus loader unchanged).
  - Guard only `!this._isCustomPayloadActive`: rejected because invalid/oversized `#payload=` sets `_payloadError` without setting `_isCustomPayloadActive`.
  - Block initial render until `examples.json` loads: rejected because it slows first paint and still needs safe hash precedence.

## 4. Local Package Feed (`nuget.config`) and Pack Script Output

- **Decision**: Replace `--source <local-feed>` instructions with a two-source `nuget.config` (`nuget.org` plus local feed path) followed by `dotnet add package <id> --version <version>` in `docs/getting-started.md`, `site/index.html`, `tools/pack.ps1`, and `tools/pack.sh`. Change only `stderr` human instructions in `tools/pack.ps1` (`Write-Diag`) and `tools/pack.sh` (`echo`); keep `stdout` machine-readable `<id> <version>` lines untouched.
- **Rationale**:
  - `--source <local-feed>` restricts NuGet restore to that single source, hiding `nuget.org` and failing with `NU1101` on clean caches for transitive packages (`Avalonia` `12.2.2`, `AGUI.Abstractions` `1.0.1`, `Microsoft.Extensions.*`, `Microsoft.AspNetCore.Components.Web`).
  - `GitHubPagesStaticSiteE2eTests.VerifyLandingPageAsync` asserts `dotnet pack -o ./artifacts/local-feed`, `dotnet add package Blazejewicz.A2Ui.Blazor --version {expectedVersion}-local.`, and `dotnet add package Blazejewicz.A2Ui.Avalonia --version {expectedVersion}-local.`, and does **not** require `--source`.
- **Alternatives considered**:
  - Document `--source <local-feed> --source https://api.nuget.org/v3/index.json`: `dotnet add package` only accepts a single `--source` value on the CLI, so a `nuget.config` is required for reliable clean-cache restore.

## 5. README Budget, Package README, and Landing-Page Invariants

- **Decision**:
  - Add Tier 0 test `Readme_DoesNotExceedMaximumLineCount` (`<= 140` lines) in `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs`.
  - Rewrite `README.md` in reader-first order, trimming demo links from 6 to 2 (Playground + Composer), dropping the dark screenshot pair from `README.md` (while keeping all 4 PNGs in `site/images/` for `docs/theming.md` and `site/index.html`), adding inline one-line definitions for `surface`, `catalog`, and `data model`, removing the `AGENTS.md` link (already in `CONTRIBUTING.md:165`), and renaming `Train / Version` to `Version` (dropping `lock-step:a2ui`, keeping live versions `0.8.0` and `0.2.0-preview.1`).
  - Apply the same `Train / Version` -> `Version` change in `docs/getting-started.md`.
  - Replace the `Train` column in `src/PackageReadme.md` with a version-agnostic `Status` column (`Pre-1.0` / `Preview`) while keeping strict NuGet CommonMark safety.
  - Rewrite `site/index.html` lead without internal jargon ("trimmed", "same-origin", "Chrome Local Network Access prompts") or `Base URL: <code>{{SITE_BASE_URL}}</code>`, preserving `<a href="./composer/">` (the only bare `./composer/` anchor on the page!), all other required links, exact meta CSP, all 4 `./images/*.png` elements, and all 11 `VerifyLandingPageAsync` tokens.
- **Rationale**:
  - `ArchitectureInvariantTests.LivingDocs_MatchBuildVersionsAndUpstreamUrls` checks `README.md` and `docs/getting-started.md` rows for live versions `0.8.0` and `0.2.0-preview.1` (not column headers or `lock-step:a2ui`).
  - `src/PackageReadme.md` is not version-checked by `ArchitectureInvariantTests`, so keeping it version-agnostic prevents silent release drift.
  - `tools/assemble-pages.{ps1,sh}` and `VerifyLandingPageAsync` only forbid unreplaced `{{SITE_BASE_URL` placeholders; removing `Base URL: <code>{{SITE_BASE_URL}}</code>` is safe.
- **Alternatives considered**:
  - Hardcode versions in `src/PackageReadme.md` and extend `ArchitectureInvariantTests`: rejected per owner decision (`Status` column keeps it version-agnostic).
  - Keep 140-line cap review-only: rejected per owner clarification (automated Tier 0 test locks it in).

## 6. Adopter Guides and Contributor Extraction (`docs/visual-qa.md`)

- **Decision**:
  - `docs/getting-started.md`: update §§2.3 & 3.4 with a complete v1.0 interactive form (`Column`, `TextField`, `Button`, `Text`), `Blazejewicz.A2Ui.Core.Actions.A2UiActionSerializer.Serialize(action, surface)` with null check, and link to `catalogs/basic/v1/examples/`; update §2.1 with `<html data-a2ui-theme="light">` (selector targets `:root` in `src/A2Ui.Blazor/wwwroot/css/a2ui-tokens.css`); update §4 with `AgentEventBridge.Start()` once, `await bridge.FlushAsync(ct)` per turn, `await bridge.DisposeAsync()` at shutdown, and SSE `TOOL_CALL_START` / `TOOL_CALL_ARGS` (`delta` JSONL noting JSON string escaping) / `TOOL_CALL_END`.
  - `docs/custom-catalogs.md`: quote live `MetricCard.razor`, `MetricCard.razor.cs`, `MetricCardCatalogEntry.cs`, and `@catalogId` JSON from `samples/A2Ui.CustomCatalog.Sample*`.
  - `docs/architecture.md`: prepend 3 plain-language round-trip sentences above the diagram and echo the 3 inline term definitions (`surface`, `catalog`, `data model`).
  - `docs/theming.md`: document the Avalonia-vs-Blazor button-width difference in `Column(align: "stretch")` as a known cross-renderer difference (parity fix tracked separately), and update the visual QA link to `visual-qa.md`.
  - `TELEMETRY.md`: label per-package constants (`A2UiTelemetry`, `A2UiBlazorTelemetry`, `A2UiAvaloniaTelemetry`, `A2UiAgUiTelemetry`, `AgUiTelemetry`) and name `OpenTelemetry.Extensions.Hosting`.
  - `CHANGELOG.md`: prepend a 2–3 sentence plain-language summary (breaking changes first) to `[0.8.0]` only.
  - `CONTRIBUTING.md` + new `docs/visual-qa.md`: list `.NET 10` runtime + ASP.NET Core 10 runtime alongside `.NET 11.0.101` SDK; separate human contributor rules from `AGENTS.md` agent workflow; add `specs/`, `.specify/`, and `.agents/` to repo map; add "Your first change" (sample run, `dotnet test tests/A2Ui.Blazor.Tests -- --filter-query "/*/*/BlazorControlCompositionTests/*"`, warning that `--filter` is silently ignored, changelog expectations); add "Where things live" component table; explain `"Failed! - Total: 0"` output under `--ignore-exit-code 8`; define Test Tiers 0–3 once; extract §§5–6 into `docs/visual-qa.md` (automatically covered by `ArchitectureInvariantTests.EnumerateOwnedLivingDocs`) and update links in `CONTRIBUTING.md`, `docs/theming.md`, `README.md`, and `AGENTS.md` §3.
- **Rationale**:
  - `git grep -n "CONTRIBUTING\.md#"` returns 0 matches across the repository, so moving §§5–6 breaks zero anchor links.
  - Every `src/`, `samples/`, and `catalogs/basic/v1/examples/` citation matches verified live code.
- **Alternatives considered**:
  - Leave visual QA inside `CONTRIBUTING.md` or merge into `docs/theming.md`: rejected per owner decision (`docs/visual-qa.md`).
  - Retroactively rewrite pre-`0.8.0` `CHANGELOG.md` entries: rejected per owner decision.
