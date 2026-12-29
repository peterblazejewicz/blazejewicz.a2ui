# Bug Fix: Avalonia Composer host SURFACE_RESIZE height ratchets and never shrinks

- **Slug**: avalonia-composer-host-resize-ratchet
- **Fixed**: 2026-12-28
- **Assessment**: ./assessment.md
- **Status**: applied

## Summary

Aligned `_surfacePanel` to `VerticalAlignment.Top` and updated `MeasureAndReportResize()` in `src/A2Ui.Composer.Avalonia/Controls/A2UiComposerHost.cs` to flush layout, invalidate `_surfacePanel`, measure unconstrained vertically, and report `DesiredSize.Height` only (keeping the `Math.Max(1, ...)` floor). Compact payloads now hug content, tall replacements measure above viewport height, tall-to-compact transitions shrink cleanly without ratcheting, and deleting all surfaces reports `height == 1`.

## Changes

| File | Change | Notes |
|------|--------|-------|
| `src/A2Ui.Composer.Avalonia/Controls/A2UiComposerHost.cs` | modified | Set `VerticalAlignment = VerticalAlignment.Top` on `_surfacePanel`; in `MeasureAndReportResize()` added `this.UpdateLayout()` and `this._surfacePanel.InvalidateMeasure()` (with behavioral comment) and dropped `Bounds.Height` from `Math.Max`. |
| `tests/A2Ui.Composer.Tests/ComposerHostIntegrationTests.cs` | added test | Added `AvaloniaComposerHost_MeasureAndReportResize_HugsContentShrinksAndDoesNotRatchetAsync` covering compact-in-`700px` window, tall replacement (`> 700`), tall-to-compact shrink, and `deleteSurface` floor (`1`). |
| `tests/A2Ui.Wasm.E2E.Tests/Suites/AvaloniaWasmComposerHostE2eTests.cs` | updated test | Added `av-all18` → `av-compact` shrink check asserting `compactHeight > 32`, `compactHeight < tallHeight`, and `compactHeight < 220` in the same iframe. |

## Diff Highlights

```csharp
private readonly StackPanel _surfacePanel = new()
{
    Spacing = 8,
    VerticalAlignment = VerticalAlignment.Top,
};
```

```csharp
this.SyncSurfaces();
// Flush ContentPresenter updates on same-surface replacement, then invalidate so Measure runs unconstrained vertically.
this.UpdateLayout();
double availableWidth = this.Bounds.Width > 0 ? this.Bounds.Width : double.PositiveInfinity;
this._surfacePanel.InvalidateMeasure();
this._surfacePanel.Measure(new Size(availableWidth, double.PositiveInfinity));
int height = Math.Max(1, (int)Math.Ceiling(this._surfacePanel.DesiredSize.Height));
```

## Tests Added or Updated

- `tests/A2Ui.Composer.Tests/ComposerHostIntegrationTests.cs::AvaloniaComposerHost_MeasureAndReportResize_HugsContentShrinksAndDoesNotRatchetAsync` — verifies that a compact surface inside a `760×700` `Window` reports `1..219` (not `700`) with `VerticalAlignment.Top`, a tall replacement reusing the same `surfaceId` reports `> 700`, a tall-to-compact replacement shrinks back to the original compact height, and deleting all surfaces reports `height == 1`.
- `tests/A2Ui.Wasm.E2E.Tests/Suites/AvaloniaWasmComposerHostE2eTests.cs::AvaloniaWasmComposerHost_MeetsAcceptanceSecurityAndSizeBudgetAsync` — verifies in trimmed Avalonia WASM that rendering `av-compact` (`BuildInteractiveFormJson`) after `av-all18` shrinks `SURFACE_RESIZE.payload.height` below both `tallHeight` and `220`.

## Local Verification

- Red phase (before `A2UiComposerHost.cs` edit):
  - `dotnet test tests/A2Ui.Composer.Tests/A2Ui.Composer.Tests.csproj --configuration Release -- --filter-method "*AvaloniaComposerHost_MeasureAndReportResize_HugsContentShrinksAndDoesNotRatchetAsync*"` → failed (`Assert.InRange() Failure: Range: (1 - 219), Actual: 700`, 0 passed / 1 failed).
- Intermediate finding (after applying only `VerticalAlignment.Top` and dropping `Bounds.Height`):
  - Reusing `surfaceId = "resize1"` on `compact → tall` reported stale height `36` instead of `738` because `ContentPresenter` had not flushed and `_surfacePanel.IsMeasureValid` remained `true` (resolved by adding `this.UpdateLayout()` and `this._surfacePanel.InvalidateMeasure()`).
