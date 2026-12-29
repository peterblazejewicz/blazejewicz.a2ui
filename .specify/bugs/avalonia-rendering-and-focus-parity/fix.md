# Bug Fix: Avalonia Rendering, Alignment, and Form Label Focus Parity

- **Slug**: avalonia-rendering-and-focus-parity
- **Fixed**: 2026-12-29
- **Assessment**: ./assessment.md
- **Status**: applied

## Summary

Fixed all five confirmed Avalonia rendering and interaction defects from `assessment.md` (form label click-to-focus + `LabeledBy`, `TimePicker` height/inset/focus parity in `Fluent2Theme`/`FluentTheme`, full-width `TabItem:selected` underline, centered/overlaid `Modal` close button, and stadium `ChoicePicker` chips with `WrapPanel` spacing), leaving Credit Card's `Inter` bullet glyph offset unchanged pending font decision.

## Changes

| File | Change | Notes |
|------|--------|-------|
| `src/A2Ui.Avalonia/Catalog/Entries/CheckHelper.cs` | modified | Added `CreateFieldLabel` + `ResolveFocusTarget` wiring left-click `PointerPressed` (parameterless `Focus()`) and `AutomationProperties.SetLabeledBy` in `ApplyChecks` and `UpdateFieldLabel` |
| `src/A2Ui.Avalonia/Catalog/Entries/InputCatalogEntries.cs` | modified | Passed `Slider` to `UpdateHeaderLabel` using `CheckHelper.CreateFieldLabel`; switched `WrapPanel.ChoiceChips` to `ItemSpacing = 6, LineSpacing = 6`; removed per-chip `Margin = new Thickness(2)` and unused `using Avalonia;` |
| `src/A2Ui.Avalonia/Catalog/Entries/InteractiveCatalogEntries.cs` | modified | Replaced `StackPanel.ModalContent` with 2-column `Grid("*,Auto")` placing `closeBtn` top-right in column `1` alongside content in column `0` (both eager and lazy paths) |
| `src/A2Ui.Avalonia/Themes/A2UiDefaultStyles.axaml` | modified | Removed `TimePicker` from `A2UiControlInputPadding` (`Padding="0"`), added `TimePicker:focus-within`/`TimePicker:focus` border brush and `PART_FlyoutButton` `FocusAdorner="{x:Null}"`, added centered content alignment on `Button`/`Button.ModalClose`, added `Width="NaN"` on `PART_SelectedPipe` (`Border`/`Rectangle`), removed `:is(StackPanel).ModalContent`, and styled `ToggleButton.chip` with `MinHeight`, `Padding="12,5"`, and centered alignment |
| `tools/A2Ui.TokenGen/TokenEmitters.cs` | modified | Adjusted Avalonia `radius.pill` cap from `18` to `16` DIP (`A2UiControlMinHeight / 2`) |
| `src/A2Ui.Avalonia/Themes/A2UiTokens.axaml` | regenerated | Regenerated via `tools/A2Ui.TokenGen` (`A2UiRadiusPill = 16`) |
| `tests/A2Ui.Core.Tests/DesignTokenTests.cs` | modified | Updated `A2UiRadiusPill` expectation from `18` to `16` |
| `tests/A2Ui.Avalonia.Tests/Catalog/CheckHelperTests.cs` | added test | Added `FieldLabel_LeftClick_FocusesTextFieldDateTimeSliderAndChoicePicker` covering all 5 field types + `AutomationProperties.GetLabeledBy` |
| `tests/A2Ui.Avalonia.Tests/Catalog/DefaultStylesTests.cs` | modified / added tests | Updated `A2UiRadiusPill` (`16`), checked chip alignment/`MinHeight`, checked `ModalClose` content alignment, added `ModalCatalogEntry_OverlaysCloseButtonBesideContentInGrid` and `ChoicePickerChips_UsesWrapPanelSpacingAndZeroChipMargin`, and dropped obsolete `StackPanel.ModalContent` check |
| `tests/A2Ui.Avalonia.Tests/E2E/AvaloniaKeyboardAndFocusE2eTests.cs` | modified | Updated `Modal_EnterOpensAndCloseButtonDismissesPopup` cast from `StackPanel` to `Grid` |
| `tests/A2Ui.Avalonia.Tests/Integration/Basic/ModalPopupTests.cs` | modified | Updated two `ModalPopupTests` casts from `StackPanel` to `Grid` |
| `tests/A2Ui.Avalonia.Tests/UpstreamRefinementsAndAdapterConformanceTests.cs` | modified | Updated two lazy/close modal test casts from `StackPanel` to `Grid` |
| `tests/A2Ui.Avalonia.VisualTests/FormAnatomyVisualTests.cs` | modified | Added `PART_FlyoutButton` height, vertical `Y`, horizontal width, `FocusAdorner == null`, and focus `BorderBrush` assertions in `CompositeDateTimeInput_InNarrowColumn_DoesNotOverlapOverflowOrMisalignHeights` |
| `tests/A2Ui.Avalonia.VisualTests/DualHostThemePixelParityTests.cs` | modified | Added `PART_SelectedPipe` width assertion matching inner tab width (`> 24` DIP) across `FluentTheme` and `Fluent2Theme` |

