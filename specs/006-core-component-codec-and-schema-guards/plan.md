# Implementation Plan: Core Component Codec Consolidation and Schema Guards

**Branch**: `feat/milestone-006` | **Date**: 2026-12-28 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `/specs/006-core-component-codec-and-schema-guards/spec.md`

## Summary

Milestone 6 eliminates drift across component serialization, binding validation, child traversal, and catalog-count assertions—pure `.NET` with zero UI/WASM/Node.js feature churn and holding package versions at `0.6.0` (`lock-step:a2ui`) / `0.2.0-preview.1` (`A2Ui.Composer*`):

1. **Collocated `ComponentCodec` descriptors + `ComponentCodecRegistry`**: Replace the three parallel switch tables in `A2UiComponentConverter.cs`, `A2UiComponentConverter.Read.cs`, and `A2UiComponentConverter.Write.cs` with one `internal` zero-reflection `ComponentCodec` per concrete non-generic component subtype registered in a single `FrozenDictionary<string, ComponentCodec>` (19 entries: 18 Basic Catalog `v1` + extension `TableComponent`). Remove all **10** unparsed stale `GetConsumedProperties` entries (`Video.description`, `ChoicePicker.choices`/`selectedId`/`multiSelect`, `List.justify`, `Tabs.activeTab`, `Modal.isOpen`, `TextField.action`, `TextField.description`, `DateTimeInput.variant`).
2. **Polymorphic hooks on `A2UiComponent` + `TableComponent.Rows` fix**: Add `internal` `EnumerateDynamicValues()` / `private protected virtual EnumerateComponentDynamicValues()` and `internal virtual EnumerateAdditionalChildIds()` hooks on `A2UiComponent`, collapsing the 13-branch switch in `RpcHandler.ValidateComponentBindings` (fixing the missing `TableComponent.Rows` validation bug) and deduplicating `ModalComponent`/`TabsComponent` traversal across `Surface.GetRootComponents` and `CompositionValidator.ExtractChildEdges`. Keep per-subtype `[JsonSerializable]` entries on `A2UiJsonSerializerContext` (Q1) and localized `v1.0` rules in `V10VersionAdapter` (Q2).
3. **Schema-driven catalog expectations & boundary-scoped Tier 0 guards**: Add `BasicCatalogSchemaLoader` to `tests/A2Ui.TestHelpers/` (referencing it from `A2Ui.Composer.Tests` and `A2Ui.Wasm.E2E.Tests`, and adding `A2Ui.TestHelpers.csproj` to `A2Ui.Wasm.slnx`), remove all hardcoded `18`-component counts across the 5 test files, and add deterministic completeness guards in `A2Ui.Core.Tests`, `A2Ui.Avalonia.Tests`, `A2Ui.Blazor.Tests`, and `A2Ui.Composer.Tests`.

## Technical Context

**Language/Version**: C# 14 on .NET 11 SDK (`11.0.101` via `global.json`, outputting `net10.0` LTS and `net10.0-browser` for `A2Ui.Avalonia.Composer.Host`)

**Primary Dependencies**: `Avalonia` `12.2.2`, ASP.NET Core Blazor `10.0.16`, `Microsoft.Extensions.*` `10.0.14` / `10.0.16`, `AGUI.Abstractions` `1.0.1` (`AgUi.Protocol` isolated from renderers)

**Storage**: Read-only upstream schema/fixture files on disk (`catalogs/basic/v1/catalog.json`, `conformance/core/*.yaml`)

**Testing**: xUnit v3 `3.2.2` on Microsoft Testing Platform (MTP), `bunit` `2.15.2`, `Avalonia.Headless.XUnit` `12.2.2`, `Microsoft.Playwright` `1.66.1`, `Deque.AxeCore.Playwright` `4.14.0`, `YamlDotNet` `18.1.2`

**Target Platform**: Desktop (`net10.0`), Blazor Web / WASM (`net10.0`), Avalonia WASM (`net10.0-browser`), Native AOT & trimmed WebAssembly

