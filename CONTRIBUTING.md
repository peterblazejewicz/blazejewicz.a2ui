# Contributing to Blazejewicz.A2Ui

Thank you for contributing to `Blazejewicz.A2Ui`. This guide covers local prerequisites, verification gates, repository layout, tooling, visual QA, and pull request expectations.

For consumer installation and usage, start with [`README.md`](README.md) and [`docs/getting-started.md`](docs/getting-started.md).

---

## 1. Prerequisites

| Tool | Required For | Version / Notes |
|---|---|---|
| .NET SDK | Building & testing `A2Ui.slnx` | `11.0.101` (pinned in `global.json`; outputs `net10.0` LTS exclusively) |
| Shell | Running helper scripts | PowerShell 7+ (`pwsh`), Windows PowerShell 5.1+ (`powershell`), or Bash (macOS / Linux) |
| `wasm-tools-net10` | `A2Ui.Wasm.slnx` / `A2Ui.Avalonia.Composer.Host` | Optional: `dotnet workload install wasm-tools-net10` |
| Node.js + Corepack | Local real A2UI Composer & Pages Composer bundling | Optional: Node `24` (pinned in `.nvmrc`) |
| Playwright Chromium | Tier 2/3 real-browser E2E tests | Optional: install once per test project (see below) |

All core builds, `tools/A2Ui.TokenGen`, and Tier 0/1 tests require zero Node.js dependency and zero network access after restore.

---

## 2. Quick Verification (Run First)

Use the single-command verification gate from the repository root:

```powershell
# PowerShell 7+ (pwsh)
pwsh -NoProfile -File tools/verify.ps1

# Windows PowerShell 5.1+
powershell -NoProfile -File tools/verify.ps1

# Optional flags: -Visual (Avalonia Skia), -E2E (Blazor Playwright), -Wasm (WASM hosts & Tier 3 E2E)
pwsh -NoProfile -File tools/verify.ps1 -E2E -Visual -Wasm
```

```bash
# Bash (macOS / Linux)
bash tools/verify.sh

# Optional flags: --visual, --e2e, --wasm
bash tools/verify.sh --e2e --visual --wasm
```

`verify.{ps1,sh}` runs:

1. `dotnet format A2Ui.slnx --verify-no-changes`
2. `dotnet build A2Ui.slnx --configuration Release --tl:off` (enforces `TreatWarningsAsErrors=true`, `EnforceCodeStyleInBuild=true`, and XML docs on all 8 `src/` libraries)
3. Tier 0 + Tier 1 browser-free tests (`--filter-not-trait Category=E2E --filter-not-trait Category=Visual --ignore-exit-code 8`)
4. Optional Tier 2 Avalonia Skia visual tests (`-Visual` / `--visual`)
5. Optional Tier 2 Blazor Playwright E2E tests (`-E2E` / `--e2e`)
6. Optional `A2Ui.Wasm.slnx` format check, trimmed WASM Composer host publishes, and Tier 3 multi-origin Playwright E2E tests (`-Wasm` / `--wasm`, excluding `Layer=PagesStaticSite`; see `docs/composer-dx.md` for local Pages static-site assembly and `Layer=PagesStaticSite` smoke checks)

Install Playwright Chromium once before running `-E2E` or `-Wasm` for the first time:

```powershell
# PowerShell (pwsh)
pwsh tests/A2Ui.Blazor.E2E.Tests/bin/Release/net10.0/playwright.ps1 install chromium
pwsh tests/A2Ui.Wasm.E2E.Tests/bin/Release/net10.0/playwright.ps1 install chromium
```

```bash
# Bash (requires pwsh on PATH)
pwsh tests/A2Ui.Blazor.E2E.Tests/bin/Release/net10.0/playwright.ps1 install chromium
pwsh tests/A2Ui.Wasm.E2E.Tests/bin/Release/net10.0/playwright.ps1 install chromium
```

---

## 3. Repository Map

