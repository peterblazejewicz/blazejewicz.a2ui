# Bug Fix: Avalonia TimePicker Alignment, Popup Selected Contrast, and Weather Emoji Colorization

- **Slug**: avalonia-timepicker-and-weather-icons
- **Fixed**: 2026-12-29
- **Assessment**: ./assessment.md
- **Status**: applied

## Summary

Fixed all three confirmed defects from `assessment.md`: vertically centered `TimePicker` display text with zero padding, eliminated `ListBoxItem` style leaks into `TimePickerPresenter` while aligning its highlight bar and selected foreground to `A2UiColorBrandBgBrush` / `A2UiColorBrandFgBrush`, and split `U+FE0F` emoji grapheme clusters into `Run`s with a cross-platform color emoji `FontFamily` in `AvaloniaMarkdownHelper`.

## Changes

| File | Change | Notes |
|------|--------|-------|
| `src/A2Ui.Avalonia/Themes/A2UiDefaultStyles.axaml` | modified | Narrowed `ListBoxItem` rules to `ListBox ListBoxItem`; added `StyleTrigger`-elevated (`[IsVisible=True]`) `TimePicker` display text centering/zero-padding and `TimePickerPresenter` `HighlightRect` brand brush rules; added `DateTimePickerPanel > ListBoxItem:selected` transparent background + `A2UiColorBrandFgBrush` rule |
| `samples/A2Ui.Avalonia.Gallery/App.axaml` | modified | Scoped gallery shell `ListBoxItem` rules to `ListBox ListBoxItem` so they cannot leak into `TimePickerPresenter` popups |
| `src/A2Ui.Avalonia/Catalog/Entries/AvaloniaMarkdownHelper.cs` | modified | Added `EmojiFontFamily` (`"Segoe UI Emoji, Apple Color Emoji, Noto Color Emoji"`) and `AppendTextRuns`/`CreateRun` to split only `U+FE0F` grapheme clusters into emoji-font `Run`s while preserving the `TextBlock.Text` fast path when no `U+FE0F` or Markdown formatting is present |
| `tests/A2Ui.Avalonia.Tests/Catalog/DefaultStylesTests.cs` | added test | Added `TimePicker_InsideSurface_CentersDisplayTextBlocksWithZeroPadding` verifying `VerticalAlignment.Center` and `Padding == Thickness(0)` on `PART_HourTextBlock` and `PART_MinuteTextBlock` |
| `tests/A2Ui.Avalonia.Tests/Catalog/TextCatalogEntryTests.cs` | added test | Added `TextCatalogEntry_WithEmojiVariationSelector_SplitsEmojiRunsWithEmojiFont` verifying fast path, standalone `U+FE0F`, mixed VS16 + non-VS16 text, bold Markdown weight preservation, and update reset back to `TextBlock.Text` |
| `tests/A2Ui.Avalonia.VisualTests/FormAnatomyVisualTests.cs` | modified / added test | Added `PART_HourTextBlock`/`PART_MinuteTextBlock` vertical midpoint alignment checks in `CompositeDateTimeInput_InNarrowColumn_DoesNotOverlapOverflowOrMisalignHeights`, and added `TimePickerPopup_SelectedItem_UsesBrandHighlightAndContrastingForeground` across `FluentTheme`/`Fluent2Theme` in Light/Dark |
| `tests/A2Ui.Avalonia.VisualTests/MediaAndMarkdownVisualTests.cs` | added test | Added `WeatherSunEmoji_WithVariationSelector16_RendersColorizedPixelsOnWindows` asserting real-Skia non-grayscale pixels (`chroma > 20`) for `"\u2600\ufe0f"` on Windows |

## Diff Highlights

- **`TimePicker` display text & popup `HighlightRect` priority** (`A2UiDefaultStyles.axaml`):
  - Added `[IsVisible=True]` (`PropertyEqualsSelector` / `StyleTrigger` priority) on `TimePicker[IsVisible=True] /template/ Grid#PART_FlyoutButtonContentGrid TextBlock`, `TimePickerPresenter[IsVisible=True] /template/ Border#HighlightRect`, and `TimePickerPresenter[IsVisible=True] /template/ Rectangle#HighlightRect` so they override template `{DynamicResource}` bindings (`TimePickerHostPadding`, `HighlightRect` accent) without adding unscoped `Style.Resources`.
  - Scoped `ListBoxItem` rules to `ListBox ListBoxItem` in both `A2UiDefaultStyles.axaml` and `samples/A2Ui.Avalonia.Gallery/App.axaml`.
  - Styled `a2ui|A2UiSurface TimePickerPresenter DateTimePickerPanel > ListBoxItem:selected /template/ ContentPresenter#PART_ContentPresenter` with `Background="Transparent"` and `Foreground="{DynamicResource A2UiColorBrandFgBrush}"`.
