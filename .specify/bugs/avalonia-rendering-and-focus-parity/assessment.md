# Bug Assessment: Avalonia Rendering, Alignment, and Form Label Focus Parity

- **Slug**: avalonia-rendering-and-focus-parity
- **Created**: 2026-12-29
- **Source**: pasted text + 12 user-uploaded Avalonia Local Gallery screenshots
- **Verdict**: valid
- **Severity**: medium

## Report (verbatim or summarized)

> please review avalonia issues with rendering from the screenshots and propose fixes before we continue
> for example:
> - in Blazor/Angular, clicking a label in the form puts focus into the associated text input, this does not work in Avalonia version
> - some controls are misalinged, for example notice credit card numbers are not aligned vertically (last segment is off)
> and so on

Indexed screenshots from Avalonia Local Gallery (`Fluent2Theme`, Light mode, `v1.0` examples):

1. `9. Credit Card` (`catalogs/basic/v1/examples/credit-card.json`) — `"•••• •••• •••• 4242"` bullet vs. digit vertical alignment.
2. `15. Live Invitation Builder` (`catalogs/basic/v1/examples/live-invitation-builder.json`) + `Location` chips close-up — `CalendarDatePicker` taller than `TimePicker`, chips slightly elliptical / `2px` indented, labels non-interactive.
3. `18. Modal` (`catalogs/basic/v1/examples/modal.json`) + close-up — `×` close glyph shifted left inside its hover box plus a large empty top band above modal content.
4. `25. Recipe Card` (`catalogs/basic/v1/examples/recipe-card.json`) + tab header close-up — `Overview` selected underline pill remains narrow (`~16px`) instead of spanning the tab width.
5. `28. Software Purchase` (`catalogs/basic/v1/examples/software-purchase.json`) + `Annual`/`Monthly` chips close-up — short chips look slightly oval and `2px` inset from the right edge.
6. `32. Task Card` (`catalogs/basic/v1/examples/task-card.json`) + `Due` close-up — `TimePicker` ~16px shorter than `CalendarDatePicker`, horizontally inset, and showing a heavy double black focus ring when focused.
7. `Advanced Form Validator` (`catalogs/basic/v1/examples/advanced-form-validator.json`) — clicking `"Email Address"` label does not focus the associated `TextBox`.

## Symptom

Six distinct Avalonia rendering/interaction defects appear across `v1.0` gallery examples compared to Blazor and upstream Angular, while one reported visual shift (Credit Card bullet vertical offset) stems from `Inter` font glyph metrics rather than multi-control layout:

1. **Form label click-to-focus missing**: Clicking `FieldLabel` on `TextField`, `DateTimeInput`, `Slider`, or `ChoicePicker` does not focus the associated input (unlike `<label for="...">` in Blazor/Angular).
2. **`TimePicker` shorter & inset vs. `CalendarDatePicker`, plus heavy double focus ring**: In composite `DateTimeInput` (`live-invitation-builder.json`, `task-card.json`), `TimePicker` renders ~16px shorter and 10px inset on left/right compared to `CalendarDatePicker`, and shows an unstyled double black focus ring when focused.
3. **`TabItem:selected` underline stuck at 16px pill**: In `recipe-card.json`, `Overview`'s active underline remains a tiny 16px dash under `Fluent2Theme` despite `HorizontalAlignment="Stretch"`.
4. **`Modal` close button (`×`) off-center and excessive top spacing**: In `modal.json`, `×` sits ~7px left of center inside its hover box (`X: 455..467`, mid `461` vs. hover box `X: 446..490`, mid `468`), and stacking `closeBtn` inside `StackPanel.ModalContent` reserves an oversized empty band above modal content.
5. **`ChoicePicker` chips slightly elliptical on short labels & `2px` misaligned**: Short chips (`Annual`, `Monthly`, `Location`) have `A2UiRadiusPill = 18` DIP (> half of ~30–32px chip height, causing elliptical ends), lack explicit symmetric padding/`MinHeight`/`HorizontalContentAlignment`/`VerticalContentAlignment`, and use per-chip `Margin="2"` instead of `WrapPanel.ItemSpacing`/`LineSpacing`.
6. **Credit Card `"•••• •••• •••• 4242"` bullet vertical offset (font-metric nuance, not a layout bug)**: `credit-card.json` puts `"•••• •••• •••• 4242"` in a single `TextBlock`. In `Inter` (loaded via `.WithInterFont()`), `U+2022` (`•`) centers on lowercase x-height (`Y: 309..318`, mid `313.5`) whereas cap-height digits `4242` span `Y: 304..321` (mid `312.5`), creating a subtle visual offset relative to `Segoe UI`.

