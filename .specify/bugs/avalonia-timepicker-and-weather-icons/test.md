# Bug Verification: Avalonia TimePicker Alignment, Popup Selected Contrast, and Weather Emoji Colorization

- **Slug**: avalonia-timepicker-and-weather-icons
- **Tested**: 2026-12-29
- **Assessment**: ./assessment.md
- **Fix**: ./fix.md
- **Result**: verified

## Summary

All three defects from `assessment.md` are resolved without regressions: `TimePicker` display text (`14 | 30`) is visually dead-center vertically alongside `CalendarDatePicker` across `FluentTheme`/`Fluent2Theme` in Light and Dark themes, `TimePickerPresenter` popups render `A2UiColorBrandBgBrush` highlight bars with transparent selected backgrounds and `A2UiColorBrandFgBrush` text, and `"\u2600\ufe0f"` renders colorized non-grayscale pixels on Windows real Skia while keeping non-VS16 text on the fast path.

## Checks Performed

| Check | Command / Action | Result | Notes |
|-------|------------------|--------|-------|
| Reproduction (post-fix) — TimePicker display alignment | Captured 80 real-Skia showcase frames via `A2UI_VISUAL_CAPTURE_DIR` and visually inspected `avalonia-fluent2-fluent2-light-forms.png`, `avalonia-fluent-fluent2-light-forms.png`, and `avalonia-fluent2-fluent2-dark-forms.png` | pass | Both standalone `Start time` (`14 \| 30`) and composite `Appointment` (`12/28/26` + `14 \| 30`) are vertically centered with matching control heights and crisp `1px` borders across `FluentTheme` and `Fluent2Theme` in Light and Dark modes |
| New / updated Avalonia unit tests | `dotnet test tests/A2Ui.Avalonia.Tests/A2Ui.Avalonia.Tests.csproj --configuration Release --no-build -- --filter-method *TimePicker_InsideSurface_CentersDisplayTextBlocksWithZeroPadding* --filter-method *ComboBoxAndListBoxItem_InsideSurface_ApplyDtcgInputAndAccentTokens* --filter-method *TextCatalogEntry_WithEmojiVariationSelector_SplitsEmojiRunsWithEmojiFont*` | pass | `3/3` passed (`0` failed, `0` skipped, `770ms`) |
| New / updated Avalonia real-Skia visual tests | `dotnet test tests/A2Ui.Avalonia.VisualTests/A2Ui.Avalonia.VisualTests.csproj --configuration Release --no-build -- --filter-method *CompositeDateTimeInput_InNarrowColumn_DoesNotOverlapOverflowOrMisalignHeights* --filter-method *TimePickerPopup_SelectedItem_UsesBrandHighlightAndContrastingForeground* --filter-method *WeatherSunEmoji_WithVariationSelector16_RendersColorizedPixelsOnWindows*` | pass | `7/7` passed (`0` failed, `0` skipped, `1s 185ms`) — covers `TimePicker` midpoint alignment, open popup `HighlightRect` / selected contrast across both host themes & Light/Dark, and Windows `U+2600 U+FE0F` color emoji pixel check |
| Theme Showcase capture suite | `$env:A2UI_VISUAL_CAPTURE_DIR = "...\scratch\bug-test-frames-2"; dotnet test tests/A2Ui.Avalonia.VisualTests/A2Ui.Avalonia.VisualTests.csproj --configuration Release --no-build -- --filter-method *ShowcaseScenario_RendersNonBlankFrame_AndSavesPngWhenRequested*` | pass | `80/80` passed (`0` failed, `0` skipped, `5s 474ms`) |
| Full regression suite (post `VariationSelector16` cleanup) | `pwsh tools/verify.ps1 -Visual` (recorded in session immediately prior) | pass | `verify: all steps passed` (`0` warnings, `0` errors; `AgUi.Protocol.Tests` `86/86`, `A2Ui.AgUi.Tests` `18/18`, `A2Ui.Composer.Tests` `75/75`, `A2Ui.Blazor.Tests` `208/208`, `A2Ui.Core.Tests` `1886/1886` [`387` skipped], `A2Ui.Avalonia.Tests` `856/856` [`1` skipped], `A2Ui.Avalonia.VisualTests` `119/119`) |
| TokenGen & WASM format | `dotnet run --project tools/A2Ui.TokenGen/A2Ui.TokenGen.csproj -- --check` + `dotnet format A2Ui.Wasm.slnx --verify-no-changes` | pass | Exit `0`; `tokengen: 4 generated files are up to date.` |
| Scope & upstream invariance check | `git diff --stat` | pass | Only the 7 expected files modified; `assessment.md` and read-only `catalogs/basic/v1/examples/weather-current.json` untouched |

## Output Excerpts

```text
Passed! - Failed: 0, Passed: 3, Skipped: 0, Total: 3, Duration: 770ms - A2Ui.Avalonia.Tests.dll (net10.0|x64)
Passed! - Failed: 0, Passed: 7, Skipped: 0, Total: 7, Duration: 1s 185ms - A2Ui.Avalonia.VisualTests.dll (net10.0|x64)
Passed! - Failed: 0, Passed: 80, Skipped: 0, Total: 80, Duration: 5s 474ms - A2Ui.Avalonia.VisualTests.dll (net10.0|x64)
tokengen: 4 generated files are up to date.
```

Visual inspection note (real-Skia captures in `scratch/bug-test-frames-2/`):
- `avalonia-fluent2-fluent2-light-forms.png`: `Start time` (`14 | 30`) and `Appointment` (`12/28/26` + `14 | 30`) vertically centered with matching heights and `1px` borders.
- `avalonia-fluent-fluent2-light-forms.png`: Same centered `TimePicker` alignment and height parity under classic `FluentTheme`.
- `avalonia-fluent2-fluent2-dark-forms.png`: Centered `TimePicker` text with crisp dark-mode contrast and borders.

## Residual Risks

- Interactive mouse/keyboard click-through inside the running `A2Ui.Avalonia.Gallery` desktop GUI window was validated via headless real-Skia tests (`popup.Open()` + layout + property/pixel assertions) and scoping audit of `samples/A2Ui.Avalonia.Gallery/App.axaml` rather than live GUI pointer input.
- Color-emoji pixel verification (`chroma > 20`) executes on Windows (`OperatingSystem.IsWindows()`); non-Windows headless Linux CI without color emoji fonts still verifies visible non-background rendering without crashing.
- The first parallel run of two `A2Ui.Avalonia.VisualTests` processes contended on `TestResults/A2Ui.Avalonia.VisualTests_net10.0_x64.log`; re-running sequentially passed `7/7`.

## Recommendation

Close the bug — verified end-to-end across unit tests, real-Skia visual tests, Theme Showcase captures, TokenGen drift checks, and `verify.ps1 -Visual`. Ready to commit by explicit path (excluding the three unrelated untracked `docs/ideas/post-0.*.md` files).
