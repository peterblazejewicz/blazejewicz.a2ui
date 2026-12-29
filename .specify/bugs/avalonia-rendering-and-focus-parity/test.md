# Bug Verification: Avalonia Rendering, Alignment, and Form Label Focus Parity

- **Slug**: avalonia-rendering-and-focus-parity
- **Tested**: 2026-12-29
- **Assessment**: ./assessment.md
- **Fix**: ./fix.md
- **Result**: verified

## Summary

All five remediated Avalonia rendering and interaction defects no longer reproduce under headless interaction tests, real-Skia geometry/pixel tests, and direct visual inspection of post-fix Skia frames across both `FluentTheme` and `Fluent2Theme`. Full format, Release build, Tier 0/1, and Tier 2 Avalonia Visual suites pass with `0` warnings and `0` regressions.

## Checks Performed

| Check | Command / Action | Result | Notes |
|-------|------------------|--------|-------|
| Reproduction (post-fix Skia visual frames) | `A2UI_VISUAL_CAPTURE_DIR=... dotnet test tests/A2Ui.Avalonia.VisualTests/A2Ui.Avalonia.VisualTests.csproj --configuration Release --no-build -- --filter-method "*ShowcaseScenario_RendersNonBlankFrame*" --filter-trait Category=Visual` + visual inspection of `avalonia-fluent2-fluent2-light-forms.png`, `avalonia-fluent-fluent2-light-forms.png`, and `avalonia-fluent2-fluent2-light-tabs-layout-dividers.png` | pass | `80/80` showcase frames captured. Confirmed `CalendarDatePicker` and `TimePicker` match height with flush edges and crisp `1px` border on both host themes (empirically confirming `TemplateBinding` preserves `TimePicker`'s visible border), `Overview` tab underline spans full header width, and `ChoicePicker` chips (`Design`/`Tokens`/`Parity`) render as flush circular-capped stadium pills. |
| New / updated targeted tests (Avalonia) | `dotnet test tests/A2Ui.Avalonia.Tests/A2Ui.Avalonia.Tests.csproj --configuration Release --no-build -- --filter-method "*FieldLabel_LeftClick*" --filter-method "*ModalCloseButton_*" --filter-method "*ChoicePickerChip_*" --filter-method "*ModalCatalogEntry_Overlays*" --filter-method "*ChoicePickerChips_*"` | pass | `6/6` passed (`884ms`): left-click label-to-input focus + `AutomationProperties.GetLabeledBy` across `TextField`, `DateTimeInput`, `Slider`, and `ChoicePicker`; centered `ModalClose`; 2-column `Grid` modal layout; and `WrapPanel` chip spacing (`6`/`6`, zero chip `Margin`). |
| New / updated targeted tests (Avalonia Visual) | `dotnet test tests/A2Ui.Avalonia.VisualTests/A2Ui.Avalonia.VisualTests.csproj --configuration Release --no-build -- --filter-method "*CompositeDateTimeInput_*" --filter-method "*ButtonAccent_AndVisibleDivider_*"` | pass | `12/12` passed (`1s 363ms`): `PART_FlyoutButton` height/Y/width parity, null `FocusAdorner`, `A2UiColorStrokeFocusBrush` on focus, and full-width `PART_SelectedPipe` across `FluentTheme` and `Fluent2Theme`. |
| Regression suite (format, Release build, Tier 0/1, Tier 2 Visual) | `pwsh tools/verify.ps1 -Visual` (run during `/speckit-bug-fix` on the identical working tree) | pass | Exit `0`, `0` warnings, `0` errors across all suites (`AgUi.Protocol.Tests` `86/86`, `A2Ui.AgUi.Tests` `18/18`, `A2Ui.Composer.Tests` `75/75`, `A2Ui.Blazor.Tests` `208/208`, `A2Ui.Core.Tests` `1886/1886` [`387` skipped], `A2Ui.Avalonia.Tests` `853/853` [`1` skipped], `A2Ui.Avalonia.VisualTests` `114/114` [`0` skipped]). |
| Token drift & WASM format check | `dotnet run --project tools/A2Ui.TokenGen/A2Ui.TokenGen.csproj -- --check` and `dotnet format A2Ui.Wasm.slnx --verify-no-changes` | pass | `tokengen: 4 generated files are up to date.` (exit `0`); `A2Ui.Wasm.slnx` format exit `0`. |

## Output Excerpts

```text
tokengen: 4 generated files are up to date.
Passed! - Failed: 0, Passed: 80, Skipped: 0, Total: 80, Duration: 5s 138ms - A2Ui.Avalonia.VisualTests.dll (net10.0|x64)
Passed! - Failed: 0, Passed: 6, Skipped: 0, Total: 6, Duration: 884ms - A2Ui.Avalonia.Tests.dll (net10.0|x64)
Passed! - Failed: 0, Passed: 12, Skipped: 0, Total: 12, Duration: 1s 363ms - A2Ui.Avalonia.VisualTests.dll (net10.0|x64)
EXITS: avaloniaTargeted=0 visualTargeted=0
verify: all steps passed (pwsh tools/verify.ps1 -Visual: 0 warnings, 0 errors)
```

## Residual Risks

- Live interactive desktop GUI mouse hover over `modal.json` in `A2Ui.Avalonia.Gallery` was verified via headless/layout assertions rather than launching an interactive desktop window.
- Credit Card `"•••• •••• •••• 4242"` bullet vertical offset (`Inter` `U+2022` glyph metric) and optional modal backdrop dimming remain intentionally unchanged per `assessment.md` Open Questions 1 & 3.

## Recommendation

Close the bug for the 5 remediated defects — verified via headless interaction tests, real-Skia geometry/pixel assertions, and direct visual frame inspection across both `FluentTheme` and `Fluent2Theme`.
