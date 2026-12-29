# Quickstart Validation Guide: Visual Design Parity and Theme Alignment (Milestone `009`)

This guide validates Milestone `009` end-to-end across Blazor, Avalonia (`FluentTheme` & `Fluent2Theme`), Composer WASM hosts, and `lock-step:a2ui` `0.8.0` packaging. See [data-model.md](data-model.md) and [contracts/](contracts/) for exact contracts.

## Prerequisites

- `.NET SDK 11.0.101` (`global.json`, targeting `net10.0` / `net10.0-browser`)
- `wasm-tools-net10` workload (for `A2Ui.Wasm.slnx` publishes)
- Playwright Chromium installed once for Tier 2 / Tier 3 E2E projects

## 1. Full Verification Gate (Format, Build, Tier 0/1, Tier 2 Visual & E2E, Tier 3 WASM)

```powershell
# PowerShell
pwsh tools/verify.ps1 -E2E -Visual -Wasm
```

```bash
# Bash
bash tools/verify.sh --e2e --visual --wasm
```

**Expected outcomes**:
- `0` compiler, analyzer, XML doc, IL/trimming, or formatter warnings (`Release` with `TreatWarningsAsErrors=true`).
- `tests/A2Ui.Core.Tests/` passes including `ArchitectureInvariantTests` (zero upstream edits, zero CSP violations, zero `Avalonia.Themes.*` in `src/`, zero SpecKit IDs in source comments), `DesignTokenContrastTests` (`76` WCAG 2.2 AA pairs), and `UnusedTokenInvariantTests` (`67` Avalonia = `57` wired + `10` allowlisted; `71` Blazor = `69` wired + `2` allowlisted).
- `tests/A2Ui.Avalonia.VisualTests/` passes `80` showcase capture cells (`2 hosts × 2 presets × 2 modes × 10 scenarios`) with `0` skipped tests.
- `tests/A2Ui.Blazor.E2E.Tests/` passes with `0` WCAG 2.2 AA `AxeCore` violations, `0` strict-CSP violations, and `0` `#000000` dark-mode SVG icons.
- `tests/A2Ui.Wasm.E2E.Tests/` passes within Layer 3 Brotli budgets (`< 2,240,049` B Blazor, `< 5,423,711` B Avalonia) and GitHub Pages Gzip budgets.

## 2. Targeted Visual Showcase & Before/After Visual Diff Checks

```powershell
# Clean-tree self-check (after commit or with -RefreshBase): expect 0.00% diff on all 120 PNGs
pwsh tools/visual-diff.ps1 -Base HEAD -Renderer all -FailOnDiff

# Single-category filter check (example: forms)
pwsh tools/visual-diff.ps1 -Base HEAD -Renderer all -Filter forms
```

**Expected outcomes**:
- `0.00%` changed pixels across unchanged scenarios on the same OS.
- `> 0%` changed pixels when mutating a single token (e.g., primary accent or card corner radius) on both Avalonia and Blazor.
- Zero PNG binaries tracked by git (`git status --short` clean of `*.png`).

## 3. Targeted Test Runs During Vertical Slices

```bash
# Blazor unit & contract tests (US1)
dotnet test tests/A2Ui.Blazor.Tests/A2Ui.Blazor.Tests.csproj --configuration Release --no-build -- --ignore-exit-code 8

# Avalonia unit, dual-theme & contract tests (US2–US4)
dotnet test tests/A2Ui.Avalonia.Tests/A2Ui.Avalonia.Tests.csproj --configuration Release --no-build -- --ignore-exit-code 8

# Avalonia real-Skia visual suite (US2–US5)
dotnet test tests/A2Ui.Avalonia.VisualTests/A2Ui.Avalonia.VisualTests.csproj --configuration Release --no-build -- --filter-trait Category=Visual

# Blazor Composer & Showcase capture E2E (US1, US5)
dotnet test tests/A2Ui.Blazor.E2E.Tests/A2Ui.Blazor.E2E.Tests.csproj --configuration Release --no-build -- --filter-trait Category=E2E

# Composer host resize ratchet regression (FR-007)
dotnet test tests/A2Ui.Composer.Tests/A2Ui.Composer.Tests.csproj --configuration Release --no-build -- --ignore-exit-code 8
```

## 4. Two-Suite Transitive Blind Behavioral Parity

See [contracts/behavioral-parity-suites.md](contracts/behavioral-parity-suites.md) and [data-model.md](data-model.md) §9.

```powershell
# Suite 2 (Tier 1/2, pure .NET, Node-free — Blazor vs Avalonia, 100% of scenarios incl. @checks)
dotnet test tests/A2Ui.Avalonia.Tests/A2Ui.Avalonia.Tests.csproj --configuration Release --no-build -- --filter-query "/*/*/*/*BasicCatalogBehavioralParity*"
dotnet test tests/A2Ui.Blazor.Tests/A2Ui.Blazor.Tests.csproj --configuration Release --no-build -- --filter-query "/*/*/*/*BasicCatalogBehavioralParity*"

# Suite 1 (Layer 4, Node + Playwright — Upstream Angular vs Blazor WASM, upstreamCompatible subset)
node tools/verify-behavioral-parity.mjs `
  .composer-src/shell/dist/a2ui-composer/browser `
  samples/A2Ui.Blazor.Composer.Host/bin/Release/net10.0/publish/wwwroot `
  samples/A2Ui.Avalonia.Composer.Host/bin/Release/net10.0-browser/publish/wwwroot
```

## 5. `0.8.0` Lock-Step Packaging & Real-Composer Smoke Check

```powershell
# Verify 5 lock-step:a2ui packages pack at 0.8.0 with exact [version] pins
# and 3 preview Composer packages stay independent at 0.2.0-preview.1
pwsh tools/pack.ps1 -Local

# Optional: verify against pinned real a2ui-project/composer (Node 24 via .nvmrc)
node tools/verify-real-composer.mjs
```

> **Note on 4-way audit refresh**: `VisualAuditRunner` is not a tracked tool in `tools/`. After Phase 8 verification, run an untracked local Playwright capture into gitignored `.visual-cache/audit/` to inspect updated side-by-side renders against upstream Angular/React without committing PNGs.

## 6. Manual Checklist

- Confirm `git diff --name-only` shows `0` edits under `specification/`, `catalogs/basic/v1/`, or `conformance/` and `0` edits to `tests/composer-pin.json`.
- Confirm `docs/theming.md` documents `Inter` vs. `Segoe UI`/`system-ui`, upright muted `caption`, no bundled emoji fonts in `Blazejewicz.A2Ui.Avalonia`, scoped `FluentTheme`/`Fluent2Theme` resource keys, breaking `0.8.0` removal of non-standard `danger` button tokens (`color.danger.bg`/`bg-hover`/`fg`), consumer custom-token/custom-variant passthrough guide (e.g., `"secondary"`), and upstream `@checks` alignment.
- Confirm `CHANGELOG.md` records `0.8.0` and `Directory.Build.props` sets `<VersionPrefix>0.8.0</VersionPrefix>`.
