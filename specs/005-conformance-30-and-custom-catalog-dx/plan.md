# Implementation Plan: Upstream Conformance 30/30 Closure and Custom @catalogId Authoring DX

**Branch**: `feat/milestone-005` | **Date**: 2026-12-28 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `/specs/005-conformance-30-and-custom-catalog-dx/spec.md`

## Summary

Milestone 5 (`0.6.0` for `lock-step:a2ui`, keeping preview `A2Ui.Composer*` outside the train at `0.2.0-preview.1`) closes upstream protocol conformance and removes the steepest remaining custom-catalog adoption barrier:

1. **Upstream sync & 30/30 core conformance closure**: Audit and sync the 9 curated upstream paths from `a2ui-project/a2ui` `main` past `dcc9f182` via `sync-upstream-specs`; wire YAML-driven `conformance/core/data_model.yaml` (52 cases) and `conformance/core/adapter_conformance.yaml` (22 cases) in `tests/A2Ui.Core.Tests/` plus key cross-renderer adapter parity scenarios in `tests/A2Ui.Renderer.ContractTests/`; add opt-in `strictMode: false` on `V10VersionAdapter` (strict rejection remains default) and `SurfaceManagerOptions`; and add an automated 100% `conformance/core/*.yaml` completeness check in `ArchitectureInvariantTests`.
2. **2-component custom `@catalogId` dogfood sample & public API ergonomics**: Add `samples/A2Ui.CustomCatalog.Sample/` (`MetricCard` + `RatingBar`, `<IsPackable>false</IsPackable>`, zero `InternalsVisibleTo`, leaving the 79-example Galleries and published GitHub Pages WASM Composer hosts pure Basic Catalog `v1`); fix the Avalonia `A2UiComposerHost.SyncSurfaces` ordering bug; polish concrete public multi-catalog APIs (`GenericComponent` AOT-safe getters, `DynamicValue.BindingPath`, additive sub-catalog merging on `CatalogRegistryBuilder<TEntry>`, Avalonia `IRenderContext` version/evaluation/action-dispatch members preserving `component.CatalogId`, and Blazor `A2UiBlazorCatalogBuilderExtensions`); verify parity across `A2Ui.Avalonia.Tests`, `A2Ui.Blazor.Tests`, and `A2Ui.Composer.Tests`; and publish `docs/custom-catalogs.md` linked from `README.md`.
3. **`0.6.0` release preparation**: Bump `<VersionPrefix>` in `Directory.Build.props` to `0.6.0`, update `CHANGELOG.md`, `README.md`, and `AGENTS.md` §3–4 (pointing prose to `A2Ui.slnx` / `A2Ui.Wasm.slnx` XML files as the authoritative source for live project inventories/counts), and pass `tools/verify.ps1 -E2E -Wasm` with zero warnings.

## Technical Context

**Language/Version**: C# 14 on .NET 11 SDK (`11.0.101` via `global.json`, outputting `net10.0` LTS and `net10.0-browser` for `A2Ui.Avalonia.Composer.Host`)

**Primary Dependencies**: `Avalonia` `12.2.2` (with `Avalonia.Themes.Fluent`/`Fluent2` in tests/samples only), ASP.NET Core Blazor `10.0.16`, `Microsoft.Extensions.*` `10.0.14`, `AGUI.Abstractions` `1.0.1` (`AgUi.Protocol` isolated from renderers)

**Storage**: Read-only upstream YAML/JSON fixtures on disk (`specification/`, `catalogs/basic/v1/`, `conformance/`); in-memory `DataModel` and `SurfaceManager` state

**Testing**: xUnit v3 `3.2.2` on Microsoft Testing Platform (MTP), `YamlDotNet` `18.1.2`, `bunit` `2.15.2`, `Avalonia.Headless.XUnit` `12.2.2`, `Microsoft.Playwright` `1.66.1`, `Deque.AxeCore.Playwright` `4.14.0`

**Target Platform**: Desktop (`net10.0`), Blazor Web / WASM (`net10.0`), Avalonia WASM (`net10.0-browser`), Native AOT & trimmed WebAssembly

**Project Type**: Multi-package .NET SDK library suite (8 `src/` libraries: 5 `lock-step:a2ui`, 3 preview Composer) + test harness + sample projects (`A2Ui.slnx` 22 → 23 projects; `A2Ui.Wasm.slnx` 9 projects)