## Diff Highlights

- **Label click-to-focus** (`CheckHelper.cs`): calls parameterless `focusTarget.Focus()` on left-button `PointerPressed` so `CalendarDatePicker` forwards focus to its inner `TextBox` instead of ignoring `NavigationMethod.Pointer`.
- **`TimePicker` inset/height & focus** (`A2UiDefaultStyles.axaml`): `Padding="0"` on `TimePicker` stops `Fluent2Theme`'s `LayoutRoot.Margin = {TemplateBinding Padding}` from shrinking `PART_FlyoutButton` by `20×16` DIP; `:focus-within` / `:focus` sets `A2UiColorStrokeFocusBrush` while `FocusAdorner="{x:Null}"` removes the double black ring.
- **`TabItem:selected` underline** (`A2UiDefaultStyles.axaml`): `Width="NaN"` overrides `Fluent2Theme`'s `TabItemHeaderPillWidth` (`16` DIP) so the pipe spans the tab header.
- **`Modal` overlay** (`InteractiveCatalogEntries.cs`): 2-column `Grid("*,Auto")` places `closeBtn` (`Margin="0,-12,-12,0"`) in column `1` beside content in column `0`, eliminating the blank top row without risking text collision.
- **Stadium chips** (`TokenEmitters.cs`, `A2UiDefaultStyles.axaml`, `InputCatalogEntries.cs`): `A2UiRadiusPill` capped at `16` DIP with `MinHeight="32"`, `Padding="12,5"`, centered content, and `WrapPanel` `ItemSpacing = 6` / `LineSpacing = 6`.

## Tests Added or Updated