**Project Type**: Multi-package .NET SDK library suite (8 `src/` libraries: 5 `lock-step:a2ui`, 3 preview Composer) + tests + samples (`A2Ui.slnx` 23 projects; `A2Ui.Wasm.slnx` 9 → 10 projects)

**Performance Goals**: Zero per-component `HashSet<string>` allocation in `A2UiComponentConverter.Read` (uses per-codec `FrozenSet<string>`); deterministic offline Tier 0/1 tests with zero wall-clock timing assertions

**Constraints**: Zero reflection in `src/A2Ui.Core` codec/hook paths; `<IsAotCompatible>true</IsAotCompatible>` and `<SupportedPlatform Include="browser" />` on all 8 `src/` libraries; zero `#if BROWSER` divergence in shared rendering; zero `AgUi.Protocol` dependency in renderers; strict Blazor CSP (`style-src 'self'`, zero `MarkupString`, zero inline `style="..."`); CPM only (`Directory.Packages.props`); `TreatWarningsAsErrors=true`; zero SpecKit IDs in source comments; zero edits to upstream files under `specification/`, `catalogs/basic/v1/`, or `conformance/`; versions held at `0.6.0` / `0.2.0-preview.1`

**Scale/Scope**: 19 concrete non-generic components in `src/A2Ui.Core/`, 10 stale consumed-property entries removed, 1 missing `TableComponent.Rows` binding-validation bug fixed, 5 test files migrated off hardcoded `18`, 4 boundary-scoped Tier 0 guard suites, 30/30 upstream core conformance suites kept green

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principle | Pre-Design (Phase 0) | Post-Design (Phase 1) | Verification |
|-----------|---------------------|----------------------|--------------|
| I. Upstream Protocol Authority | PASS — zero edits to `specification/`, `catalogs/basic/v1/`, or `conformance/`; schema loader reads `catalogs/basic/v1/catalog.json` read-only | PASS — removing 10 unparsed stale keys brings `ConsumedProperties` into stricter alignment with `catalogs/basic/v1/catalog.json` and `V10VersionAdapter` | `git diff -- specification/ catalogs/ conformance/`, 30/30 conformance suites in `A2Ui.Core.Tests` |
| II. Renderer-Agnostic Core, AOT & Browser Portability | PASS — all core refactoring stays `internal` inside `src/A2Ui.Core/`; zero reflection; zero `#if BROWSER`; zero `AgUi.Protocol` renderer refs | PASS — `ComponentCodecHelpers` uses `A2UiJsonUtilities.GetTypeInfo<T>(options)` exclusively; `A2UiJsonSerializerContext` keeps all 19 `[JsonSerializable]` entries | `ArchitectureInvariantTests`, `dotnet build A2Ui.slnx --configuration Release --tl:off`, `A2Ui.Wasm.slnx` trimmed publish |
| III. Test-First & Cross-Renderer Verification | PASS — red-green-refactor for `TableComponent.Rows`, 10 stale consumed properties, and completeness guards | PASS — Tier 0 guards partitioned across `A2Ui.Core.Tests`, `A2Ui.Avalonia.Tests`, `A2Ui.Blazor.Tests`, and `A2Ui.Composer.Tests`; Tier 3 WASM E2E updated to `BasicCatalogSchemaLoader` | `tools/verify.ps1 -E2E -Wasm` |
| IV. Security, Strict CSP & Input Safety | PASS — `RpcHandler.ValidateComponentBindings` gains `TableComponent.Rows` and `Accessibility` dynamic-value inspection; `v1.0` reserved-key/UAX 31 checks preserved | PASS — zero Blazor/JS/CSP changes; stale `v1.0` keys can no longer bypass `ExtensionData` + `V10VersionAdapter` | `ComponentCodecAndSchemaGuardTests`, `ArchitectureInvariantTests`, Tier 2/3 E2E |
| V. Simplicity, YAGNI & Package Train Discipline | PASS — `internal` codecs & hooks only (no Roslyn source generator, no speculative public API, no `V10VersionAdapter` refactor); versions held at `0.6.0` / `0.2.0-preview.1` | PASS — reuses existing `tests/A2Ui.TestHelpers/` library instead of duplicating schema loaders; single `ComponentCodecRegistry` | `ArchitectureInvariantTests.ProjectFiles_EnforceAotBrowserCpmAndLockStepBoundaries`, `git diff -- Directory.Build.props src/A2Ui.Composer*/` |
| VI. Observability & Public API Hygiene | PASS — zero breaking public API changes; zero new public members; XML docs, formatting, and analyzer rules preserved | PASS — all new helpers/types are `internal` in `src/A2Ui.Core` (and clean XML-documented `public static BasicCatalogSchemaLoader` in `tests/A2Ui.TestHelpers`) | `dotnet format` + Release build (`TreatWarningsAsErrors=true`) |

