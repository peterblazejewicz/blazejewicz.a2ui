# Bug Verification: Blazor dark-mode SVG icons render solid black

- **Slug**: blazor-dark-mode-svg-icon-fill
- **Tested**: 2026-12-28
- **Assessment**: ./assessment.md
- **Fix**: ./fix.md
- **Result**: verified

## Summary

The original dark-mode SVG icon defect no longer reproduces on `A2Ui.Blazor.Gallery` (`Flight Status` v0.9.1 and v1.0 in both Fluent 2 Dark and Composer Dark) or in the automated Playwright E2E and stylesheet regression tests. Icons inherit the active foreground token (`rgb(255, 255, 255)` in Fluent 2 Dark, `rgb(238, 240, 243)` in Composer Dark, and button variant foregrounds), preserve `24px × 24px` sizing, trigger zero CSP or WCAG 2.2 AA violations, and introduce no regressions across format, Release build, unit, E2E, or architecture invariant suites.

## Checks Performed

| Check | Command / Action | Result | Notes |
|-------|------------------|--------|-------|
| Reproduction (post-fix, Fluent 2 Dark) | `A2Ui.Blazor.Gallery` (`/server`) → Dark mode → `Flight Status` (`v0.9.1` & `v1.0`) via Playwright MCP | pass | `svg.a2ui-icon` & `path` computed `fill`: `rgb(255, 255, 255)`, `color`: `rgb(255, 255, 255)`, `24px × 24px`; visually confirmed white airplane icon in `.playwright-mcp/flight-status-dark-fluent2.png`. |
| Reproduction (post-fix, Composer Dark) | Toggle `Preset: Composer` in `A2Ui.Blazor.Gallery` (`Flight Status` v1.0, Dark mode) via Playwright MCP | pass | `cardBg`: `rgb(28, 30, 34)`; `svg.a2ui-icon` & `path` computed `fill`: `rgb(238, 240, 243)`, `color`: `rgb(238, 240, 243)`, `24px × 24px`; visually confirmed light icon in `.playwright-mcp/flight-status-dark-composer.png`. |
| New unit test | `dotnet test tests/A2Ui.Blazor.Tests/A2Ui.Blazor.Tests.csproj --configuration Release --no-build -- --filter-method "*DefaultStylesheet_SetsCurrentColorFillOnDirectSvgIcon*"` | pass | 1 passed, 0 failed, 0 skipped (`351ms`). |
| New E2E test | `dotnet test tests/A2Ui.Blazor.E2E.Tests/A2Ui.Blazor.E2E.Tests.csproj --configuration Release --no-build -- --filter-method "*DarkMode_SvgIcons_InheritForegroundFillAndPreserveSizingAsync*"` | pass | 2 passed (`fluent2` and `composer`), 0 failed, 0 skipped (`2s 504ms`). |
| Regression suite (Blazor unit) | `dotnet test tests/A2Ui.Blazor.Tests/A2Ui.Blazor.Tests.csproj --configuration Release --no-build` | pass | 163 passed, 0 failed, 0 skipped (`1s 326ms`). |
| Regression suite (Blazor E2E) | `dotnet test tests/A2Ui.Blazor.E2E.Tests/A2Ui.Blazor.E2E.Tests.csproj --configuration Release --no-build -- --filter-trait Category=E2E` | pass | 46 passed, 0 failed, 0 skipped (`37s 360ms`). |
| Regression suite (Architecture invariants) | `dotnet test tests/A2Ui.Core.Tests/A2Ui.Core.Tests.csproj --configuration Release --no-build -- --filter-class "*ArchitectureInvariantTests*"` | pass | 11 passed, 0 failed, 0 skipped (`1s 211ms`). |
| Lint / format check | `dotnet format A2Ui.slnx --verify-no-changes` | pass | Exit `0`, zero formatting changes required. |
| Release build | `dotnet build A2Ui.slnx --configuration Release` | pass | Exit `0`, `0 Warning(s)`, `0 Error(s)`. |

## Output Excerpts

- Live reproduction (`Flight Status` v1.0, Fluent 2 Dark):
  `{ "theme": "dark", "composerLoaded": false, "svgs": [{ "id": "flight_indicator", "fill": "rgb(255, 255, 255)", "color": "rgb(255, 255, 255)", "pathFill": "rgb(255, 255, 255)", "width": "24px", "height": "24px" }] }`
- Live reproduction (`Flight Status` v1.0, Composer Dark):
  `{ "theme": "dark", "composerLoaded": true, "cardBg": "rgb(28, 30, 34)", "svgs": [{ "id": "flight_indicator", "fill": "rgb(238, 240, 243)", "color": "rgb(238, 240, 243)", "pathFill": "rgb(238, 240, 243)", "width": "24px", "height": "24px" }] }`
- Format & build:
  `FMT=0` / `Build succeeded. 0 Warning(s) 0 Error(s)` / `BUILD=0`
- New tests:
  `Passed! - Failed: 0, Passed: 1, Skipped: 0, Total: 1, Duration: 351ms - A2Ui.Blazor.Tests.dll (net10.0|x64)`
  `Passed! - Failed: 0, Passed: 2, Skipped: 0, Total: 2, Duration: 2s 504ms - A2Ui.Blazor.E2E.Tests.dll (net10.0|x64)`
- Regression suites:
  `Passed! - Failed: 0, Passed: 163, Skipped: 0, Total: 163, Duration: 1s 326ms - A2Ui.Blazor.Tests.dll (net10.0|x64)`
  `Passed! - Failed: 0, Passed: 46, Skipped: 0, Total: 46, Duration: 37s 360ms - A2Ui.Blazor.E2E.Tests.dll (net10.0|x64)`
  `Passed! - Failed: 0, Passed: 11, Skipped: 0, Total: 11, Duration: 1s 211ms - A2Ui.Core.Tests.dll (net10.0|x64)`
- Exit summary:
  `EXITS fmt=0 build=0 new_unit=0 new_e2e=0 reg_blazor=0 reg_e2e=0 reg_arch=0`

## Residual Risks

- Standalone `A2Ui.Blazor.Composer.Host` WASM publish/E2E (`A2Ui.Wasm.slnx`) was not re-run in this verification; it consumes the same static stylesheet asset from `Blazejewicz.A2Ui.Blazor` (`a2ui-default.css`), so the fix applies directly there as well.
- Pre-existing `width="20" height="20"` HTML attributes on `src/A2Ui.Blazor/Components/Catalog/A2UiIcon.razor:25-26` remain overridden by CSS `.a2ui-icon`'s `24px × 24px` sizing and were intentionally left unchanged as a documented follow-up in `fix.md`.
- Only Chromium was exercised for browser rendering (matching the repository's Playwright E2E toolchain).
- Live Gallery console reported one unrelated `404 (Not Found)` on `/favicon.ico`.

## Recommendation

Close the bug — verified end-to-end across live `A2Ui.Blazor.Gallery` dark-mode rendering (both Fluent 2 and Composer presets), real-browser Playwright computed-style and accessibility/CSP E2E tests, stylesheet regression tests, and full Blazor/architecture regression suites with zero warnings or errors.