- `tests/A2Ui.Avalonia.Tests/Catalog/CheckHelperTests.cs::FieldLabel_LeftClick_FocusesTextFieldDateTimeSliderAndChoicePicker` — verifies left-clicking `FieldLabel` focuses `TextBox`, `CalendarDatePicker` (`IsKeyboardFocusWithin`), `Slider`, filterable `ChoicePicker` filter `TextBox`, and chip `ChoicePicker` first chip, and wires `AutomationProperties.GetLabeledBy`.
- `tests/A2Ui.Avalonia.Tests/Catalog/DefaultStylesTests.cs::ModalCloseButton_PreservesTransparentBackgroundAndZeroBorder` — asserts centered `HorizontalContentAlignment` / `VerticalContentAlignment`.
- `tests/A2Ui.Avalonia.Tests/Catalog/DefaultStylesTests.cs::ChoicePickerChip_UsesStadiumCornerRadiusCap` — asserts `CornerRadius(16)`, `MinHeight = 32`, and centered alignment.
- `tests/A2Ui.Avalonia.Tests/Catalog/DefaultStylesTests.cs::ModalCatalogEntry_OverlaysCloseButtonBesideContentInGrid` — asserts `Grid.ModalContent` column placement (`closeBtn` in column `1`, body in column `0`).
- `tests/A2Ui.Avalonia.Tests/Catalog/DefaultStylesTests.cs::ChoicePickerChips_UsesWrapPanelSpacingAndZeroChipMargin` — asserts `ItemSpacing = 6`, `LineSpacing = 6`, and zero chip `Margin`.
- `tests/A2Ui.Avalonia.VisualTests/FormAnatomyVisualTests.cs::CompositeDateTimeInput_InNarrowColumn_DoesNotOverlapOverflowOrMisalignHeights` — asserts `PART_FlyoutButton` matches `CalendarDatePicker` height/top within `1.5` DIP, fills `TimePicker` width within `1.0` DIP, clears `FocusAdorner`, and applies `A2UiColorStrokeFocusBrush` on focus across both `FluentTheme` and `Fluent2Theme`.
- `tests/A2Ui.Avalonia.VisualTests/DualHostThemePixelParityTests.cs::ButtonAccent_AndVisibleDivider_RenderExactBrandAndStrokePixels` — asserts `PART_SelectedPipe` spans inner tab width (`> 24` DIP) across both `FluentTheme` and `Fluent2Theme` in Light and Dark modes.
- Existing Modal structure tests updated from `StackPanel` to `Grid` in `AvaloniaKeyboardAndFocusE2eTests.cs`, `ModalPopupTests.cs`, and `UpstreamRefinementsAndAdapterConformanceTests.cs`; `A2UiRadiusPill` updated in `DesignTokenTests.cs`.

## Local Verification

- `dotnet run --project tools/A2Ui.TokenGen/A2Ui.TokenGen.csproj -- --check` → `tokengen: 4 generated files are up to date.` (exit `0`).
- `pwsh tools/verify.ps1 -Visual` → `verify: all steps passed` (exit `0`, `0` warnings, `0` errors):
  - Format (`A2Ui.slnx`): ok
  - Build (`A2Ui.slnx Release`): ok (`0` warnings, `0` errors)
  - `AgUi.Protocol.Tests`: `86/86`
  - `A2Ui.AgUi.Tests`: `18/18`
  - `A2Ui.Composer.Tests`: `75/75`
  - `A2Ui.Blazor.Tests`: `208/208`
  - `A2Ui.Core.Tests`: `1886/1886` (`387` skipped)
  - `A2Ui.Avalonia.Tests`: `853/853` (`1` skipped)
  - `A2Ui.Avalonia.VisualTests`: `114/114` (`0` skipped)

## Deviations from Assessment

- Used a 2-column `Grid("*,Auto")` (`ColumnSpacing = 8`) in `ModalCatalogEntry.Create` instead of a plain overlay `Panel`, guaranteeing zero collision between wide/short modal text and `closeBtn` while eliminating the blank header row.
- Expanded test updates beyond `assessment.md`'s initial list to include the 3 existing test files that cast `Modal`'s inner card child directly to `StackPanel` (`AvaloniaKeyboardAndFocusE2eTests.cs`, `ModalPopupTests.cs`, `UpstreamRefinementsAndAdapterConformanceTests.cs`).
- Credit Card bullet vertical offset (`Inter` `U+2022` x-height vs. cap-height digits) remains unchanged as recommended in `assessment.md` Open Question 1.
- Semi-transparent backdrop dimming behind Avalonia `Modal` (`assessment.md` Open Question 3) was not added.

## Follow-ups

- Decide Open Question 1 (`Inter` vs. wiring `A2UiFontFamilyBase` on desktop `A2UiSurface`) and Open Question 3 (optional modal backdrop dimming) if desired in a later change.
- Run `/speckit-bug-test slug=avalonia-rendering-and-focus-parity` and visually re-check the 7 `v1.0` gallery examples in `A2Ui.Avalonia.Gallery`.
