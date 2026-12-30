# Visual QA, Behavioral Parity, and Showcase Screenshots

This guide documents maintainer and UI-contributor workflows for token coverage, two-suite blind behavioral parity, real-Skia visual testing, cached before/after visual diffs, and regenerating the curated screenshots under `site/images/`.

For contributor setup, verification gates, and pull request rules, see [`../CONTRIBUTING.md`](../CONTRIBUTING.md). For design token definitions and theme customization, see [`theming.md`](theming.md).

---

## 1. Visual Verification, QA Invariants & Cached Before/After Diff

- **Unused-token invariant (`tests/A2Ui.Core.Tests/UnusedTokenInvariantTests.cs`):** Fails Tier 0 if any emitted Avalonia (`67` keys: `57` wired + `10` allowlisted) or Blazor (`71` keys: `69` wired + `2` allowlisted) token is unused without an explicit allowlist entry or if any allowlist entry goes stale:
  - Avalonia allowlisted (`10` keys): `A2UiColorShadowCardBrush`, `A2UiColorShadowModalBrush`, `A2UiColorOverlayBackdropBrush`, `A2UiFontFamilyBase`, `A2UiStrokeWidthFocus`, `A2UiFocusOffset`, `A2UiSpaceXl`, `A2UiColorFgSecondaryBrush`, `A2UiFontWeightMedium`, `A2UiFontWeightRegular`.
  - Blazor palette-only allowlisted (`2` keys): `--a2ui-color-fg-secondary`, `--a2ui-space-xl`.
- **Two-suite blind behavioral parity (`tests/A2Ui.Renderer.ContractTests/Behaviors/basic-catalog-behaviors.json`):**
  - **Suite 1 (Layer 4, Node + Playwright):** `tools/verify-behavioral-parity.mjs` compares pinned upstream Angular (`ng-basic-catalog`) against the published Blazor WASM Composer host (plus `RENDER_SUCCESS`/`SURFACE_RESIZE` checks on Avalonia WASM) for every scenario with `upstreamCompatible: true`.
  - **Suite 2 (Tier 1/2, pure `.NET`):** `BasicCatalogBehavioralParityContractSuite` executes 100% of scenarios (including `upstreamCompatible: false` `@checks` validation scenarios) identically against both Blazor (bUnit) and Avalonia (`AvaloniaHeadlessTestDriver`). Note: `disabled-controls` disables the button via failing `@checks` because Basic Catalog `v1` has no `disabled` property on input controls.
- **Expanded 10-scenario visual showcase (`ThemeShowcaseMatrix.cs`):** Covers `kitchen-sink`, `nested-cards`, `button-variants`, `validation-callouts`, `forms`, `icons-dark`, `media-variants`, `markdown`, `tabs-layout-dividers`, and `disabled-controls` (`120` PNGs total: `80` Avalonia across `FluentTheme`/`Fluent2Theme` × `fluent2`/`composer` × `light`/`dark`, plus `40` Blazor across `fluent2`/`composer` × `light`/`dark`).
- **Isolated Avalonia Skia visual suite (`tests/A2Ui.Avalonia.VisualTests/`):** Runs real Skia rasterization (`UseSkia()`, `UseHeadlessDrawing = false`, `WithInterFont()`) tagged `[Trait("Category", "Visual")]`, excluded from default Tier 0/1 runs and invoked via `pwsh -NoProfile -File tools/verify.ps1 -Visual` or `bash tools/verify.sh --visual`.
- **Cached same-OS visual diff (`tools/visual-diff.{ps1,sh}` + `tools/A2Ui.VisualDiff/`):** Emits a self-contained HTML report (`.visual-cache/report/index.html`) using a single warm reusable git worktree at `.visual-cache/worktree/`. Supports `-Base`/`--base <ref>`, `-Renderer`/`--renderer auto|avalonia|blazor|all`, `-Filter`/`--filter <pattern>`, `-FailOnDiff`/`--fail-on-diff`, `-RefreshBase`/`--refresh-base`, and `-Out`/`--out <path>`.

```powershell
# PowerShell 7+ (pwsh)
pwsh -NoProfile -File tools/visual-diff.ps1 -Base HEAD -Renderer all -FailOnDiff
```

```bash
# Bash (macOS / Linux)
bash tools/visual-diff.sh --base HEAD --renderer all --fail-on-diff
```

---