Live project inventories and counts are owned exclusively by [`A2Ui.slnx`](A2Ui.slnx) and [`A2Ui.Wasm.slnx`](A2Ui.Wasm.slnx).

* `src/` — Packable, NativeAOT-compatible `net10.0` library packages (`lock-step:a2ui` train plus preview `A2Ui.Composer*` bridge packages).
* `samples/` — Desktop and web sample apps, shared corpus/snippet library, custom catalog dogfood sample, and standalone WASM Composer hosts.
* `tests/` — Tier 0/1 unit and contract suites, Avalonia Skia visual tests, Playwright E2E suites, and shared non-test helpers.
* `tools/` — Cross-platform verification, packaging, token generation, visual diff/framing, local Composer proxy, and Pages assembly tooling.
* `docs/` — Architecture reference, onboarding tutorial, theming, custom catalogs, and Composer DX guides.
* `specification/`, `catalogs/basic/v1/`, `conformance/` — Read-only upstream A2UI reference schemas, catalogs, and conformance suites (never edit directly).

---

## 4. `tools/` Script Index

| Tool / Script | Purpose |
|---|---|
| `tools/verify.{ps1,sh}` | Single-command verification gate (format, Release build, Tier 0/1, optional `-Visual`/`-E2E`/`-Wasm`). |
| `tools/pack.{ps1,sh}` | Packs the 5 `lock-step:a2ui` packages with `.nuspec` train/pin checks (`-Local`/`--local` for `artifacts/local-feed`). |
| `tools/visual-diff.{ps1,sh}` | Cached same-OS before/after visual diff wrapper using a warm git worktree under `.visual-cache/`. |
| `tools/assemble-pages.{ps1,sh}` | Assembles the static GitHub Pages showcase bundle (`_site/`), copying `site/images/` and locking origin allowlists. |
| `tools/A2Ui.TokenGen/` | Zero-dependency pure-.NET DTCG `2025.10` token generator (`--check`, `--watch`, `--root`). |
| `tools/A2Ui.VisualDiff/` | Pure-.NET SkiaSharp PNG pixel-diff CLI, HTML report generator, and `frame` subcommand. |
| `tools/composer-dev.mjs` | Single-origin local dev proxy for previewing both renderers in pinned `a2ui-project/composer` (Node `24`). |
| `tools/verify-real-composer.mjs` | Layer 4 headless Chromium verification against pinned upstream `a2ui-project/composer` (Node `24`). |
| `tools/verify-behavioral-parity.mjs` | Layer 4 blind behavioral parity check comparing Angular `ng-basic-catalog` with published WASM hosts (Node `24`). |

**Optional git hook:** Enable `.githooks/pre-commit` per clone with `git config core.hooksPath .githooks` to block commits when a staged build input also has unstaged working-tree edits.

---

## 5. Visual Verification, QA Invariants & Cached Before/After Diff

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

## 6. Regenerating the 4 Curated Showcase Screenshots (`site/images/`)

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

---

## 7. Engineering Standards & Pull Requests

* Follow [`.specify/memory/constitution.md`](.specify/memory/constitution.md) and [`AGENTS.md`](AGENTS.md) for upstream protocol authority, NativeAOT/browser portability, strict Blazor CSP (zero `MarkupString`, zero inline styles), package train discipline (`lock-step:a2ui` vs. independent preview Composer packages), and zero decorative emojis.
* Declare all NuGet package versions in `Directory.Packages.props` (Central Package Management).
* Do not edit read-only upstream trees (`specification/`, `catalogs/basic/v1/`, `conformance/`) or root `LICENSE`.
* Do not reference planning IDs (`FR-nnn`, `SC-nnn`, `US<n>`, `T001`, `research.md`, `plan.md`, `tasks.md`) in C#, Razor, or JS comments.
* Run `tools/verify.{ps1,sh}` (adding `-Visual`, `-E2E`, and/or `-Wasm` for touched layers) before opening a pull request.
