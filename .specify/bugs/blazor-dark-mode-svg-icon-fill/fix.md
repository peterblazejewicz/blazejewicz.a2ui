# Bug Fix: Blazor dark-mode SVG icons render solid black

- **Slug**: blazor-dark-mode-svg-icon-fill
- **Fixed**: 2026-12-28
- **Assessment**: ./assessment.md
- **Status**: applied

## Summary

Added a direct `svg.a2ui-icon { fill: currentColor; }` rule inside `@layer a2ui.base` in `src/A2Ui.Blazor/wwwroot/css/a2ui-default.css` so SVG icons emitted directly with `class="a2ui-icon"` by `A2UiIcon.razor` inherit dark-mode foreground and button `--_a2ui-text-color` tokens instead of falling back to the SVG default `#000000` fill. Kept `.a2ui-icon` sizing (`24px × 24px`) and the `.a2ui-icon svg` descendant rule intact.

## Changes

| File | Change | Notes |
|------|--------|-------|
| `src/A2Ui.Blazor/wwwroot/css/a2ui-default.css` | modified | Added `svg.a2ui-icon { fill: currentColor; }` immediately after `.a2ui-icon` inside `@layer a2ui.base` (without `width: 100%; height: 100%;`). |
| `tests/A2Ui.Blazor.Tests/V04WasmReadinessTests.cs` | added test | Added `DefaultStylesheet_SetsCurrentColorFillOnDirectSvgIcon` verifying `svg.a2ui-icon` and `.a2ui-icon svg` fill rules inside `@layer a2ui.base`. |
| `tests/A2Ui.Blazor.E2E.Tests/Suites/CspAndAccessibilityAxeE2eTests.cs` | added test | Added `DarkMode_SvgIcons_InheritForegroundFillAndPreserveSizingAsync` verifying computed fill, `24px × 24px` sizing, CSP, and WCAG 2.2 AA in dark mode across `fluent2` and `composer`. |

## Diff Highlights

```css
  .a2ui-icon {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    width: 24px;
    height: 24px;
    flex-shrink: 0;
    color: var(--_a2ui-text-color, currentColor);
    vertical-align: middle;
  }

  svg.a2ui-icon {
    fill: currentColor;
  }

  .a2ui-icon svg {
```

## Tests Added or Updated

- `tests/A2Ui.Blazor.Tests/V04WasmReadinessTests.cs::DefaultStylesheet_SetsCurrentColorFillOnDirectSvgIcon` — pins down that `@layer a2ui.base` defines `svg.a2ui-icon` with `fill: currentColor;` and without `width: 100%` / `height: 100%`, while keeping `.a2ui-icon svg` intact with `fill: currentColor;`.
- `tests/A2Ui.Blazor.E2E.Tests/Suites/CspAndAccessibilityAxeE2eTests.cs::DarkMode_SvgIcons_InheritForegroundFillAndPreserveSizingAsync` — pins down real-browser dark-mode rendering for `fluent2` and `composer` across standalone `Icon` (`send`, `star`) and icons inside `Button` (`default`, `primary`, `borderless`, `danger`): computed `svg.fill`, `path.fill`, and `svg.color` match design tokens (and are not `rgb(0, 0, 0)`), computed `width`/`height` remain `24px`, zero CSP violations occur, and AxeCore reports zero WCAG 2.2 AA violations.

## Local Verification

- Red phase (before CSS edit):
  - `dotnet test tests/A2Ui.Blazor.Tests/A2Ui.Blazor.Tests.csproj --configuration Release -- --filter-method "*DefaultStylesheet_SetsCurrentColorFillOnDirectSvgIcon*"` → failed (`Expected 'svg.a2ui-icon {' rule inside '@layer a2ui.base'.`, 0 passed / 1 failed).
  - `dotnet test tests/A2Ui.Blazor.E2E.Tests/A2Ui.Blazor.E2E.Tests.csproj --configuration Release -- --filter-method "*DarkMode_SvgIcons_InheritForegroundFillAndPreserveSizingAsync*"` → failed for both `fluent2` and `composer` (`Expected: Not "rgb(0, 0, 0)"`, `Actual: "rgb(0, 0, 0)"`, 0 passed / 2 failed).
- Green phase (after CSS edit):
  - `dotnet format A2Ui.slnx --verify-no-changes` → exit 0, zero formatting issues.
  - `dotnet build A2Ui.slnx --configuration Release` → exit 0, 0 warnings, 0 errors.
  - `dotnet test A2Ui.slnx --configuration Release --no-build -- --filter-not-trait Category=E2E --filter-not-trait Category=Visual --ignore-exit-code 8` → exit 0 (`AgUi.Protocol.Tests`: 86 passed; `A2Ui.AgUi.Tests`: 18 passed; `A2Ui.Composer.Tests`: 73 passed; `A2Ui.Blazor.Tests`: 163 passed; `A2Ui.Core.Tests`: 1875 passed / 387 skipped; `A2Ui.Avalonia.Tests`: 757 passed / 1 skipped; 0 failed).
  - `dotnet test tests/A2Ui.Blazor.E2E.Tests/A2Ui.Blazor.E2E.Tests.csproj --configuration Release --no-build -- --filter-trait Category=E2E` → exit 0 (46 passed, 0 failed, 0 skipped).
- Manual checks: none (verified via real-browser Chromium computed styles in Playwright E2E).

## Deviations from Assessment

- Placed the Tier 0/1 stylesheet regression test in `tests/A2Ui.Blazor.Tests/V04WasmReadinessTests.cs` instead of `tests/A2Ui.Blazor.Tests/BlazorSecurityAndDiTests.cs` because `V04WasmReadinessTests.DefaultStylesheet_SupportsDataA2UiThemeAttributeOverrides` is the nearest existing test reading `src/A2Ui.Blazor/wwwroot/css/a2ui-default.css`.

## Follow-ups

- Run `/speckit-bug-test slug=blazor-dark-mode-svg-icon-fill` to independently validate the fix.
- Optional separate cleanup: review whether the `width="20" height="20"` HTML attributes in `src/A2Ui.Blazor/Components/Catalog/A2UiIcon.razor:25-26` should be aligned with CSS `.a2ui-icon`'s `24px × 24px` sizing.