**Performance Goals**: Zero real-time timing assertions in Tier 0/1 unit tests; deterministic offline conformance execution; zero additional runtime footprint in shipped library packages for the custom catalog sample

**Constraints**: Strict Blazor CSP (`style-src 'self'` without `'unsafe-inline'`, zero `MarkupString`, zero inline `style="..."`), `<IsAotCompatible>true</IsAotCompatible>` and `<SupportedPlatform Include="browser" />` on all 8 `src/` libraries, zero `#if BROWSER` divergence in shared rendering, zero `AgUi.Protocol` dependency in renderers, zero `InternalsVisibleTo` for sample code, CPM only (`Directory.Packages.props`), `TreatWarningsAsErrors=true`, no SpecKit IDs in source comments, external `a2ui` CLI optional/manual only

**Scale/Scope**: 30 `conformance/core/*.yaml` suites (52 `data_model.yaml` cases + 22 `adapter_conformance.yaml` cases newly YAML-wired), 1 new sample project with 2 custom `@catalogId` components, 1 new authoring guide (`docs/custom-catalogs.md`), `0.5.0 → 0.6.0` bump on `lock-step:a2ui` only

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principle | Pre-Design (Phase 0) | Post-Design (Phase 1) | Verification |
|-----------|---------------------|----------------------|--------------|
| I. Upstream Protocol Authority | PASS — upstream files synced strictly via `sync-upstream-specs`; zero manual edits; strict `v1.0` default preserved while opt-in `strictMode: false` matches `a2ui_protocol.md` & `adapter_conformance.yaml` | PASS — bare draft keys in `adapter_conformance.yaml` Cases 8–10 (if unchanged post-sync) handled strictly in test loader without weakening `V10VersionAdapter` | `git diff -- specification/ catalogs/ conformance/`, `ConformanceDataModelTests`, `ConformanceAdapterTests`, `V10ComponentConverterAndValidationTests` |
| II. Renderer-Agnostic Core, AOT & Browser Portability | PASS — all core refinements stay in `A2Ui.Core`; zero `AgUi.Protocol` refs in renderers; zero `#if BROWSER`; `net10.0` only | PASS — `GenericComponent` helpers use `V10Context`/`V09Context` (zero reflection); `A2Ui.CustomCatalog.Sample` targets `net10.0` with zero `src/` footprint | `ArchitectureInvariantTests`, `dotnet build A2Ui.slnx --configuration Release --tl:off`, `A2Ui.Wasm.slnx` trimmed publish |
| III. Test-First & Cross-Renderer Verification | PASS — red-green-refactor for `DataModel`, `V10VersionAdapter`, `A2UiComposerHost` fix, and core refinements; cross-renderer contract suites planned | PASS — `AdapterConformanceParityContractSuite` and `CustomCatalogContractSuite` run on both `A2Ui.Avalonia.Tests` and `A2Ui.Blazor.Tests`; Tier 0/1 offline & deterministic | `tools/verify.ps1 -E2E -Wasm` |
| IV. Security, Strict CSP & Input Safety | PASS — forbidden path segments (`__proto__`, `constructor`, `prototype`) extended to reads/deletes/subscriptions; Blazor custom components emit zero `MarkupString` / inline `style="..."` | PASS — `RatingBar` uses semantic buttons + CSS classes; unregistered `@catalogId` and protocol version mismatches rejected cleanly without Basic Catalog fallback | `ConformanceDataModelTests`, `CustomCatalogContractSuite`, `CustomCatalogComposerTests`, `ArchitectureInvariantTests` |
| V. Simplicity, YAGNI & Package Train Discipline | PASS — single `A2Ui.CustomCatalog.Sample` project; existing `ComplianceGap` buckets kept; `lock-step:a2ui` `0.6.0` separated from `A2Ui.Composer*` `0.2.0-preview.1` | PASS — no new `src/` packages, no `IA2UiRendererTestDriver` breaking change, no churn to Galleries or published WASM Composer hosts, no churn to 6 existing YAML runners | `ArchitectureInvariantTests.ProjectFiles_EnforceAotBrowserCpmAndLockStepBoundaries`, `tools/pack.sh` |
| VI. Observability & Public API Hygiene | PASS — `GenerateDocumentationFile=true` and zero compiler/analyzer/formatter warnings for all new public members; existing `ActivitySource`/`Meter`/`[LoggerMessage]` patterns preserved | PASS — XML docs planned on all new public APIs (`DataModel`, `V10VersionAdapter`, `GenericComponent`, `IRenderContext`, `CatalogRegistryBuilder`, `A2UiBlazorCatalogBuilderExtensions`) | `dotnet format A2Ui.slnx --verify-no-changes`, Release build with `TreatWarningsAsErrors=true` |