- **`U+FE0F` emoji run splitting** (`AvaloniaMarkdownHelper.cs`):
  - Uses `StringInfo.GetTextElementEnumerator` only when `text.Contains('\uFE0F')`, preserving `TextBlock.Text` for plain text without `U+FE0F` and inheriting `FontWeight`/`FontStyle` when null is passed for unformatted text (e.g., headings).

## Tests Added or Updated

- `tests/A2Ui.Avalonia.Tests/Catalog/DefaultStylesTests.cs::TimePicker_InsideSurface_CentersDisplayTextBlocksWithZeroPadding` — asserts `VerticalAlignment.Center` and `Thickness(0)` padding on `PART_HourTextBlock` and `PART_MinuteTextBlock`.
- `tests/A2Ui.Avalonia.Tests/Catalog/TextCatalogEntryTests.cs::TextCatalogEntry_WithEmojiVariationSelector_SplitsEmojiRunsWithEmojiFont` — asserts `TextBlock.Text` fast path for non-VS16 text, `EmojiFontFamily` `Run` isolation for `"\u2600\ufe0f"`, `FontWeight.Bold` preservation in Markdown, and clean revert on `Update`.
- `tests/A2Ui.Avalonia.VisualTests/FormAnatomyVisualTests.cs::CompositeDateTimeInput_InNarrowColumn_DoesNotOverlapOverflowOrMisalignHeights` — asserts `PART_HourTextBlock` and `PART_MinuteTextBlock` vertical midpoints match `PART_FlyoutButton` (`<= 1.5` DIP) and `CalendarDatePicker` `PART_TextBox` (`<= 2.0` DIP) across `FluentTheme` and `Fluent2Theme`.
- `tests/A2Ui.Avalonia.VisualTests/FormAnatomyVisualTests.cs::TimePickerPopup_SelectedItem_UsesBrandHighlightAndContrastingForeground` — opens `PART_Popup` across both `FluentTheme` and `Fluent2Theme` in Light and Dark themes; asserts `HighlightRect` matches `A2UiColorBrandBgBrush`, selected `PART_ContentPresenter` background is transparent (`A == 0`), and `Foreground` matches `A2UiColorBrandFgBrush`.
- `tests/A2Ui.Avalonia.VisualTests/MediaAndMarkdownVisualTests.cs::WeatherSunEmoji_WithVariationSelector16_RendersColorizedPixelsOnWindows` — real-Skia Dark-theme check asserting `"\u2600\ufe0f"` renders non-background pixels and non-grayscale color pixels (`chroma > 20`) on Windows.

## Local Verification

- `pwsh tools/verify.ps1 -Visual` → `verify: all steps passed` (exit `0`, `0` warnings, `0` errors):
  - Format (`A2Ui.slnx`): ok
  - Build (`A2Ui.slnx Release`): ok (`0` warnings, `0` errors)
  - `AgUi.Protocol.Tests`: `86/86`
  - `A2Ui.AgUi.Tests`: `18/18`
  - `A2Ui.Composer.Tests`: `75/75`
  - `A2Ui.Blazor.Tests`: `208/208`
  - `A2Ui.Core.Tests`: `1886/1886` (`387` skipped)
  - `A2Ui.Avalonia.Tests`: `856/856` (`1` skipped)
  - `A2Ui.Avalonia.VisualTests`: `119/119` (`0` skipped)
- Note: An intermediate `verify.ps1 -Visual` run hit a transient CPU-jitter failure in unrelated `ConformanceMessageProcessorTests.ConformanceYaml_MessageProcessorScaling_GrowthBound` (`ratio=8.26 > max_ratio=8`); the subsequent full `verify.ps1 -Visual` run passed completely.

## Deviations from Assessment

- Added `[IsVisible=True]` (`PropertyEqualsActivator` → `BindingPriority.StyleTrigger`) to the `TimePicker` `PART_FlyoutButtonContentGrid TextBlock` and `TimePickerPresenter` `HighlightRect` selectors in `A2UiDefaultStyles.axaml`: template `{DynamicResource}` bindings (`TimePickerHostPadding` and `HighlightRect` accent brush) attach at `BindingPriority.Template`, which overrides plain `Style`-priority setters.
- Added the Windows color-emoji real-Skia pixel test in `tests/A2Ui.Avalonia.VisualTests/MediaAndMarkdownVisualTests.cs` (alongside existing media/markdown pixel tests).
- No changes made to `catalogs/basic/v1/examples/weather-current.json` (read-only upstream reference) or `.specify/bugs/avalonia-timepicker-and-weather-icons/assessment.md`.

## Follow-ups

- Run `/speckit-bug-test slug=avalonia-timepicker-and-weather-icons` to capture and visually inspect updated `forms` and `weather-current` frames and record `test.md`.