Expected behavior: clicking any form label focuses its input control; composite `CalendarDatePicker` and `TimePicker` share identical height, flush edges, and themed focus border; selected tab underline spans the tab width; modal `×` is centered within its hover target and overlaid neatly at top-right without an oversized blank top row; chips have true semicircular stadium ends and flush spacing; and font-metric differences remain explicitly decided.

## Reproduction

1. Run `dotnet run --project samples/A2Ui.Avalonia.Gallery/A2Ui.Avalonia.Gallery.csproj --configuration Release` (default `Fluent2Theme`, Light mode).
2. Switch to version `v1.0`.
3. Select each example to observe the corresponding issue:
   - `advanced-form-validator.json`: click the `"Email Address"` label; verify the `TextBox` does not receive focus.
   - `live-invitation-builder.json`: inspect the `Event Date & Time` picker pair, `Location` chips alignment/shape, and label click behavior.
   - `task-card.json`: inspect the `Due` picker pair and focus the `TimePicker` to observe the height mismatch, horizontal inset, and double black focus ring.
   - `recipe-card.json`: inspect the active `Overview` tab underline width.
   - `modal.json`: open the modal and hover the `×` close button to observe left-shifted glyph alignment and top spacing above modal content.
   - `software-purchase.json`: inspect the `Annual` and `Monthly` chips shape and right-edge inset.
   - `credit-card.json`: inspect vertical alignment between `•` bullets and `4242` digits.

## Suspected Code Paths

- `src/A2Ui.Avalonia/Catalog/Entries/CheckHelper.cs:51,114` — `ApplyChecks` and `UpdateFieldLabel` emit a non-interactive `TextBlock` (`Classes = { LabelClass }`) without `PointerPressed` focus transfer or `AutomationProperties.LabeledBy`.
- `src/A2Ui.Avalonia/Catalog/Entries/InputCatalogEntries.cs:1459-1489` — `SliderCatalogEntry.UpdateHeaderLabel` emits a plain `TextBlock` (`FieldLabel`) without click-to-focus wiring to the `Slider`.
- `src/A2Ui.Avalonia/Themes/A2UiDefaultStyles.axaml:200-207,212-216,336-346` — `Padding="{DynamicResource A2UiControlInputPadding}"` (`10,8`) is applied to `TimePicker`, whose `Fluent2Theme` template binds `LayoutRoot.Margin` to `TemplateBinding Padding` (shrinking `PART_FlyoutButton` by `20px` horizontally and `16px` vertically); `TimePicker` also lacks a `:focus` / `:focus-within` border override matching `TextBox` (`A2UiColorStrokeFocusBrush`).
- `src/A2Ui.Avalonia/Themes/A2UiDefaultStyles.axaml:451-458` — `TabItem:selected /template/ Rectangle#PART_SelectedPipe` sets `HorizontalAlignment="Stretch"` without resetting `Width="NaN"`, so `Fluent2Theme`'s `TabItemHeaderPill` (`Width="{DynamicResource TabItemHeaderPillWidth}"` = `16`) keeps the pipe fixed at `16` DIP.
- `src/A2Ui.Avalonia/Themes/A2UiDefaultStyles.axaml:349-368` — `Border.ModalCard Button.ModalClose` and `a2ui|A2UiSurface Button.ModalClose` omit `HorizontalContentAlignment="Center"` and `VerticalContentAlignment="Center"`, leaving Avalonia's default left alignment so `×` shifts left when `MinWidth="30"` exceeds the glyph width.
- `src/A2Ui.Avalonia/Catalog/Entries/InteractiveCatalogEntries.cs:206-228` — `ModalCatalogEntry.Create` places `closeBtn` (`Margin = new Thickness(0, -8, -8, 0)`) as the first child of `StackPanel.ModalContent` above `renderedContent`, reserving a full vertical row plus `A2UiSpaceS` spacing above modal content instead of overlaying `closeBtn` at top-right.
- `src/A2Ui.Avalonia/Themes/A2UiDefaultStyles.axaml:461-472`, `src/A2Ui.Avalonia/Catalog/Entries/InputCatalogEntries.cs:861,1028`, `tools/A2Ui.TokenGen/TokenEmitters.cs:234` — `ToggleButton.chip` omits explicit `Padding`, `MinHeight`, `HorizontalContentAlignment`, and `VerticalContentAlignment`; `A2UiRadiusPill` is capped at `18` DIP (> half of `32` DIP height, causing elliptical corners on short labels); `PopulateOptionsHost` uses per-chip `Margin = new Thickness(2)` instead of `WrapPanel.ItemSpacing` / `LineSpacing`.
- `catalogs/basic/v1/examples/credit-card.json:108` & `samples/A2Ui.Avalonia.Gallery/Program.cs:57` — single `TextBlock` containing `"\u2022\u2022\u2022\u2022 \u2022\u2022\u2022\u2022 \u2022\u2022\u2022\u2022 4242"` rendered in `Inter` (`.WithInterFont()`) because `A2UiDefaultStyles.axaml` intentionally leaves `A2UiFontFamilyBase` unused (allowlisted in `UnusedTokenInvariantTests`).