- Green phase (final):
  - `dotnet format A2Ui.slnx --verify-no-changes` → exit `0`.
  - `dotnet build A2Ui.slnx --configuration Release` → exit `0`, `0 Warning(s)`, `0 Error(s)`.
  - `dotnet test A2Ui.slnx --configuration Release --no-build -- --filter-not-trait Category=E2E --filter-not-trait Category=Visual --ignore-exit-code 8` → exit `0` (`AgUi.Protocol.Tests`: `86` passed; `A2Ui.AgUi.Tests`: `18` passed; `A2Ui.Composer.Tests`: `74` passed; `A2Ui.Blazor.Tests`: `163` passed; `A2Ui.Core.Tests`: `1875` passed / `387` skipped; `A2Ui.Avalonia.Tests`: `757` passed / `1` skipped; `0` failed).
  - `dotnet format A2Ui.Wasm.slnx --verify-no-changes` → exit `0`.
  - `dotnet publish samples/A2Ui.Avalonia.Composer.Host/A2Ui.Avalonia.Composer.Host.csproj --configuration Release` → exit `0`.
  - `dotnet publish samples/A2Ui.Blazor.Composer.Host/A2Ui.Blazor.Composer.Host.csproj --configuration Release` → exit `0` (verified in prior run before the Avalonia-only `UpdateLayout`/`InvalidateMeasure` edit).
  - `dotnet build tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj --configuration Release` → exit `0`, `0 Warning(s)`, `0 Error(s)`.
  - `dotnet test tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj --configuration Release --no-build -- --filter-trait Category=E2E` → exit `0` (`3` passed, `0` failed, `0` skipped, including `av-compact` shrink and Brotli budget).
- Post-review re-verification (after applying `cupid-reviewer` findings — removing unrequested `double.IsFinite` branch, adding behavioral comment on `UpdateLayout()`/`InvalidateMeasure()`, and capturing `tallReport` before `window.UpdateLayout()`):
  - `dotnet format A2Ui.slnx --verify-no-changes` → exit `0`.
  - `dotnet build A2Ui.slnx --configuration Release` → exit `0`, `0 Warning(s)`, `0 Error(s)`.
  - `dotnet test tests/A2Ui.Composer.Tests/A2Ui.Composer.Tests.csproj --configuration Release --no-build` → exit `0` (`74` passed, `0` failed).
  - `dotnet test tests/A2Ui.Core.Tests/A2Ui.Core.Tests.csproj --configuration Release --no-build -- --filter-class "*ArchitectureInvariantTests*"` → exit `0` (`11` passed, `0` failed).
  - `dotnet format A2Ui.Wasm.slnx --verify-no-changes` → exit `0`.
  - `dotnet publish samples/A2Ui.Avalonia.Composer.Host/A2Ui.Avalonia.Composer.Host.csproj --configuration Release` → exit `0`.
  - `dotnet build tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj --configuration Release` → exit `0`, `0 Warning(s)`, `0 Error(s)`.
  - `dotnet test tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj --configuration Release --no-build -- --filter-trait Category=E2E` → exit `0` (`3` passed, `0` failed).
- Manual checks: none (verified via headless Avalonia layout tests and real-browser Playwright WASM E2E).

## Deviations from Assessment

1. Added `this.UpdateLayout()` and `this._surfacePanel.InvalidateMeasure()` before `this._surfacePanel.Measure(...)` in `MeasureAndReportResize()` after the headless regression test proved that replacing a surface with the same `surfaceId` left `ContentPresenter` unflushed and `_surfacePanel.IsMeasureValid == true`, returning stale cached height (`36`) instead of the tall surface height (`738`).
2. Included and ran the Tier 3 WASM E2E shrink assertion in `tests/A2Ui.Wasm.E2E.Tests/Suites/AvaloniaWasmComposerHostE2eTests.cs` alongside the required `A2Ui.Wasm.slnx` format/publish/E2E gate per `.specify/memory/constitution.md` Principle III.

## Follow-ups

- Run `/speckit-bug-test slug=avalonia-composer-host-resize-ratchet` to validate the fix independently.
- Optional separate evaluation: whether `A2UiComposerHost` should re-measure when `Bounds.Width` changes after initial layout (responsive iframe width resize).
