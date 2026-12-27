# Quickstart Validation Guide: Milestone 3

**Feature**: `003-composer-gallery-and-highlight-dx` | **Date**: 2026-12-27 | **Plan**: [plan.md](plan.md)

Use these commands to validate Milestone 3 end-to-end against [data-model.md](data-model.md) and `contracts/`.

## Prerequisites

- **.NET SDK**: `11.0.101` (`global.json`, `rollForward: latestMinor`), targeting `net10.0` / `net10.0-browser`.
- **WASM Workload (Tier 3 only)**: `dotnet workload install wasm-tools-net10`
- **Node.js (Layer 4 only; NOT required for `.NET` builds or Tier 0/1/2/3)**: `nvm use` (reads root `.nvmrc`, version `24`, matching `tests/composer-pin.json`).

## 1. Pure-.NET Tier 0/1 Gate (No Node.js Required)

```powershell
# Windows (PowerShell)
./tools/verify.ps1
```

```bash
# Linux / macOS
./tools/verify.sh
```

Expected outcomes:
- `dotnet format A2Ui.slnx --verify-no-changes` passes.
- `dotnet build A2Ui.slnx --configuration Release --tl:off` passes with 0 warnings.
- `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs` confirms `.nvmrc` / `tests/composer-pin.json` / `.github/workflows/composer-nightly.yml` parity, `net10.0` TFMs, zero `Avalonia.Themes.*` in shipped Avalonia libraries, zero Blazor CSP violations, zero `#if BROWSER` in shared rendering, and `lock-step:a2ui` vs. preview Composer boundaries.
- `tests/A2Ui.Composer.Tests/` confirms:
  - `BasicCatalogComposerData` returns all 18 Basic Catalog `v1` usages, 5 curated demos, and non-mutating additive custom `@catalogId` merging.
  - `AddA2UiComposer` defaults `SupportsHighlight = false`; `AddA2UiComposerBlazor` and `AddA2UiComposerAvalonia` default `SupportsHighlight = true` (overridable to `false`).
  - `HIGHLIGHT_COMPONENT` lifecycle (set, move, label, clear, surface removal/replacement, unknown target) passes in both bUnit and headless Avalonia hosts.
  - `ComposerThemePresetParser` handles missing, mixed-case, duplicate, and unknown `?preset=` values while preserving `?origin=...`.

## 2. Tier 3 Trimmed WASM Hosts + Playwright E2E

```powershell
# Windows (PowerShell)
./tools/verify.ps1 -Wasm
```

```bash
# Linux / macOS
./tools/verify.sh --wasm
```

*(Add `-E2E` / `--e2e` if any shared `A2Ui.Blazor` UI files are modified.)*

Expected outcomes:
- `A2Ui.Wasm.slnx` format check passes.
- Both `A2Ui.Blazor.Composer.Host` (`net10.0`) and `A2Ui.Avalonia.Composer.Host` (`net10.0-browser`) publish cleanly with `PublishTrimmed=true` / `TrimMode=full`.
- `tests/A2Ui.Wasm.E2E.Tests/` confirms:
  - `RENDERER_READY` advertises `supportsHighlight: true`.
  - `GET_COMPONENT_USAGES` returns all 18 Basic Catalog `v1` components; `GET_DEMOS` returns all 5 curated demos.
  - `HIGHLIGHT_COMPONENT` highlights/moves/clears cleanly with 0 CSP violations and 0 page/console errors.
  - `?preset=fluent2` (and omitted/unknown) sets `data-a2ui-preset="fluent2"` without loading `a2ui-composer.css` on Blazor; `?preset=composer` sets `data-a2ui-preset="composer"` and applies Composer parity orthogonally to `SET_THEME` (`light`/`dark`).
  - Compressed first-load transfer stays within `< 2,240,049` bytes (Blazor) and `< 5,423,711` bytes (Avalonia).

## 3. Optional Layer 4 Real A2UI Composer Check (Pinned Commit)

```bash
nvm use
node tools/verify-real-composer.mjs \
  <composer-dist>/browser \
  samples/A2Ui.Blazor.Composer.Host/bin/Release/net10.0/publish/wwwroot \
  samples/A2Ui.Avalonia.Composer.Host/bin/Release/net10.0-browser/publish/wwwroot
```

Expected outcomes:
- Both Blazor and Avalonia renderers pass Demos (`"Interactive Button"`, `"Profile Form"`, plus expanded demos), Gallery (18/18 usages), and `SET_THEME` toggle against pinned `a2ui-project/composer` (`00a78e471b002deb2c9fa6a4e3e8fdc3db7deeee`) with zero errors.
- Manual Chromium check confirms Chrome 142+ Local Network Access prompt behavior documented in `docs/composer-dx.md`.