## Root Cause Hypothesis

Confidence: **high**. Each confirmed defect maps directly to a concrete Avalonia template-part, layout, or missing interaction rule verified in source and compiled `Avalonia.Themes.Fluent2` (`12.2.2`) templates:
- Form labels are static `TextBlock` elements with no pointer handler or `LabeledBy` linkage.
- `Fluent2Theme`'s `TimePicker` template maps `TemplatedControl.Padding` directly to `LayoutRoot.Margin`, so applying `A2UiControlInputPadding` (`10,8`) shrinks and insets `PART_FlyoutButton` inside `TimePicker`'s outer bounds and leaves Avalonia's default focus adorner unstyled.
- `Fluent2Theme`'s `TabItemHeaderPill` sets `Width` from `TabItemHeaderPillWidth` (`16`), which overrides `HorizontalAlignment="Stretch"` unless `Width="NaN"` is explicitly set.
- `Button.ModalClose` inherits left content alignment while sitting inside a vertical `StackPanel.ModalContent` row above modal content, producing both off-center `×` placement and an oversized blank top band.
- `ToggleButton.chip` relies on implicit sizing and `Margin="2"` per chip while `A2UiRadiusPill` (`18` DIP) exceeds half the `32` DIP control height.
- Credit Card's `•••• 4242` string is a single `TextBlock` in `Inter`; the ~1px vertical midpoint difference (`313.5` vs. `312.5` in Screenshot 0) is caused by `Inter`'s `U+2022` bullet glyph centering on x-height rather than cap height.

*Unverified assumptions*: Exact focus-adorner rendering differences between `FluentTheme` and `Fluent2Theme` for `TimePicker` (`PART_FlyoutButton`) must be verified at fix time in `FormAnatomyVisualTests` and `DualHostThemePixelParityTests`. `Avalonia.Themes.Fluent2` (`12.2.2`) template details (`TimePicker` `LayoutRoot.Margin`, `TabItemHeaderPillWidth = 16`) and `WrapPanel.ItemSpacing` / `LineSpacing` behavior were not verified in repository source and must be confirmed by build/tests (`FormAnatomyVisualTests`, `DualHostThemePixelParityTests`, `DefaultStylesTests`).

## Proposed Remediation

**Preferred**:

