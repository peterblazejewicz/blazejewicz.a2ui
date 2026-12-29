# Bug Assessment: Avalonia TimePicker Alignment, Popup Selected Contrast, and Weather Emoji Colorization

- **Slug**: avalonia-timepicker-and-weather-icons
- **Created**: 2026-12-29
- **Source**: pasted text + 5 attached screenshots from `A2Ui.Avalonia.Gallery`
- **Verdict**: valid
- **Severity**: medium

## Report (verbatim or summarized)

> minor issues:
> - time picker text not aligned
> - time picker font color for 'selected' not aligned with theming, not visible really in the screenshot
> - icons are not colorized, except of the 'selected' day in weather report card

Five screenshots from `A2Ui.Avalonia.Gallery` accompany the report:
1. `Live Invitation Builder` (`19 | 00` in `TimePicker` beside `07/15/25` in `CalendarDatePicker`): hour and minute text sit noticeably high inside `TimePicker` compared with vertically centered `07/15/25`.
2. `Task Card` (`Due` row with `12/15/25` and `17 | 00`): same upward vertical offset of `17` and `00` inside `TimePicker`.
3. Open `TimePicker` popup in Light theme: selected row (`17` / `00`) shows a light-gray rounded box on top of the blue highlight bar with near-invisible white text.
4. Open `TimePicker` popup in Dark theme: selected row (`17` / `00`) shows a dark-gray rounded box on top of a light-blue highlight bar with near-invisible black text.
5. `Weather Current` (`Austin, TX`, Dark theme): `Tue`, `Wed`, `Fri`, `Sat` sun icons render monochrome white (`☀`), while `Thu` (`71°`) renders a colorized partly cloudy emoji (`⛅`).

## Symptom

1. **`TimePicker` display text vertical misalignment**: Hour and minute text (`19 | 00`, `17 | 00`) sits near the top edge of `TimePicker` instead of vertically centered like the adjacent `CalendarDatePicker` text (`07/15/25`, `12/15/25`).
2. **`TimePicker` popup selected item contrast and theming**: When `TimePicker`'s popup opens, the selected hour/minute `ListBoxItem` renders an opaque gray background (`#EBEBEB` in Light, `#383838` in Dark) over the blue highlight bar while keeping on-accent text (`#FFFFFF` in Light, `#000000` in Dark), making the selected time nearly unreadable in both Light and Dark themes. The highlight bar behind it also uses the host theme's system accent rather than A2UI's `A2UiColorBrandBgBrush`.
3. **Weather forecast emoji icons monochrome except Thursday**: In `catalogs/basic/v1/examples/weather-current.json`, all five forecast icons are `Text` components (not `Icon` components), and Thursday (`71°`, `"\u26c5"` `⛅`) is simply the one partly cloudy day rather than a "selected" day. The four sunny days use `"\u2600\ufe0f"` (`U+2600` + `U+FE0F` Variation Selector-16 for color emoji presentation) yet render as monochrome white outline glyphs (`☀`) on Windows while `"\u26c5"` renders as a color emoji (`⛅`).

## Reproduction

1. Run `dotnet run --project samples/A2Ui.Avalonia.Gallery/A2Ui.Avalonia.Gallery.csproj --configuration Release` on Windows.
2. Select `15. Live Invitation Builder` (`v1.0`) or a task card with a `DateTimeInput` (`enableDate: true, enableTime: true`): observe `19 | 00` / `17 | 00` sitting high inside `TimePicker` relative to the vertically centered `CalendarDatePicker` text.
3. Click the `TimePicker` to open its wheel popup in both Light and Dark themes: observe the selected row displaying a gray box over the blue highlight strip with white-on-light-gray (Light) or black-on-dark-gray (Dark) text.
4. Select `Weather Current` (`catalogs/basic/v1/examples/weather-current.json`) in Dark (or Light) theme: observe `Tue`/`Wed`/`Fri`/`Sat` (`\u2600\ufe0f`) rendering as monochrome outlines while `Thu` (`\u26c5`) renders as a color emoji.

## Suspected Code Paths

