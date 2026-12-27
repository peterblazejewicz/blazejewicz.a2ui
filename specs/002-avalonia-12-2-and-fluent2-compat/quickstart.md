# Quickstart Validation Guide: Avalonia 12.2 Upgrade, Fluent2 Compatibility, and Gallery Theme Toggles

**Feature**: `002-avalonia-12-2-and-fluent2-compat`  
**Date**: 2026-12-27  
**References**: [plan.md](plan.md) · [data-model.md](data-model.md) · [contracts/](contracts/)

---

## Prerequisites

- .NET SDK `11.0.101` (`global.json`; outputs `net10.0` / `net10.0-browser`)
- `wasm-tools-net10` workload installed (`dotnet workload install wasm-tools-net10`)
- Playwright Chromium installed for E2E suites:
  ```powershell
  pwsh tests/A2Ui.Blazor.E2E.Tests/bin/Release/net10.0/playwright.ps1 install chromium
  pwsh tests/A2Ui.Wasm.E2E.Tests/bin/Release/net10.0/playwright.ps1 install chromium
  ```

---

## Validation Scenarios

### 1. Full Multi-Tier Gate (SC-001, SC-002, SC-003, SC-004)

Run the repository's single-command verification gate across formatting, Release build, Tier 0/1 browser-free tests, Tier 2 Blazor Playwright + AxeCore E2E, trimmed WASM publish, and Tier 3 WASM E2E:

```powershell
# Windows (PowerShell)
./tools/verify.ps1 -E2E -Wasm
```

```bash
# Linux / macOS
./tools/verify.sh --e2e --wasm
```

**Expected outcome**: Zero format diffs, zero compiler/analyzer/trimming warnings, all Tier 0/1/2/3 tests pass, and `AvaloniaWasmComposerHostE2eTests` prints compressed first-load bytes under `5,423,711` bytes.

### 2. Debug Diagnostics Compatibility Check (Platform Assumption)

Verify `AvaloniaUI.DiagnosticsSupport` `2.2.3` compiles cleanly with Avalonia `12.2.2` in Debug builds:

```powershell
dotnet build samples/A2Ui.Avalonia.Gallery/A2Ui.Avalonia.Gallery.csproj --configuration Debug
dotnet build samples/A2Ui.Avalonia.Shell/A2Ui.Avalonia.Shell.csproj --configuration Debug
```

**Expected outcome**: Both Debug builds succeed with zero warnings.

### 3. DTCG Token Drift & Architecture Invariants (FR-002, FR-003, FR-005, FR-010)

```powershell
dotnet run --project tools/A2Ui.TokenGen/A2Ui.TokenGen.csproj -- --check
dotnet test tests/A2Ui.Core.Tests/A2Ui.Core.Tests.csproj --configuration Release --no-build -- --filter-class "*ArchitectureInvariantTests*"
dotnet test tests/A2Ui.Core.Tests/A2Ui.Core.Tests.csproj --configuration Release --no-build -- --filter-class "*DesignTokenTests*"
```

**Expected outcome**: Exit code `0`; zero drift between `tokens/*.tokens.json` and generated CSS/AXAML; zero `Avalonia.Themes.*` references in `src/A2Ui.Avalonia` or `src/A2Ui.Composer.Avalonia`; `lock-step:a2ui` vs. preview Composer boundaries pass.

### 4. Interactive Gallery Light/Dark Manual Spot-Check (SC-004)

```powershell
# Desktop Gallery (starts in Light mode; click header toggle to inspect Dark mode across 79 examples)
dotnet run --project samples/A2Ui.Avalonia.Gallery/A2Ui.Avalonia.Gallery.csproj --configuration Release

# Web Gallery (test /server, /wasm, /auto; starts Light, toggles Dark, resets to Light on route change/reload)
dotnet run --project samples/A2Ui.Blazor.Gallery/A2Ui.Blazor.Gallery.csproj --configuration Release
```

**Expected outcome**: Both galleries launch in `Light` mode, switch both chrome and rendered `A2UiSurface` in one click to `Dark` mode and back with legible contrast, and Blazor resets to `Light` on navigation/reload with zero browser console or CSP errors.

### 5. `0.5.0` Release Train Verification (SC-005)

Verify `Directory.Build.props` `<VersionPrefix>` is `0.5.0`, the 3 preview Composer `.csproj` files keep `<VersionPrefix>0.1.0</VersionPrefix>` without `<LockStepTrain>`, `CHANGELOG.md` documents `## [0.5.0]` combining Milestones 1 and 2 (including per-sample `<Fluent2Theme/>` adoption/fallback outcomes), and `README.md` / `AGENTS.md` active references report Avalonia `12.2.2`.