1. **Label click-to-focus**: Wire left-click `PointerPressed` on `TextBlock.FieldLabel` (in `CheckHelper` and `SliderCatalogEntry.UpdateHeaderLabel`) to focus the associated focusable input (`TextBox`, `CalendarDatePicker`, `TimePicker`, `Slider`, or first focusable descendant in `DateTimeComposite` / `ChoicePicker`) and set `AutomationProperties.SetLabeledBy(focusTarget, labelTextBlock)`. This preserves the `TextBlock.FieldLabel` public styling hook documented in `docs/theming.md` and avoids `Label`/`AccessText` underscore-swallowing and `Fluent2Theme` `Label` default padding.
2. **`TimePicker` height, alignment & focus**: Remove `TimePicker` from the `Padding="{DynamicResource A2UiControlInputPadding}"` setter in `A2UiDefaultStyles.axaml` (set `Padding="0"` on `TimePicker`), match `TimePicker` outer height to `CalendarDatePicker` via `PART_FlyoutButton` vertical padding/min-height across both `FluentTheme` and `Fluent2Theme`, and align `TimePicker` focus visuals (`FocusAdorner="{x:Null}"` on `PART_FlyoutButton` + `:focus` / `:focus-within` border brush `A2UiColorStrokeFocusBrush`, verified against both themes for WCAG 2.2 AA non-text focus contrast).
3. **`TabItem:selected` full-width underline**: Add `<Setter Property="Width" Value="NaN" />` to `a2ui|A2UiSurface TabItem:selected /template/ Rectangle#PART_SelectedPipe` and `Border#PART_SelectedPipe` in `A2UiDefaultStyles.axaml`.
4. **`Modal` close button centering & overlay layout**: Add `HorizontalContentAlignment="Center"` and `VerticalContentAlignment="Center"` to `Button.ModalClose` (and `a2ui|A2UiSurface Button`) in `A2UiDefaultStyles.axaml`. Replace `StackPanel.ModalContent` in `ModalCatalogEntry.Create` with an overlay `Panel` (or `Grid`) placing `closeBtn` at top-right (`HorizontalAlignment.Right`, `VerticalAlignment.Top`, `ZIndex = 1`, tucked cleanly inside `Border.ModalCard`'s `24px` padding) while preserving top-right clearance so modal content does not collide with `×`.
5. **`ChoicePicker` chips geometry & flush alignment**: Style `ToggleButton.chip` with explicit `MinHeight="{DynamicResource A2UiControlMinHeight}"` (`32`), symmetric `Padding="12,5"` (or `12,6`), `HorizontalContentAlignment="Center"`, and `VerticalContentAlignment="Center"`. Adjust the Avalonia `radius.pill` cap in `tools/A2Ui.TokenGen/TokenEmitters.cs:234` from `18` to `16` DIP (`MinHeight / 2`, producing true semicircular stadium ends with `rx == ry == 16`) and regenerate `src/A2Ui.Avalonia/Themes/A2UiTokens.axaml`. Replace per-chip `Margin = new Thickness(2)` in `InputCatalogEntries.cs:1028` with `ItemSpacing = 6` and `LineSpacing = 6` on `WrapPanel.ChoiceChips` (`CreateChipsHost`) so chips align flush with labels and card edges.
6. **Credit Card bullet vertical offset (keep `Inter` by default)**: Do not edit read-only `catalogs/basic/v1/examples/credit-card.json` or force system fonts on `A2UiSurface` without a decision, since `Inter` is intentionally bundled in `VisualTests` (and desktop samples `Gallery`/`Shell`) for cross-OS visual determinism (`docs/theming.md`). Resolve via Open Question 1 below.

**Alternatives**:
- For label click-to-focus: Use `Avalonia.Controls.Label` with `Target` wrapping `TextBlock.FieldLabel` (provides `LabelAutomationPeer` and access keys, at the cost of overriding `Label` default padding and updating wrapper assumptions in tests/drivers).
- For Credit Card bullets: Wire `FontFamily="{DynamicResource A2UiFontFamilyBase}"` on `a2ui|A2UiSurface` (removes `A2UiFontFamilyBase` from the `UnusedTokenInvariantTests` allowlist and renders `Segoe UI` on Windows desktop, at the cost of cross-OS font metric variance unless `VisualTests` overrides it).

**Files likely to change**:
- `src/A2Ui.Avalonia/Catalog/Entries/CheckHelper.cs`
- `src/A2Ui.Avalonia/Catalog/Entries/InputCatalogEntries.cs`
- `src/A2Ui.Avalonia/Catalog/Entries/InteractiveCatalogEntries.cs`
- `src/A2Ui.Avalonia/Themes/A2UiDefaultStyles.axaml`
- `src/A2Ui.Avalonia/Themes/A2UiTokens.axaml` (regenerated)
- `tools/A2Ui.TokenGen/TokenEmitters.cs` (if `radius.pill` cap adjusts from `18` to `16` DIP)
- `tests/A2Ui.Core.Tests/DesignTokenTests.cs` (if `A2UiRadiusPill` expectation updates `18` -> `16`)
- `tests/A2Ui.Avalonia.Tests/Catalog/DefaultStylesTests.cs`
- `tests/A2Ui.Avalonia.Tests/Catalog/CheckHelperTests.cs`
- `tests/A2Ui.Avalonia.Tests/Catalog/TextFieldCatalogEntryTests.cs`
- `tests/A2Ui.Avalonia.Tests/Catalog/ChoicePickerCatalogEntryTests.cs`
- `tests/A2Ui.Avalonia.Tests/Catalog/DateTimeInputCatalogEntryTests.cs`
- `tests/A2Ui.Avalonia.Tests/Catalog/NewCatalogEntryTests.cs`
- `tests/A2Ui.Avalonia.VisualTests/FormAnatomyVisualTests.cs`
- `tests/A2Ui.Avalonia.VisualTests/DualHostThemePixelParityTests.cs`

**Tests to add or update**:
- Headless pointer-press tests in `tests/A2Ui.Avalonia.Tests/Catalog/CheckHelperTests.cs`, `TextFieldCatalogEntryTests.cs`, `DateTimeInputCatalogEntryTests.cs`, `ChoicePickerCatalogEntryTests.cs`, and `NewCatalogEntryTests.cs` verifying clicking `FieldLabel` transfers keyboard focus to `TextBox`, `CalendarDatePicker`, `TimePicker`, `Slider`, and `ChoicePicker` input, plus `AutomationProperties.GetLabeledBy`.
- Real-Skia geometry tests in `tests/A2Ui.Avalonia.VisualTests/FormAnatomyVisualTests.cs` asserting `Math.Abs(datePicker.Bounds.Height - timePicker.Bounds.Height) <= 1.0` and matching `Y` top alignment in composite `DateTimeInput` across both `FluentTheme` and `Fluent2Theme`.
- Real-Skia geometry test in `tests/A2Ui.Avalonia.VisualTests/DualHostThemePixelParityTests.cs` asserting `PART_SelectedPipe` width stretches near full `TabItem` width (e.g., `>= TabItem.Bounds.Width * 0.6`, not `16` DIP) on both `FluentTheme` and `Fluent2Theme`.
- Headless / Skia tests in `tests/A2Ui.Avalonia.Tests/Catalog/DefaultStylesTests.cs` verifying `Button.ModalClose` has centered `HorizontalContentAlignment` / `VerticalContentAlignment`, `Modal` close button overlays without pushing content down excessively, and `WrapPanel.ChoiceChips` uses `ItemSpacing` / `LineSpacing` with zero `Margin` on `ToggleButton.chip`.

## Risks & Considerations

- `Modal` overlay layout must ensure `closeBtn` never overlaps short or wide modal headings (reserve top-right clearance when needed).
- Changing `A2UiRadiusPill` from `18` to `16` DIP requires regenerating `src/A2Ui.Avalonia/Themes/A2UiTokens.axaml` via `tools/A2Ui.TokenGen` and updating `DesignTokenTests.cs` and `DefaultStylesTests.cs` assertions.
- Suppressing `PART_FlyoutButton`'s default `FocusAdorner` on `TimePicker` must still keep a clearly visible keyboard focus indicator (`A2UiColorStrokeFocusBrush` border) across `FluentTheme` and `Fluent2Theme` in both Light and Dark modes.
- Preserve all constitution invariants: zero `Avalonia.Themes.*` dependencies in `src/`, zero edits to read-only `catalogs/basic/v1/examples/*.json`, zero SpecKit IDs in source comments, and zero Release/analyzer warnings.

## Open Questions

- [NEEDS CLARIFICATION: Credit Card bullet alignment — keep bundled Inter font on Avalonia desktop (preserving cross-OS visual determinism; the ~1px bullet offset is an Inter U+2022 glyph metric), or wire A2UiFontFamilyBase (Segoe UI on Windows) on A2UiSurface for desktop hosts while keeping Inter in VisualTests/WASM?]
- [NEEDS CLARIFICATION: Form label click-to-focus — prefer TextBlock.FieldLabel + PointerPressed + AutomationProperties.LabeledBy (preserves TextBlock.FieldLabel consumer styling hook, avoids AccessText underscore-swallowing), or switch to Avalonia.Controls.Label wrapping TextBlock.FieldLabel?]
- [NEEDS CLARIFICATION: Modal overlay — should Avalonia Modal also add a semi-transparent backdrop dimming behind the popup, or keep the lightweight Popup card and only fix × centering + top-right overlay spacing?]
