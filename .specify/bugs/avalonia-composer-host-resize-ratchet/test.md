# Bug Verification: Avalonia Composer host SURFACE_RESIZE height ratchets and never shrinks

- **Slug**: avalonia-composer-host-resize-ratchet
- **Tested**: 2026-12-28
- **Assessment**: ./assessment.md
- **Fix**: ./fix.md
- **Result**: verified

## Summary

The height-inflation, stale-same-`surfaceId`, and non-shrinking `SURFACE_RESIZE` defect no longer reproduces in either the headless `760×700` `A2UiComposerHost` harness or the live trimmed Avalonia WASM iframe (`A2Ui.Wasm.E2E.Tests`). Compact surfaces hug content height, tall replacements measure above viewport height, tall-to-compact transitions shrink cleanly back to compact height, deleting all surfaces reports `height == 1`, and all format, build, regression, and architecture invariant checks pass with zero warnings or errors.

## Checks Performed

| Check | Command / Action | Result | Notes |
|-------|------------------|--------|-------|
| Reproduction (post-fix, headless `760×700` window) | `dotnet test tests/A2Ui.Composer.Tests/A2Ui.Composer.Tests.csproj --configuration Release --no-build -- --filter-method "*AvaloniaComposerHost_MeasureAndReportResize_HugsContentShrinksAndDoesNotRatchetAsync*"` | pass | Compact hugs content (`1..219`, not `700`) with `VerticalAlignment.Top`, tall same-`surfaceId` replacement reports `> 700`, tall-to-compact shrinks back to initial compact height, `deleteSurface` reports `1` (`523ms`). |
| Reproduction (post-fix, live Avalonia WASM iframe) | `dotnet test tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj --configuration Release --no-build -- --filter-class "*AvaloniaWasmComposerHostE2eTests*" --output Detailed` | pass | `av-all18` → `av-compact` shrinks below both `tallHeight` and `220`, off-screen iframe emits `SURFACE_RESIZE`, and Brotli size budget passes (`8s 806ms`). |
| Regression suite (`A2Ui.Composer.Tests`) | `dotnet test tests/A2Ui.Composer.Tests/A2Ui.Composer.Tests.csproj --configuration Release --no-build` | pass | 74 passed, 0 failed, 0 skipped (`804ms`). |
| Regression suite (`A2Ui.Wasm.E2E.Tests`) | `dotnet test tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj --configuration Release --no-build -- --filter-trait Category=E2E` | pass | 3 passed, 0 failed, 0 skipped (`32s 235ms`). |
| Regression suite (`ArchitectureInvariantTests`) | `dotnet test tests/A2Ui.Core.Tests/A2Ui.Core.Tests.csproj --configuration Release --no-build -- --filter-class "*ArchitectureInvariantTests*"` | pass | 11 passed, 0 failed, 0 skipped (`804ms`). |
| Lint / format (`A2Ui.slnx`) | `dotnet format A2Ui.slnx --verify-no-changes` | pass | Exit `0`, zero formatting changes required. |
| Lint / format (`A2Ui.Wasm.slnx`) | `dotnet format A2Ui.Wasm.slnx --verify-no-changes` | pass | Exit `0`, zero formatting changes required. |
| Release build (`A2Ui.slnx`) | `dotnet build A2Ui.slnx --configuration Release` | pass | Exit `0`, `0 Warning(s)`, `0 Error(s)`. |
| Release build (`A2Ui.Wasm.E2E.Tests`) | `dotnet build tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj --configuration Release` | pass | Exit `0`, `0 Warning(s)`, `0 Error(s)`. |

## Output Excerpts

- Headless reproduction:
  `Passed! - Failed: 0, Passed: 1, Skipped: 0, Total: 1, Duration: 523ms - A2Ui.Composer.Tests.dll (net10.0|x64)`
- Live Avalonia WASM reproduction:
  `Passed! - Failed: 0, Passed: 1, Skipped: 0, Total: 1, Duration: 8s 806ms - A2Ui.Wasm.E2E.Tests.dll (net10.0|x64)`
- Regression suites:
  `Passed! - Failed: 0, Passed: 74, Skipped: 0, Total: 74, Duration: 804ms - A2Ui.Composer.Tests.dll (net10.0|x64)`
  `Passed! - Failed: 0, Passed: 3, Skipped: 0, Total: 3, Duration: 32s 235ms - A2Ui.Wasm.E2E.Tests.dll (net10.0|x64)`
  `Passed! - Failed: 0, Passed: 11, Skipped: 0, Total: 11, Duration: 804ms - A2Ui.Core.Tests.dll (net10.0|x64)`
- Format & builds:
  `FMT=0` / `WFMT=0` / `Build succeeded. 0 Warning(s) 0 Error(s)` (`BUILD=0`, `WBLD=0`)
- Exit summary:
  `EXITS fmt=0 wfmt=0 build=0 wbld=0 newHead=0 newWasm=0 regComp=0 regWasm=0 regArch=0`

## Residual Risks

- The external parent-buffer `+36px` multi-cycle ratchet scenario (`700 → 736 → 772`) is prevented structurally by measuring `DesiredSize.Height` without `Bounds.Height` and verified in both headless `760×700` window and live trimmed Avalonia WASM iframe, though an external upstream Composer iframe host adding `+36px` per resize was not separately re-run during this verification.
- Re-measuring when `Bounds.Width` changes after initial layout (responsive iframe width resize) remains an intentional out-of-scope follow-up.
- Browser E2E ran on Chromium only (matching the repository's Playwright toolchain).
- `MeasureAndReportResize()` relies on Avalonia's measure contract for finite `DesiredSize.Height` (JS `a2ui-composer-bridge.js:94` also checks `Number.isFinite`).

## Recommendation

Close the bug — verified across headless Avalonia layout tests (compact, tall same-`surfaceId` replacement, shrink, and `deleteSurface`), live trimmed Avalonia WASM Playwright E2E, format checks, Release builds, and regression/architecture suites with zero warnings or errors.
