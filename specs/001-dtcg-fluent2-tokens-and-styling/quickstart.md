# Quickstart Validation Guide: DTCG Fluent 2 Design Tokens and Replaceable Styling

**Feature**: `001-dtcg-fluent2-tokens-and-styling`  
**Branch**: `feat/milestone-001`  
**Contracts**: [dtcg-token-schema.md](contracts/dtcg-token-schema.md) | [token-taxonomy-and-migration.md](contracts/token-taxonomy-and-migration.md) | [avalonia-options-api.md](contracts/avalonia-options-api.md)

Use this guide after implementation to validate Milestone 1 end-to-end.

---

## Prerequisites

- .NET SDK `11.0.101` (`global.json`, `latestMinor`) — zero Node.js or npm required.
- Playwright Chromium installed once for Tier 2 and Tier 3 E2E runs:
  ```powershell
  pwsh tests/A2Ui.Blazor.E2E.Tests/bin/Release/net10.0/playwright.ps1 install chromium
  pwsh tests/A2Ui.Wasm.E2E.Tests/bin/Release/net10.0/playwright.ps1 install chromium
  ```
- For `-Wasm` / `--wasm` verification: `dotnet workload install wasm-tools-net10`.

---

## 1. Regenerate & Check Design Tokens (Pure .NET)

```powershell
# Write all 4 generated Blazor CSS and Avalonia AXAML token files
dotnet run --project tools/A2Ui.TokenGen/A2Ui.TokenGen.csproj

# Verify byte-for-byte parity without modifying disk (must exit 0)
dotnet run --project tools/A2Ui.TokenGen/A2Ui.TokenGen.csproj -- --check
```

Expected: exits `0` with zero warnings and zero diffs in `git status`.

---

## 2. Targeted Tier 0 / Tier 1 Validation

```powershell
# Drift detection, determinism, fail-fast validation, and contrast unit tests
dotnet test tests/A2Ui.Core.Tests/A2Ui.Core.Tests.csproj --configuration Release -- --filter-query "*Token*"

# Avalonia theme dictionary, nested card, UseDefaultStyles opt-out, and Composer override tests
dotnet test tests/A2Ui.Avalonia.Tests/A2Ui.Avalonia.Tests.csproj --configuration Release -- --filter-query "*DefaultStyles*"

# Blazor CSS layer, theme hook, and token override tests
dotnet test tests/A2Ui.Blazor.Tests/A2Ui.Blazor.Tests.csproj --configuration Release -- --filter-query "*V04WasmReadiness*"

# Composer headless tests (with direct Avalonia.Themes.Fluent reference)
dotnet test tests/A2Ui.Composer.Tests/A2Ui.Composer.Tests.csproj --configuration Release
```

Expected: all tests pass with zero warnings.

---

## 3. Full Repository Verification Gate (Includes Tier 2 & Tier 3 E2E)

```powershell
# Windows
./tools/verify.ps1 -E2E -Wasm

# Linux / macOS
./tools/verify.sh --e2e --wasm
```

This verifies:
- `dotnet format A2Ui.slnx --verify-no-changes` and `dotnet build A2Ui.slnx --configuration Release --tl:off` (zero warnings)
- All Tier 0/1 tests across `A2Ui.slnx` (including token drift, determinism, contrast, `ArchitectureInvariantTests`, Avalonia `UseDefaultStyles` / nested cards / overrides, and Blazor overrides)
- Tier 2 real-browser Playwright + AxeCore E2E tests (`tests/A2Ui.Blazor.E2E.Tests/`): strict CSP with `@import url("./a2ui-tokens.css")`, unlayered consumer override precedence, explicit theme-hook precedence over `prefers-color-scheme: dark`, and WCAG 2.2 AA scans on light & dark modes (including nested cards and all button variants)
- `A2Ui.Wasm.slnx` format check, trimmed publish of both WASM Composer hosts, and Tier 3 multi-origin Playwright E2E tests

---

## 4. Manual Spot Checks

1. Verify zero dangling references to retired `0.4.0` token keys outside `CHANGELOG.md` and `specs/`:
   ```powershell
   Select-String -Path (Get-ChildItem -Path src,tests,samples,docs -Include *.cs,*.razor,*.axaml,*.css,*.html,*.md -Recurse | Where-Object { $_.FullName -notmatch '\\(bin|obj)\\' }) -Pattern "A2UiMonospaceFontFamily|A2UiColorBackgroundBrush|A2UiColorOnBackgroundBrush|A2UiColorPrimaryBrush|--a2ui-color-background\b|--a2ui-color-on-background\b|--a2ui-text-caption-color\b"
   ```
   Expected: zero matches.
2. Verify `src/A2Ui.Avalonia/A2Ui.Avalonia.csproj` contains no `Avalonia.Themes.*` package reference.
3. Verify `Directory.Build.props` still sets `<VersionPrefix>0.4.0</VersionPrefix>` (bump deferred until Milestone `002`).
4. Verify `CHANGELOG.md` contains the unreleased `0.5.0` migration notes and `docs/theming.md` documents all three customization workflows for Blazor and Avalonia.
