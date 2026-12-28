# Quickstart Validation Guide: Upstream Conformance 30/30 & Custom @catalogId DX

**Feature**: `005-conformance-30-and-custom-catalog-dx` | **Date**: 2026-12-28 | **Spec**: [spec.md](spec.md)

Use this guide to validate Milestone 5 end-to-end against [data-model.md](data-model.md) and [contracts/](contracts/).

## Prerequisites

- .NET SDK `11.0.101` (`global.json`, outputting `net10.0` / `net10.0-browser`)
- `wasm-tools-net10` workload (`dotnet workload install wasm-tools-net10`)
- Chromium installed for Playwright E2E tests (see `AGENTS.md` §4)
- Optional (manual only, never required by `tools/verify.*`): external `a2ui` CLI validator

## 1. Upstream Specification Sync Audit

Run the 9-path upstream sync routine from `.agents/skills/sync-upstream-specs/SKILL.md`:

- **Expected result**: Either zero diffs (clean no-op past `a2ui-project/a2ui@dcc9f182`) or verbatim upstream deltas recorded with the new commit SHA in `CHANGELOG.md` and zero manual edits to read-only upstream files.

## 2. Core Conformance 30/30 & Completeness Guard (Tier 0/1)

```powershell
# Windows PowerShell
dotnet test tests/A2Ui.Core.Tests/A2Ui.Core.Tests.csproj --configuration Release -- --filter-class "*ConformanceDataModelTests*"
dotnet test tests/A2Ui.Core.Tests/A2Ui.Core.Tests.csproj --configuration Release -- --filter-class "*ConformanceAdapterTests*"
dotnet test tests/A2Ui.Core.Tests/A2Ui.Core.Tests.csproj --configuration Release -- --filter-class "*ArchitectureInvariantTests*"
```

- **Expected result**: All 52 `data_model.yaml` cases pass, all 22 `adapter_conformance.yaml` cases pass, and `ArchitectureInvariantTests.ConformanceCoreSuites_AllYamlFilesAreWiredToTestRunners` confirms 100% (30/30 at baseline + any synced additions) of `conformance/core/*.yaml` files are wired with zero stale references.

## 3. Cross-Renderer Adapter Parity & Custom `@catalogId` Contract Tests

```powershell
dotnet test tests/A2Ui.Avalonia.Tests/A2Ui.Avalonia.Tests.csproj --configuration Release
dotnet test tests/A2Ui.Blazor.Tests/A2Ui.Blazor.Tests.csproj --configuration Release
```

- **Expected result**: Both Avalonia and Blazor pass `AdapterConformanceParityContractSuite` and `CustomCatalogContractSuite` (`MetricCard` + `RatingBar` on mixed `v1.0` surfaces, dynamic binding updates, interactive selection, accessibility attributes, and negative rejection of unregistered `@catalogId`, unknown component in registered catalog, and protocol version mismatch). Blazor rendered markup contains zero inline `style="..."` and zero `MarkupString`.

## 4. Composer Custom Catalog Host Integration (Blazor & Avalonia)

```powershell
dotnet test tests/A2Ui.Composer.Tests/A2Ui.Composer.Tests.csproj --configuration Release
```

- **Expected result**: `CustomCatalogComposerTests` verifies `SampleCustomCatalogComposerData.MergeSampleCustomCatalog` preserves all 18 Basic Catalog `v1` usages, discloses the custom `catalog.json` schema in `GET_CATALOG`, and renders a mixed Basic + custom `v1.0` surface in both Blazor (`bUnit`) and Avalonia (`Headless`) `A2UiComposerHost` controls without throwing `A2UiCatalogException`.

## 5. Full Verification Gate & Package Train Inspection

```powershell
# Windows PowerShell
.\tools\verify.ps1 -E2E -Wasm
```

```bash
# Bash
./tools/verify.sh --e2e --wasm
./tools/pack.sh
```

- **Expected result**:
  - Zero formatting, compiler, analyzer, documentation, or IL/trimming warnings across `A2Ui.slnx` (23 projects) and `A2Ui.Wasm.slnx` (9 projects).
  - Tier 0/1, Tier 2 Blazor Playwright E2E, trimmed WASM publishes, and Tier 3 WASM E2E all pass with zero CSP violations.
  - Packed `lock-step:a2ui` `.nupkg` artifacts version together at `0.6.0-*`, omit any `MetricCard` / `RatingBar` sample types or assets, and leave `A2Ui.Composer*` outside `lock-step:a2ui` at `0.2.0-preview.1`.
  - Root `README.md` links directly to `docs/custom-catalogs.md`, accurately lists conformance coverage, and (along with `AGENTS.md` §3–4) defers live project counts/inventories to `A2Ui.slnx` and `A2Ui.Wasm.slnx`.