## 2. Regenerating the 4 Curated Showcase Screenshots (`site/images/`)

Only 4 curated `forms` PNGs (`<= 150 KiB` each) are committed under `site/images/` and reused by `README.md`, `docs/theming.md`, and `site/index.html`. Regenerate them deterministically from raw showcase captures:

```powershell
# PowerShell 7+ (pwsh) — requires Release builds of VisualTests, Blazor.E2E.Tests, and VisualDiff
$rawDir = Join-Path $PWD '.visual-cache\raw-showcase'
New-Item -ItemType Directory -Path $rawDir -Force | Out-Null
$env:A2UI_VISUAL_CAPTURE_DIR = $rawDir
$env:A2UI_VISUAL_FILTER = 'forms'

dotnet test tests/A2Ui.Avalonia.VisualTests/A2Ui.Avalonia.VisualTests.csproj --configuration Release --no-build -- --filter-trait Layer=VisualCapture
dotnet test tests/A2Ui.Blazor.E2E.Tests/A2Ui.Blazor.E2E.Tests.csproj --configuration Release --no-build -- --filter-trait Layer=VisualCapture

Remove-Item Env:A2UI_VISUAL_CAPTURE_DIR, Env:A2UI_VISUAL_FILTER

dotnet run --no-build --configuration Release --project tools/A2Ui.VisualDiff/A2Ui.VisualDiff.csproj -- frame --input "$rawDir\blazor-web-fluent2-light-forms.png" --output site/images/blazor-fluent2-light-forms.png --padding 24 --max-bytes 153600
dotnet run --no-build --configuration Release --project tools/A2Ui.VisualDiff/A2Ui.VisualDiff.csproj -- frame --input "$rawDir\avalonia-fluent2-fluent2-light-forms.png" --output site/images/avalonia-fluent2-light-forms.png --padding 24 --max-bytes 153600
dotnet run --no-build --configuration Release --project tools/A2Ui.VisualDiff/A2Ui.VisualDiff.csproj -- frame --input "$rawDir\blazor-web-composer-dark-forms.png" --output site/images/blazor-composer-dark-forms.png --padding 24 --max-bytes 153600
dotnet run --no-build --configuration Release --project tools/A2Ui.VisualDiff/A2Ui.VisualDiff.csproj -- frame --input "$rawDir\avalonia-fluent2-composer-dark-forms.png" --output site/images/avalonia-composer-dark-forms.png --padding 24 --max-bytes 153600
```

```bash
# Bash (macOS / Linux)
raw_dir="$PWD/.visual-cache/raw-showcase"
mkdir -p "$raw_dir"
A2UI_VISUAL_CAPTURE_DIR="$raw_dir" A2UI_VISUAL_FILTER=forms dotnet test tests/A2Ui.Avalonia.VisualTests/A2Ui.Avalonia.VisualTests.csproj --configuration Release --no-build -- --filter-trait Layer=VisualCapture
A2UI_VISUAL_CAPTURE_DIR="$raw_dir" A2UI_VISUAL_FILTER=forms dotnet test tests/A2Ui.Blazor.E2E.Tests/A2Ui.Blazor.E2E.Tests.csproj --configuration Release --no-build -- --filter-trait Layer=VisualCapture

dotnet run --no-build --configuration Release --project tools/A2Ui.VisualDiff/A2Ui.VisualDiff.csproj -- frame --input "$raw_dir/blazor-web-fluent2-light-forms.png" --output site/images/blazor-fluent2-light-forms.png --padding 24 --max-bytes 153600
dotnet run --no-build --configuration Release --project tools/A2Ui.VisualDiff/A2Ui.VisualDiff.csproj -- frame --input "$raw_dir/avalonia-fluent2-fluent2-light-forms.png" --output site/images/avalonia-fluent2-light-forms.png --padding 24 --max-bytes 153600
dotnet run --no-build --configuration Release --project tools/A2Ui.VisualDiff/A2Ui.VisualDiff.csproj -- frame --input "$raw_dir/blazor-web-composer-dark-forms.png" --output site/images/blazor-composer-dark-forms.png --padding 24 --max-bytes 153600
dotnet run --no-build --configuration Release --project tools/A2Ui.VisualDiff/A2Ui.VisualDiff.csproj -- frame --input "$raw_dir/avalonia-fluent2-composer-dark-forms.png" --output site/images/avalonia-composer-dark-forms.png --padding 24 --max-bytes 153600
```