## Project Structure

### Documentation (this feature)

```text
specs/005-conformance-30-and-custom-catalog-dx/
├── plan.md                                      # This file
├── research.md                                  # Phase 0 decisions & verified findings
├── data-model.md                                # Phase 1 entity & schema definitions
├── quickstart.md                                # Phase 1 end-to-end validation guide
├── spec.md                                      # Feature specification + Q1–Q4 clarifications
├── checklists/
│   └── requirements.md                          # Spec quality checklist (16/16 passing)
└── contracts/
    ├── conformance-and-core-api-contract.md     # Core conformance, DataModel, V10VersionAdapter, completeness guard
    └── custom-catalog-and-ergonomics-contract.md # Multi-catalog public APIs, sample project, tests, guide
```

### Source Code (repository root)

```text
Directory.Build.props                            # [MODIFIED] VersionPrefix 0.5.0 -> 0.6.0
A2Ui.slnx                                        # [MODIFIED] Add samples/A2Ui.CustomCatalog.Sample (22 -> 23 projects)
AGENTS.md                                        # [MODIFIED] Defer live project counts/inventories to A2Ui.slnx / A2Ui.Wasm.slnx XML
CHANGELOG.md                                     # [MODIFIED] 0.6.0 release notes (sync SHA/no-op, 30/30, custom catalog)
README.md                                        # [MODIFIED] Link docs/custom-catalogs.md, conformance count, defer project counts to .slnx
docs/
└── custom-catalogs.md                           # [NEW] Copy-paste end-to-end custom @catalogId authoring guide

src/A2Ui.Core/
├── A2UiErrorCodes.cs                            # [MODIFIED] UnknownComponentType, CyclicReference
├── Bindings/
│   └── DynamicValue.cs                          # [MODIFIED] BindingPath property
├── Components/
│   └── GenericComponent.cs                      # [MODIFIED] AOT-safe TryGet* helpers (version-aware)
├── Functions/
│   └── BuiltInFunctions.cs                      # [MODIFIED] OpenUrl user-activation ErrorCode = ExpressionError
├── Rendering/
│   ├── AccessibilityProjection.cs               # [MODIFIED] Implicit child Text label fallback
│   ├── ActionDispatcher.cs                      # [MODIFIED] Optional userActivation = true
│   ├── CatalogRegistryBuilder.cs                # [MODIFIED] Register(catalogId, entry) + additive RegisterCatalog
│   ├── CheckEvaluator.cs                        # [MODIFIED] CheckEvaluationResult.Code preserved from JSON
│   ├── IA2UiEvaluationContext.cs                # [MODIFIED] Optional userActivation = true on InvokeActionFunction
│   └── SurfaceEvaluationSession.cs              # [MODIFIED] Forward userActivation to function evaluation
├── Surfaces/
│   ├── DataModel.cs                             # [MODIFIED] IDisposable, Subscribe, TryGetValue, 3 forbidden segments
│   ├── SurfaceManager.cs                        # [MODIFIED] Route instance Process/TryProcess via Options.StrictMode
│   └── SurfaceManagerOptions.cs                 # [MODIFIED] StrictMode = true
└── Versioning/
    ├── V10VersionAdapter.cs                     # [MODIFIED] V10VersionAdapter(bool strictMode), StrictMode, theme drop
    └── VersionAdapterFactory.cs                 # [MODIFIED] GetAdapter(..., bool strictMode)

src/A2Ui.Avalonia/
├── A2UiAvaloniaOptions.cs                       # [MODIFIED] Additive RegisterCatalog merge
├── A2UiRenderer.cs                              # [MODIFIED] Preserve component.CatalogId via DispatchAction
├── RenderContext.cs                             # [MODIFIED] Implement ProtocolVersion, EvaluationContext, DispatchAction
└── Catalog/
    └── IRenderContext.cs                        # [MODIFIED] Default-implemented ProtocolVersion, EvaluationContext, DispatchAction

src/A2Ui.Blazor/
├── A2UiBlazorOptions.cs                         # [MODIFIED] Additive RegisterCatalog merge
└── Catalog/
    └── A2UiBlazorCatalogBuilderExtensions.cs    # [NEW] Register<TComponent>, RegisterOrReplace<TComponent>, Register

src/A2Ui.Composer.Avalonia/
└── Controls/
    └── A2UiComposerHost.cs                      # [MODIFIED] Add A2UiSurface to _surfacePanel before setting Surface

samples/A2Ui.CustomCatalog.Sample/               # [NEW] Dedicated non-packable sample project (zero src/ footprint)
├── A2Ui.CustomCatalog.Sample.csproj
├── Catalog/
│   └── catalog.json
├── SampleCustomCatalog.cs
├── Avalonia/
│   ├── MetricCardCatalogEntry.cs
│   ├── RatingBarCatalogEntry.cs
│   └── SampleCustomCatalogAvaloniaExtensions.cs
├── Blazor/
│   ├── MetricCard.razor
│   ├── MetricCard.razor.cs
│   ├── RatingBar.razor
│   ├── RatingBar.razor.cs
│   └── SampleCustomCatalogBlazorExtensions.cs
├── Composer/
│   └── SampleCustomCatalogComposerData.cs
└── wwwroot/
    └── css/
        └── sample-custom-catalog.css

tests/A2Ui.Core.Tests/
├── ArchitectureInvariantTests.cs                # [MODIFIED] ConformanceCoreSuites_AllYamlFilesAreWiredToTestRunners
├── ConformanceYamlLoader.cs                     # [NEW] Shared YamlDotNet 18.1.2 loader (MaxDepth = 128)
├── ConformanceDataModelTests.cs                 # [NEW] 52 data_model.yaml cases
└── ConformanceAdapterTests.cs                   # [NEW] 22 adapter_conformance.yaml cases

tests/A2Ui.Renderer.ContractTests/Suites/
├── AdapterConformanceParityContractSuite.cs     # [NEW] Cross-renderer adapter parity scenarios
└── CustomCatalogContractSuite.cs                # [NEW] Mixed Basic + custom catalog & negative rejection tests

tests/A2Ui.Avalonia.Tests/
├── A2Ui.Avalonia.Tests.csproj                   # [MODIFIED] Reference samples/A2Ui.CustomCatalog.Sample
├── Contract/AvaloniaHeadlessTestDriver.cs       # [MODIFIED] Optional configureAvalonia callback
└── Contract/AvaloniaContractTests.cs            # [MODIFIED] Wire adapter parity & custom catalog contract suites

tests/A2Ui.Blazor.Tests/
├── A2Ui.Blazor.Tests.csproj                     # [MODIFIED] Reference samples/A2Ui.CustomCatalog.Sample
├── Contract/BlazorBunitTestDriver.cs            # [MODIFIED] Optional configureBlazor callback
└── Contract/BlazorContractTests.cs              # [MODIFIED] Wire adapter parity & custom catalog contract suites

tests/A2Ui.Composer.Tests/
├── A2Ui.Composer.Tests.csproj                   # [MODIFIED] Reference samples/A2Ui.CustomCatalog.Sample
└── CustomCatalogComposerTests.cs                # [NEW] Blazor + Avalonia A2UiComposerHost custom catalog tests
```

**Structure Decision**: Single dedicated non-packable `Microsoft.NET.Sdk.Razor` sample project under `samples/A2Ui.CustomCatalog.Sample/` registered in `A2Ui.slnx` (leaving `A2Ui.Wasm.slnx`, the 79-example local Galleries, and the published GitHub Pages WASM Composer hosts untouched per Clarification Q4). Shared contract suites stay renderer-agnostic inside `tests/A2Ui.Renderer.ContractTests/`, and all core conformance YAML closure lives in `tests/A2Ui.Core.Tests/`.

## Complexity Tracking

None — all changes satisfy Constitution Principles I–VI without exceptions.