- `src/A2Ui.Avalonia/Themes/A2UiDefaultStyles.axaml:214-219` and `:344-355` — Styles `TimePicker` and `PART_FlyoutButton` inside `A2UiSurface`, but does not override `VerticalAlignment` or `Padding` on `PART_FlyoutButtonContentGrid`'s `TextBlock` parts (`PART_HourTextBlock`, `PART_MinuteTextBlock`, `PART_SecondTextBlock`, `PART_PeriodTextBlock`). Both `Avalonia.Themes.Fluent` and `Avalonia.Themes.Fluent2` define `TimePickerHostPadding` (assumed `Thickness(0, 3, 0, 6)` with default `VerticalAlignment="Stretch"`, pushing the text toward the top of the `32` DIP box; verified by the `DefaultStylesTests` / `FormAnatomyVisualTests` alignment checks).
- `src/A2Ui.Avalonia/Themes/A2UiDefaultStyles.axaml:226-234` — Descendant selector `a2ui|A2UiSurface ListBoxItem:selected /template/ ContentPresenter#PART_ContentPresenter` sets `Background` to `{DynamicResource A2UiColorBgSubtleBrush}` (`#EBEBEB` Light / `#383838` Dark). Because `DateTimePickerPanel` creates `ListBoxItem` children inside `TimePicker`'s logical child `PART_Popup`, this rule overrides `FluentDateTimePickerItem`'s transparent `PART_ContentPresenter` background while leaving its on-accent `Foreground` (`DatePickerFlyoutPresenterHighlightForeground` in `Fluent2Theme`; `FluentTheme` `12.2.2` does not define that key) intact over the accent `HighlightRect`.
- `samples/A2Ui.Avalonia.Gallery/App.axaml:12-25` — Unscoped application-level `ListBoxItem:selected /template/ ContentPresenter` (`GallerySelectedItemBackground`), `ListBoxItem:selected Border`, and `ListBoxItem` (`Padding="0"`) styles also match `DateTimePickerPanel > ListBoxItem` inside popups and would leak into `TimePickerPresenter` once `A2UiDefaultStyles.axaml:226` stops overriding them.
- `src/A2Ui.Avalonia/Catalog/Entries/AvaloniaMarkdownHelper.cs:72-124` and `src/A2Ui.Avalonia/Catalog/Entries/TextCatalogEntry.cs:22-27` — Plain text (including `"\u2600\ufe0f"` from `catalogs/basic/v1/examples/weather-current.json:135,140,150,155`) is assigned directly to `TextBlock.Text` without emoji font selection for `U+FE0F` sequences.
- `samples/A2Ui.Avalonia.Gallery/Program.cs:57` — Configures `.WithInterFont()` with no emoji `FontFallbacks`. In Avalonia `12.2.2`, `Avalonia.Skia.FontManagerImpl` defines `TryMatchCharacter` calling `MatchCharacter` (unverified runtime assumption: matches one codepoint at a time without trailing `U+FE0F`, so on Windows DirectWrite `U+2600` resolves to monochrome `Segoe UI Symbol` whereas `U+26C5` resolves to color `Segoe UI Emoji`; verify via the Windows real-Skia test in `A2Ui.Avalonia.VisualTests`).
- `catalogs/basic/v1/examples/weather-current.json:102-108,132-158` (read-only upstream reference) — Defines `day_icon` as a `Text` component bound to `"\u2600\ufe0f"` (4 days) and `"\u26c5"` (Thursday).

## Root Cause Hypothesis

All three issues stem from distinct Avalonia styling/text-shaping mechanisms (**confidence: high**):

1. **`TimePicker` text alignment**: In both `FluentTheme` and `Fluent2Theme`, `TimePicker`'s template hosts `PART_HourTextBlock`, `PART_MinuteTextBlock`, `PART_SecondTextBlock`, and `PART_PeriodTextBlock` inside stretched `Border`s with `Padding="{DynamicResource TimePickerHostPadding}"` (`0,3,0,6`) and no `VerticalAlignment="Center"`, so text sits `3` DIP below the top edge rather than centered in the `32` DIP control.
2. **`TimePicker` popup selected contrast**: `DateTimePickerPanel` builds its scroll wheel from `ListBoxItem` controls styled with a transparent `PART_ContentPresenter` over `HighlightRect` (`Border#HighlightRect` in `Fluent2Theme`, `Rectangle#HighlightRect` in `FluentTheme`) and on-accent foreground (`DatePickerFlyoutPresenterHighlightForeground` in `Fluent2Theme`; `FluentTheme` `12.2.2` does not define that key). The overly broad selector `a2ui|A2UiSurface ListBoxItem:selected /template/ ContentPresenter#PART_ContentPresenter` in `A2UiDefaultStyles.axaml:226` paints opaque `A2UiColorBgSubtleBrush` over `HighlightRect` behind that on-accent text, and `samples/A2Ui.Avalonia.Gallery/App.axaml:12-25` has unscoped `ListBoxItem` rules that would similarly leak into the popup. Additionally, `HighlightRect` uses the host theme's accent brush instead of `A2UiColorBrandBgBrush`.
3. **Weather emoji monochrome rendering**: `weather-current.json` renders weather icons as `Text` containing `"\u2600\ufe0f"` and `"\u26c5"`. Runtime assumption (to be verified by the Windows real-Skia test in `A2Ui.Avalonia.VisualTests`): because Avalonia's Skia `FontManagerImpl.TryMatchCharacter` resolves single codepoints without `U+FE0F` variation selector context, Windows DirectWrite maps `U+2600` to monochrome `Segoe UI Symbol` while `U+26C5` maps to color `Segoe UI Emoji`.

