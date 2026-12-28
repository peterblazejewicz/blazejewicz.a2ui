# Contract: Visual Diff CLI, Capture Hooks, and Theme Showcase Matrix

**Feature**: `008-theming-parity-and-visual-diff` | **Date**: 2026-12-28 | **Spec**: [spec.md](../spec.md)

---

## 1. Capture Environment Variables (Test Runners)

Both `tests/A2Ui.Avalonia.VisualTests/ThemeShowcaseCaptureTests.cs` and `tests/A2Ui.Blazor.E2E.Tests/Suites/ThemeShowcaseCaptureE2eTests.cs` are tagged with `[Trait("Category", "Visual")]` and `[Trait("Layer", "VisualCapture")]` (and **no** `Category=E2E`), so both are automatically excluded from Tier 0/1 (`--filter-not-trait Category=E2E --filter-not-trait Category=Visual`) and Tier 2 Blazor E2E (`--filter-trait Category=E2E`). `tools/visual-diff` invokes them with `--filter-trait Layer=VisualCapture` and the environment variables below, while `tools/verify -Visual` runs `A2Ui.Avalonia.VisualTests` without writing PNGs when `A2UI_VISUAL_CAPTURE_DIR` is unset:

| Env Variable | Purpose | Behavior When Unset |
|---|---|---|
| `A2UI_VISUAL_CAPTURE_DIR` | Output directory for captured `<scenarioId>.png` files. | Capture tests skip cleanly (or return without writing files); normal smoke/Axe tests run as usual. |
| `A2UI_VISUAL_FILTER` | Optional case-insensitive substring filter matched against `<scenarioId>` (e.g., `kitchen-sink`, `validation-callouts`, `composer-dark`). | Captures all scenarios for that renderer. |

**Capture determinism guarantees**:
- Viewport / Window size: `1024×900` baseline (`DeviceScaleFactor = 1`).
- Blazor: `ReducedMotion = ReducedMotion.Reduce`, `Animations = ScreenshotAnimations.Disabled`, awaits `document.fonts.ready` + `WaitForRenderSettleAsync` (2× `requestAnimationFrame`), intercepts `https://example.com/**` via `page.RouteAsync` so `GalleryKitchenSink.SampleVideoUrl` never triggers network I/O, no focused input (no blinking caret), screenshots `.a2ui-surface` (excluding `gallery.css` body slate background).
- Avalonia: `.UseSkia()`, `UseHeadlessDrawing = false`, `.WithInterFont()`, `Dispatcher.UIThread.RunJobs()`, `UpdateLayout()`, `window.CaptureRenderedFrame()`.
- Scenario naming: `<renderer>-<host>-<preset>-<mode>-<scenario>.png`.

---

## 2. `tools/A2Ui.VisualDiff` CLI Contract

Project: `tools/A2Ui.VisualDiff/A2Ui.VisualDiff.csproj` (`net10.0`, `IsPackable=false`, `SkiaSharp` + `SkiaSharp.NativeAssets.Linux`, zero npm dependencies).

```text
dotnet run --project tools/A2Ui.VisualDiff/A2Ui.VisualDiff.csproj --no-build -c Release -- \
  --before <dir> --after <dir> --out <html-path> \
  [--base-sha <sha7>] [--renderer avalonia|blazor|all] [--filter <pattern>] [--fail-on-diff]
```

| Flag | Required | Description |
|---|---|---|
| `--before <dir>` | Yes | Directory containing base-commit PNGs (`.visual-cache/<sha7>`). |
| `--after <dir>` | Yes | Directory containing working-tree PNGs (`.visual-cache/current`). |
| `--out <html-path>` | Yes | Output path for the self-contained HTML report (parent directory created if absent). |
| `--base-sha <sha7>` | No | Displayed in report header. |
| `--renderer <value>` | No | `avalonia`, `blazor`, or `all` (default: `all`). |
| `--filter <pattern>` | No | Case-insensitive substring filter over `<scenarioId>`. |
| `--fail-on-diff` | No | Exit `1` if any compared scenario has `ChangedPixels > 0`. |

**Exit codes**:
- `0`: Report generated successfully (including when pixel diffs `> 0%` without `--fail-on-diff`).
- `1`: `--fail-on-diff` was passed and at least one scenario had `ChangedPixels > 0`.
- `2`: Usage error, missing input directory, or **0 scenarios matched** `--renderer`/`--filter`.

**HTML report contract**:
- Single self-contained UTF-8 HTML file (no external image/CSS/JS requests).
- Displays summary header (base SHA, renderer scope, filter, total scenarios, changed count, max `%` changed) and one row/card per scenario showing `Before` PNG, `After` PNG, `Pixel-Diff Heatmap` PNG (all embedded as base64 data URIs), dimensions, `ChangedPixels`, and `ChangedPercent` (`F2`).

---

## 3. Wrapper Scripts: `tools/visual-diff.ps1` / `tools/visual-diff.sh`

| Bash (`tools/visual-diff.sh`) | PowerShell (`tools/visual-diff.ps1`) | Default | Description |
|---|---|---|---|
| `--base <ref>` | `-Base <ref>` | `HEAD` | Git ref/commit for the base comparison cache. |
| `--renderer avalonia\|blazor\|all` | `-Renderer avalonia\|blazor\|all` | auto | Auto-scopes from `git diff --name-only <base>`: only Avalonia paths → `avalonia`; only Blazor paths → `blazor`; shared tokens/core/gallery/unknown or clean tree → `all`. |
| `--filter <pattern>` | `-Filter <pattern>` | *(none)* | Substring filter passed to capture hooks and `A2Ui.VisualDiff`. |
| `--fail-on-diff` | `-FailOnDiff` | `false` | Forwarded to `A2Ui.VisualDiff` (exit `1` on any diff). |
| `--refresh-base` | `-RefreshBase` | `false` | Ignores existing `.visual-cache/<sha7>/<renderer>/.complete` and re-captures base PNGs. |
| `--out <path>` | `-Out <path>` | `.visual-cache/report/index.html` | Output path for the self-contained HTML report. |

**Warm reusable worktree rules**:
- Worktree path: `.visual-cache/worktree/` (gitignored via `/.visual-cache/`).
- Preflight check: fail fast with an actionable error if the resolved `--base <ref>` commit predates `tests/A2Ui.Avalonia.VisualTests/` or `tests/A2Ui.Blazor.E2E.Tests/Suites/ThemeShowcaseCaptureE2eTests.cs`.
- Only created/updated/built when `.visual-cache/<baseSha7>/<renderer>/.complete` is absent or `--refresh-base` is passed.
- Builds use `--disable-build-servers` / `-p:UseSharedCompilation=false` to avoid Windows `VBCSCompiler` file locks.
- Repeat runs with a warm cache skip base worktree operations completely, targeting **`<= 15 s`** for a single-renderer filtered diff on the same OS.

---

## 4. Manual CI Workflow: `.github/workflows/visual-diff.yml`

- Trigger: `workflow_dispatch` only (never runs on push or PR, never gates unrelated PRs).
- Inputs: `base_ref` (default: `main`), `renderer` (`all` | `avalonia` | `blazor`, default: `all`), `filter` (optional string).
- Runs on `ubuntu-latest`, installs .NET SDK from `global.json`, installs Playwright Chromium + OS deps, runs `bash tools/visual-diff.sh`, and uploads `.visual-cache/report/index.html` as a workflow artifact (`retention-days: 14`).
