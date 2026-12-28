# Quickstart Validation Guide: Core Component Codec Consolidation and Schema Guards

**Feature**: `specs/006-core-component-codec-and-schema-guards`  
**Date**: 2026-12-28  
**References**: [spec.md](spec.md) · [data-model.md](data-model.md) · [contracts/core-component-codec-and-guards-contract.md](contracts/core-component-codec-and-guards-contract.md)

## Prerequisites

- .NET 11 SDK (`11.0.101` per `global.json`; outputs `net10.0` LTS).
- For full `-E2E -Wasm` verification: `wasm-tools-net10` workload and Playwright Chromium (see `AGENTS.md` §4).

## Targeted Validation Commands

1. **Core codec consolidation, stale-property fixes, `TableComponent.Rows` regression, guards, and 30/30 conformance suites**:
   ```powershell
   dotnet test tests/A2Ui.Core.Tests/A2Ui.Core.Tests.csproj --configuration Release -- --filter-not-trait Category=E2E --ignore-exit-code 8
   ```
   Expected: 100% pass, including `ComponentCodecAndSchemaGuardTests` and all 30 upstream core conformance suites, zero warnings.

2. **Desktop renderer (Avalonia) schema-driven catalog completeness**:
   ```powershell
   dotnet test tests/A2Ui.Avalonia.Tests/A2Ui.Avalonia.Tests.csproj --configuration Release -- --filter-class "*CatalogRegistryTests"
   ```
   Expected: `CatalogRegistry.CreateDefault().RegisteredTypes` matches `BasicCatalogSchemaLoader.ComponentNames` 1:1.

3. **Web renderer (Blazor) schema-driven catalog completeness**:
   ```powershell
   dotnet test tests/A2Ui.Blazor.Tests/A2Ui.Blazor.Tests.csproj --configuration Release -- --filter-class "*BlazorCatalogCompletenessTests"
   ```
   Expected: `A2UiBlazorCatalog.CreateDefault().RegisteredTypes` matches `BasicCatalogSchemaLoader.ComponentNames` 1:1.

4. **Composer default component usages completeness**:
   ```powershell
   dotnet test tests/A2Ui.Composer.Tests/A2Ui.Composer.Tests.csproj --configuration Release -- --filter-class "*BasicCatalogComposerDataTests"
   ```
   Expected: `BasicCatalogComposerData.CreateDefaultComponentUsages().Keys` matches `BasicCatalogSchemaLoader.ComponentNames` 1:1 (including `expected.Count + 1` after custom catalog merge).

5. **Confirm zero hardcoded `18`-component count assertions in `tests/`**:
   ```powershell
   Get-ChildItem -Recurse -Path tests -Filter *.cs | Select-String -Pattern "Assert\.Equal\(18\b|Expected.*18|expectedComponents\s*="
   ```
   Expected: zero matches for Basic Catalog component counts.

6. **Confirm zero edits to read-only upstream files and unchanged package versions**:
   ```powershell
   git diff -- specification/ catalogs/ conformance/ Directory.Build.props src/A2Ui.Composer/A2Ui.Composer.csproj
   ```
   Expected: empty diff.

## Full Milestone Verification Gate

```powershell
# Windows (PowerShell 5.1+)
./tools/verify.ps1 -E2E -Wasm

# Linux / macOS (Bash)
./tools/verify.sh --e2e --wasm
```

Expected: format verification (`A2Ui.slnx` and `A2Ui.Wasm.slnx`), Release builds (`TreatWarningsAsErrors=true`), Tier 0/1 browser-free suites, Tier 2 Blazor Playwright E2E, trimmed Release WASM publishes, and Tier 3 WASM E2E (including schema-driven `AvaloniaWasmComposerHostE2eTests`, `BlazorWasmComposerHostE2eTests`, and `GitHubPagesStaticSiteE2eTests`) all pass with zero warnings.