## Project Structure

### Documentation (this feature)

```text
specs/006-core-component-codec-and-schema-guards/
├── plan.md                                               # This file
├── research.md                                           # Phase 0 decisions & verified findings
├── data-model.md                                         # Phase 1 entities & 19-component matrix
├── quickstart.md                                         # Phase 1 validation guide
├── spec.md                                               # Feature specification + Q1–Q3 clarifications
├── checklists/
│   └── requirements.md                                   # Spec quality checklist (16/16 passing)
└── contracts/
    └── core-component-codec-and-guards-contract.md       # Internal codec/hook & test guard contracts
```

### Source Code (repository root)

```text
A2Ui.Wasm.slnx                                            # [MODIFIED] Add tests/A2Ui.TestHelpers (9 -> 10 projects)

src/A2Ui.Core/
├── Components/
│   ├── A2UiComponent.cs                                  # [MODIFIED] Add AdditionalChildReference, EnumerateDynamicValues, EnumerateComponentDynamicValues, EnumerateAdditionalChildIds
│   ├── ComponentCodec.cs                                 # [NEW] internal sealed class ComponentCodec
│   ├── ComponentCodecHelpers.cs                          # [NEW] internal static class ComponentCodecHelpers
│   ├── ComponentCodecRegistry.cs                         # [NEW] internal static class ComponentCodecRegistry (FrozenDictionary)
│   ├── A2UiComponentConverter.cs                         # [MODIFIED] Remove GetConsumedProperties switch; keep common sets + helpers
│   ├── A2UiComponentConverter.Read.cs                    # [MODIFIED] Dispatch via ComponentCodecRegistry + apply common fields once
│   ├── A2UiComponentConverter.Write.cs                   # [MODIFIED] Handle GenericComponent first, then dispatch via ComponentCodecRegistry
│   ├── AudioPlayerComponent.cs                           # [MODIFIED] Codec + EnumerateComponentDynamicValues
│   ├── ButtonComponent.cs                                # [MODIFIED] Codec + EnumerateComponentDynamicValues
│   ├── CardComponent.cs                                  # [MODIFIED] Codec
│   ├── CheckBoxComponent.cs                              # [MODIFIED] Codec + EnumerateComponentDynamicValues
│   ├── ChoicePickerComponent.cs                          # [MODIFIED] Codec (3 stale keys removed) + EnumerateComponentDynamicValues
│   ├── ColumnComponent.cs                                # [MODIFIED] Codec
│   ├── DateTimeInputComponent.cs                         # [MODIFIED] Codec (1 stale key removed) + EnumerateComponentDynamicValues
│   ├── DividerComponent.cs                               # [MODIFIED] Codec
│   ├── IconComponent.cs                                  # [MODIFIED] Codec + EnumerateComponentDynamicValues
│   ├── ImageComponent.cs                                 # [MODIFIED] Codec + EnumerateComponentDynamicValues
│   ├── ListComponent.cs                                  # [MODIFIED] Codec (1 stale key removed)
│   ├── ModalComponent.cs                                 # [MODIFIED] Codec (1 stale key removed) + EnumerateAdditionalChildIds
│   ├── RowComponent.cs                                   # [MODIFIED] Codec
│   ├── SliderComponent.cs                                # [MODIFIED] Codec + EnumerateComponentDynamicValues
│   ├── TabsComponent.cs                                  # [MODIFIED] Codec (1 stale key removed) + EnumerateComponentDynamicValues + EnumerateAdditionalChildIds
│   ├── TextComponent.cs                                  # [MODIFIED] Codec + EnumerateComponentDynamicValues
│   ├── TextFieldComponent.cs                             # [MODIFIED] Codec (2 stale keys removed) + EnumerateComponentDynamicValues
│   ├── VideoComponent.cs                                 # [MODIFIED] Codec (1 stale key removed) + EnumerateComponentDynamicValues
│   └── Extensions/
│       └── TableComponent.cs                             # [MODIFIED] Codec + EnumerateComponentDynamicValues (Rows bug fix)
├── Rpc/
│   └── RpcHandler.cs                                     # [MODIFIED] Collapse switch in ValidateComponentBindings to EnumerateDynamicValues()
├── Surfaces/
│   └── Surface.cs                                        # [MODIFIED] Use EnumerateAdditionalChildIds() in GetRootComponents()
└── Validation/
    └── CompositionValidator.cs                           # [MODIFIED] Use EnumerateAdditionalChildIds() in ExtractChildEdges()

tests/
├── A2Ui.TestHelpers/
│   └── BasicCatalogSchemaLoader.cs                       # [NEW] Shared loader for catalogs/basic/v1/catalog.json
├── A2Ui.Core.Tests/
│   └── ComponentCodecAndSchemaGuardTests.cs              # [NEW] Tier 0 Core guards, Table.Rows regression, 10 stale-key tests, Modal/Tabs traversal parity
├── A2Ui.Avalonia.Tests/
│   └── Catalog/CatalogRegistryTests.cs                   # [MODIFIED] Derive Basic Catalog expectations from BasicCatalogSchemaLoader
├── A2Ui.Blazor.Tests/
│   └── BlazorCatalogCompletenessTests.cs                 # [NEW] Assert A2UiBlazorCatalog.CreateDefault().RegisteredTypes == BasicCatalogSchemaLoader
├── A2Ui.Composer.Tests/
│   ├── A2Ui.Composer.Tests.csproj                        # [MODIFIED] Add ProjectReference to A2Ui.TestHelpers
│   └── BasicCatalogComposerDataTests.cs                  # [MODIFIED] Derive expected names/counts (incl. expected.Count + 1) from BasicCatalogSchemaLoader
└── A2Ui.Wasm.E2E.Tests/
    ├── A2Ui.Wasm.E2E.Tests.csproj                        # [MODIFIED] Add ProjectReference to A2Ui.TestHelpers
    └── Suites/
        ├── AvaloniaWasmComposerHostE2eTests.cs           # [MODIFIED] Derive COMPONENT_USAGES expectations from BasicCatalogSchemaLoader
        ├── BlazorWasmComposerHostE2eTests.cs             # [MODIFIED] Derive COMPONENT_USAGES expectations from BasicCatalogSchemaLoader
        └── GitHubPagesStaticSiteE2eTests.cs              # [MODIFIED] Derive COMPONENT_USAGES expectations from BasicCatalogSchemaLoader
```

**Structure Decision**: Reuse the existing solution and project layout with zero new `src/` or `tests/` projects. `ComponentCodec`, `ComponentCodecHelpers`, and `ComponentCodecRegistry` live beside the component records in `src/A2Ui.Core/Components/`, and `BasicCatalogSchemaLoader` lives in the existing shared `tests/A2Ui.TestHelpers/` library.

## Complexity Tracking

No violations — Principles I–VI pass with zero deviations.