## Proposed Remediation

**Preferred**:

1. **Vertically center `TimePicker` display text** (`src/A2Ui.Avalonia/Themes/A2UiDefaultStyles.axaml`):
   - Add a style targeting `a2ui|A2UiSurface TimePicker /template/ Grid#PART_FlyoutButtonContentGrid TextBlock` setting `VerticalAlignment="Center"` and `Padding="0"`, aligning `PART_HourTextBlock`, `PART_MinuteTextBlock`, `PART_SecondTextBlock`, and `PART_PeriodTextBlock` vertically with sibling `CalendarDatePicker` text across both `FluentTheme` and `Fluent2Theme`.
2. **Eliminate `ListBoxItem` style leak into `TimePickerPresenter` and align popup highlight with A2UI brand tokens** (`src/A2Ui.Avalonia/Themes/A2UiDefaultStyles.axaml` and `samples/A2Ui.Avalonia.Gallery/App.axaml`):
   - Narrow `A2UiDefaultStyles.axaml:226-234` from `a2ui|A2UiSurface ListBoxItem...` to `a2ui|A2UiSurface ListBox ListBoxItem...` so regular `ListBox` controls inside `A2UiSurface` keep DTCG styling (`DefaultStylesTests.ComboBoxAndListBoxItem_InsideSurface_ApplyDtcgInputAndAccentTokens` and `DualThemeCompatibilityTests` stay green) while `DateTimePickerPanel > ListBoxItem` is excluded.
   - Add explicit `TimePickerPresenter` styles under `a2ui|A2UiSurface` in `A2UiDefaultStyles.axaml`:
     - `a2ui|A2UiSurface TimePickerPresenter /template/ Border#HighlightRect` (`Background="{DynamicResource A2UiColorBrandBgBrush}"` for `Fluent2Theme`) and `a2ui|A2UiSurface TimePickerPresenter /template/ Rectangle#HighlightRect` (`Fill="{DynamicResource A2UiColorBrandBgBrush}"` for `FluentTheme`).
     - `a2ui|A2UiSurface TimePickerPresenter DateTimePickerPanel > ListBoxItem:selected /template/ ContentPresenter#PART_ContentPresenter` setting `Background="Transparent"` and `Foreground="{DynamicResource A2UiColorBrandFgBrush}"` so selected popup items always have accessible brand-on-brand contrast even when host applications define unscoped `ListBoxItem` styles.
   - Scope `samples/A2Ui.Avalonia.Gallery/App.axaml:12-25` from `ListBoxItem...` to `ListBox ListBoxItem...` so gallery shell styles do not leak `GallerySelectedItemBackground` or `Padding="0"` into `DateTimePickerPanel` popups.
3. **Honor `U+FE0F` emoji presentation in Avalonia `Text` runs** (`src/A2Ui.Avalonia/Catalog/Entries/AvaloniaMarkdownHelper.cs`):
   - When rendering text (plain text or Markdown inline text runs) that contains `U+FE0F` (Variation Selector-16), split the text into `TextBlock.Inlines` `Run`s and apply a cross-platform color emoji `FontFamily` (`"Segoe UI Emoji, Apple Color Emoji, Noto Color Emoji"`) to each grapheme cluster containing `U+FE0F` (preserving the single-`TextBlock.Text` fast path when no `U+FE0F` and no Markdown formatting are present).
   - **Platform assumption to verify**: Confirm on Windows (real Skia in `A2Ui.Avalonia.VisualTests`) that a `Run` with `"Segoe UI Emoji, Apple Color Emoji, Noto Color Emoji"` renders `"\u2600\ufe0f"` with non-grayscale color pixels (`max(R,G,B) - min(R,G,B) > 20`), and verify graceful fallback on headless Linux CI without `Segoe UI Emoji` (no crash or missing-glyph regression).

**Alternatives**:
- *Global emoji font fallback (`FontManagerOptions.FontFallbacks` or appending emoji fonts to `A2UiFontFamilyBase`)*: Simpler than splitting `U+FE0F` runs, but affects all BMP symbols in `U+2600..U+27BF` even without `U+FE0F` (risking unintentional colorization of monochrome symbols like `⚠`, `✓`, or `★`), and `FontManagerOptions` would only fix host apps that opt in rather than every consumer of `Blazejewicz.A2Ui.Avalonia`.
- *Leave `TimePickerPresenter` `HighlightRect` on host theme accent instead of `A2UiColorBrandBgBrush`*: Removing the `ListBoxItem` leak alone restores readability against the host accent, but leaves Dark mode and Composer preset popups using the OS system accent instead of A2UI's brand tokens.

**Files likely to change**:
- `src/A2Ui.Avalonia/Themes/A2UiDefaultStyles.axaml`
- `src/A2Ui.Avalonia/Catalog/Entries/AvaloniaMarkdownHelper.cs`
- `samples/A2Ui.Avalonia.Gallery/App.axaml`
- `tests/A2Ui.Avalonia.Tests/Catalog/DefaultStylesTests.cs`
- `tests/A2Ui.Avalonia.Tests/Catalog/TextCatalogEntryTests.cs` (or `MarkdownAndMediaParityTests.cs`)
- `tests/A2Ui.Avalonia.VisualTests/FormAnatomyVisualTests.cs`

**Tests to add or update**:
- `tests/A2Ui.Avalonia.VisualTests/FormAnatomyVisualTests.cs`:
  - Assert `TimePicker` `PART_HourTextBlock` and `PART_MinuteTextBlock` vertical midpoints match `PART_FlyoutButton`'s vertical midpoint (and sibling `CalendarDatePicker` `PART_TextBox` midpoint) within `1.5` DIP across both `FluentTheme` and `Fluent2Theme`.
  - Open `TimePicker`'s popup (`PART_Popup.IsOpen = true` / click `PART_FlyoutButton`) across both `FluentTheme` and `Fluent2Theme` in Light and Dark themes; assert `HighlightRect` uses `A2UiColorBrandBgBrush`, the selected `DateTimePickerPanel > ListBoxItem`'s `PART_ContentPresenter` has `Transparent` background (alpha `0`), and its `Foreground` matches `A2UiColorBrandFgBrush`.
- `tests/A2Ui.Avalonia.Tests/Catalog/DefaultStylesTests.cs`:
  - Verify `ComboBoxAndListBoxItem_InsideSurface_ApplyDtcgInputAndAccentTokens` continues to pass after scoping `A2UiDefaultStyles.axaml:226-234` to `a2ui|A2UiSurface ListBox ListBoxItem`.
  - Verify `TimePicker` template `TextBlock`s have `VerticalAlignment == Center` and `Padding == Thickness(0)`.
- `tests/A2Ui.Avalonia.Tests/Catalog/` (`TextCatalogEntryTests` / `MarkdownAndMediaParityTests`):
  - Verify plain text without `U+FE0F` stays on the `TextBlock.Text` fast path (`Inlines` empty), while text containing `"\u2600\ufe0f"` splits into emoji `Run`(s) using the color emoji `FontFamily` without altering surrounding text runs or monochrome symbols lacking `U+FE0F`.
- `tests/A2Ui.Avalonia.VisualTests/`:
  - Real-Skia pixel check confirming `"\u2600\ufe0f"` renders colorized (non-grayscale) pixels when a color emoji font is installed on the host OS.

## Risks & Considerations

- **Logical tree scope of `TimePicker` `Popup`**: Verified via screenshot evidence (`#EBEBEB` / `#383838` `A2UiColorBgSubtleBrush` matching `a2ui|A2UiSurface ListBoxItem:selected`) that `TimePicker`'s `PART_Popup` inherits `A2UiSurface` as a logical ancestor; verify in both `FluentTheme` and `Fluent2Theme` tests that `TimePickerPresenter` selectors apply when the popup opens.
- **Cross-platform emoji font availability**: `Segoe UI Emoji` exists on Windows, `Apple Color Emoji` on macOS, and `Noto Color Emoji` on most Linux desktops, but minimal headless Linux CI containers may lack color emoji fonts; any pixel colorization test in `A2Ui.Avalonia.VisualTests` should verify gracefully or guard against environments where no color emoji font is installed.
- **Existing `TextBlock.Text` callers/tests**: Splitting `Inlines` only when `text.Contains('\uFE0F')` ensures zero behavior change for plain text without `U+FE0F` (preserving existing tests that assert `TextBlock.Text` directly).
- **Upstream read-only invariant**: `catalogs/basic/v1/examples/weather-current.json` must NOT be modified.

## Open Questions

- [NEEDS CLARIFICATION: For `TimePickerPresenter` (`HighlightRect` and selected item foreground), do you prefer aligning with A2UI's `A2UiColorBrandBgBrush` / `A2UiColorBrandFgBrush` (consistent across Fluent 2 & Composer presets in Light/Dark), or preserving the host theme's highlight brushes (`AccentFillColorDefaultBrush` / `DatePickerFlyoutPresenterHighlightForeground` in `Fluent2Theme`; `FluentTheme` `12.2.2` uses different keys)?]
- [NEEDS CLARIFICATION: For weather / `U+FE0F` emoji colorization, do you prefer the surgical `U+FE0F` `Run` split in `AvaloniaMarkdownHelper` (keeps non-VS16 symbols like `⚠`/`★`/`✓` monochrome), or adding an emoji fallback font globally?]
