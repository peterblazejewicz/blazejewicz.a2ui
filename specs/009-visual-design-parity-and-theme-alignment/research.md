# Research: Visual Design Parity and Theme Alignment (Milestone `009`)

**Date**: 2026-12-29  
**Feature**: `specs/009-visual-design-parity-and-theme-alignment/spec.md`  
**Branch**: `feat/milestone-009`

All decisions below are grounded in direct source inspection of `src/`, `tests/`, `samples/`, `catalogs/basic/v1/catalog.json`, and IL inspection (`ilspycmd`) of `Avalonia.Themes.Fluent` (`12.2.2`) and `Avalonia.Themes.Fluent2` (`12.2.2`).

---

## R1 — Blazor CSS Class Reconciliation & Strict CSP

- **Decision**: Keep all Blazor stylesheet rules inside `@layer a2ui.base` in `src/A2Ui.Blazor/wwwroot/css/a2ui-default.css` (zero `.razor.css`, zero `MarkupString`, zero inline `style="..."`). Style the classes actually emitted by Razor rather than renaming classes that tests depend on:
  - Keep `.a2ui-textfield` on both `<input>` and `<textarea>` (asserted by `ModalKeyboardAndOpenUrlE2eTests.cs:91-101` and `RenderModeAndHydrationE2eTests.cs:137`) and add `.a2ui-textfield` / `textarea.a2ui-textfield` alongside `.a2ui-input` / `.a2ui-textarea` (`a2ui-default.css:534-560`, `:924-934`).
  - Style `.a2ui-datetime-input`, `.a2ui-datetime-label`, `.a2ui-datetime-field`, and new side-by-side row `.a2ui-datetime-pair` alongside `.a2ui-field` / `.a2ui-datetime`.
  - Add rules for `.a2ui-choice-option`, `.a2ui-choice-picker-chip-list`, and `.a2ui-choice-picker-filter`.
  - Add `.a2ui-audio-player` (`margin: 0; display: flex; flex-direction: column; gap: var(--a2ui-space-xs);`) and move `<figcaption class="a2ui-audio-description">` above `<audio class="a2ui-audio" controls>` in `A2UiAudioPlayer.razor`.
  - Wrap `<button>` + optional `<span class="a2ui-validation-error">` in `<div class="a2ui-button-wrapper">` (`A2UiButton.razor`), and wrap `<label class="a2ui-checkbox">` + optional `<span class="a2ui-validation-error">` in `<div class="a2ui-checkbox-wrapper">` (`A2UiCheckBox.razor`). Do **not** reuse `.a2ui-field` for `CheckBox` because `.a2ui-field label` (`a2ui-default.css:528`, specificity `0,1,1`) overrides `.a2ui-checkbox` (`0,1,0`) and would make checkbox labels bold.
  - Align `.a2ui-modal-close` (`a2ui-default.css:880-903`) to top-right (`display: flex; margin-inline-start: auto; margin-block-end: var(--a2ui-space-xs);`) while preserving class `a2ui-modal-close`.
  - Add `.a2ui-button .a2ui-text { font-weight: inherit; }` (or explicit `var(--a2ui-font-weight-button)`) so child `Text` (`variant: "body"`, `a2ui-default.css:92-96`) does not reset button label weight to regular.
  - Add `max-height: 400px;` on `.a2ui-video` (`a2ui-default.css:490-497`).
  - Switch `.a2ui-validation-error` (`a2ui-default.css:697-724`) from `border-inline-start: 3px solid ...` to full `border: var(--a2ui-stroke-width) solid var(--a2ui-color-danger-border); border-radius: var(--a2ui-radius-control);` with per-severity `border-color` (`error`/`warning`/`info`) — eliminating the Composer `10px` C-arc artifact and matching Avalonia's `Border.Validation*`.
  - Add `.a2ui-slider-header` / `.a2ui-slider-value` (`justify-content: space-between`) in `A2UiSlider.razor` and replace `.a2ui-slider`'s harsh rectangular `background: var(--a2ui-color-bg-subtle)` with `background: transparent` plus softened `::-webkit-slider-runnable-track` / `::-moz-range-track` rules.
  - Preserve `svg.a2ui-icon { fill: currentColor; }` (`a2ui-default.css:319-321`, verified by `V04WasmReadinessTests.DefaultStylesheet_SetsCurrentColorFillOnDirectSvgIcon`).
  - Do **not** reference allowlisted `--a2ui-color-fg-secondary` or `--a2ui-space-xl` in `a2ui-default.css` so `UnusedTokenInvariantTests.BlazorTokens_HaveNoUnallowlistedUnusedProperties_AndNoStaleAllowlistEntries` stays exact (`71` emitted = `69` wired + `2` allowlisted after removing `color.danger.bg`/`bg-hover`/`fg`).
  - Remove `.a2ui-button[data-variant="danger"]` (`a2ui-default.css:828-837`); preserve `A2UiButton.razor` `data-variant="@variant"` passthrough so consumers can define custom tokens + `.a2ui-button[data-variant="secondary"]` with zero C# changes (verified by an internal strict-CSP Blazor functional test).
- **Rationale**: Styling emitted classes avoids breaking existing E2E selectors while eliminating every `BLZ-2`–`BLZ-9` defect inside the existing CSP-safe stylesheet layer.
- **Alternatives considered**:
  - Renaming Razor classes to `.a2ui-input` / `.a2ui-datetime`: rejected because `ModalKeyboardAndOpenUrlE2eTests.cs:95` and `RenderModeAndHydrationE2eTests.cs:137` assert `a2ui-textfield`.
  - Using `.a2ui-field` around `CheckBox`: rejected due to `.a2ui-field label` font-weight specificity leak.

---

## R2 — `DateTimeInput` Dual Inputs, `catalog.json` `false`/`false` Defaults, & Driver Coordination

- **Decision**:
  - Change both `A2UiDateTimeInput.razor:7-8` and `DateTimeInputCatalogEntry` (`InputCatalogEntries.cs:167,194`) from `typed.EnableDate ?? true` to `typed.EnableDate ?? false` and `typed.EnableTime ?? false`, conforming to `catalogs/basic/v1/catalog.json:612-621`.
  - Update stale XML doc comments in `src/A2Ui.Core/Components/DateTimeInputComponent.cs:18` and `src/A2Ui.Avalonia/Catalog/Entries/InputCatalogEntries.cs:136` from `(default true)` to `(default false)`.
  - Behavior across the 4 states on both renderers:
    - `(false, false)`: render wrapper with optional label and validation callout only (no date or time picker control).
    - `(true, false)`: render single full-width date picker.
    - `(false, true)`: render single full-width time picker.
    - `(true, true)`: render equal-width side-by-side date and time pickers under one stacked label/group (Blazor: `<div class="a2ui-datetime-pair" role="group" aria-labelledby="...">` containing `<input type="date" aria-label="Date">` and `<input type="time" aria-label="Time">`; Avalonia: 2-column `*, *` `Grid` with `ColumnSpacing="{DynamicResource A2UiSpaceS}"` holding `CalendarDatePicker` + `TimePicker`), preserving combined ISO 8601 (`yyyy-MM-ddTHH:mm:ss` / offset-preserving read) data-model binding.
  - Update both Blazor contract drivers so upstream conformance suites (`conformance/e2e/restaurant_list_booking.yaml` and `conformance/e2e/v0_9_1/restaurant_list_booking.yaml`, which assert `expectViewTree` `value: "2026-05-15T19:30:00Z"` on `enableDate: true, enableTime: true`) remain green:
    - `tests/A2Ui.Blazor.Tests/Contract/BlazorBunitTestDriver.cs` (`BuildSnapshot:756-762`, `SetDateTimeAsync:576-589`)
    - `tests/A2Ui.Blazor.E2E.Tests/Drivers/PlaywrightRendererTestDriver.cs` (`InspectTreeAsync:253-278`, `SetDateTimeAsync:569-582`)
- **Rationale**: Matches clarified spec decisions (`FR-001`, `FR-008`, `Session 2026-12-29` Q2 & Q6) and upstream `catalog.json` defaults while keeping accessibility names valid for `AxeCore` WCAG 2.2 AA.
- **Alternatives considered**:
  - Keeping `<input type="datetime-local">` in Blazor: rejected during `/speckit-clarify` (Q2 Option A chosen).
  - Keeping `EnableDate ?? true`: rejected during `/speckit-clarify` (Q6 Option B chosen).

---

## R3 — Avalonia `FluentTheme` & `Fluent2Theme` Template-Part Precedence & `A2UiSurface` Isolation

- **Decision**: Scope all native control overrides under `a2ui|A2UiSurface` descendant selectors in `src/A2Ui.Avalonia/Themes/A2UiDefaultStyles.axaml` using `{DynamicResource A2UiColor...}` (zero `<StaticResource>` aliases in `<Styles.Resources>`, zero `Avalonia.Themes.*` dependencies):
  - **`Button.accent` / `Button.borderless` / `Button:disabled` & custom-variant passthrough (`AVF-1`, `AVR-1`, `AVR-11`)**:
    - Decompiled `FluentTheme` and `Fluent2Theme` `12.2.2` both define `^.accent /template/ ContentPresenter#PART_ContentPresenter` setting `Background`/`BorderBrush`/`Foreground` to `AccentButton*` resources — overriding setters placed on `Button` alone.
    - Remove the non-standard `"danger"` button variant and `color.danger.bg`/`bg-hover`/`fg` tokens (`tokens/fluent2.tokens.json`, `tokens/composer.tokens.json`, regenerated via `tools/A2Ui.TokenGen` → `71` base/Blazor [`69+2`], `67` Avalonia [`57+10`], `41` Composer, `76` WCAG pairs; `color.danger.surface`/`text`/`border` stay for validation callouts and invalid borders).
    - Fix: keep property-level setters on `Button.accent` (satisfying `DefaultStylesTests.cs:432-456` and `DualThemeCompatibilityTests.cs:275-309`) **and** add matching `Button.accent /template/ ContentPresenter#PART_ContentPresenter` (normal, `:pointerover`, `:pressed`, `:disabled`), `Button.borderless`, and `Button:disabled` template-part setters binding to `{DynamicResource A2UiColorBrandBgBrush}`, `A2UiColorBrandBgHoverBrush`, `A2UiColorBrandFgBrush`, `A2UiColorBrandTextBrush`, `A2UiColorBrandTextHoverBrush`, and muted/dimmed disabled appearance (`Opacity="0.55"` or `A2UiColorFgMutedBrush`).
    - Scope `TextBlock.Body` away from clobbering `Button.Foreground`: add `Button TextBlock.Body` / variant-specific `Button.accent TextBlock.Body`, `Button.borderless TextBlock.Body`, and `Button:disabled TextBlock.Body` setters so button text inherits exact contrast colors (e.g., `#FFFFFF` on `#0F6CBD`/`#115EA3`/`#3F51B5`, `A2UiColorBrandTextBrush` on `borderless`).
    - In `ButtonCatalogEntry.ApplyVariant`: `"default"`/empty → no variant class; `"primary"` → `"accent"`; any other valid ASCII identifier matching `^[A-Za-z][A-Za-z0-9_-]*$` → `btn.Classes.Add(variant)` (safely rejecting whitespace/invalid characters), matching Blazor `data-variant` passthrough so consumers can define custom brush resources + `<Style Selector="a2ui|A2UiSurface Button.secondary">` with zero C# changes (verified by internal Avalonia headless + Skia tests).
  - **Native control accent overrides strictly scoped inside `a2ui|A2UiSurface` (`AVF-3`, `AVF-6`)**:
    - `CheckBox`: `Border#NormalRectangle` (`Background`, `BorderBrush`) and `Path#CheckGlyph` (`Fill`) for `:checked` / `:pointerover:checked` / `:pressed:checked`.
    - `Slider`: `RepeatButton#PART_DecreaseButton`, `RepeatButton#PART_IncreaseButton`, and `Thumb` using `A2UiColorBrandBgBrush` / `A2UiColorBgSubtleBrush` / `A2UiColorBrandBgHoverBrush`.
    - `RadioButton`: `Ellipse#CheckOuterEllipse` (`Stroke`, `Fill`) and `Ellipse#CheckGlyph` (`Fill`, `Stroke`) for `:checked`.
    - `TabControl` & `TabItem` (`AVF-5`): bottom rule border on tab strip (`A2UiColorStrokeDefaultBrush`), active text (`A2UiColorBrandTextBrush`), inactive text (`A2UiColorFgMutedBrush`), panel top padding (`A2UiSpaceM` via `ContentPresenter#PART_SelectedContentHost`), **plus both** `Border#PART_SelectedPipe` (`Background`, `FluentTheme`) **and** `Rectangle#PART_SelectedPipe` (`Fill`, `Fluent2Theme`).
    - `ListBoxItem` (for custom-catalog / host-composed controls inside `A2UiSurface`): `ContentPresenter#PART_ContentPresenter` (`FluentTheme`) **and** `Rectangle#PressedBackground` + `Rectangle#SelectionIndicator` (`Fluent2Theme`).
    - `ComboBox` (for custom-catalog / host-composed controls inside `A2UiSurface`): `A2UiColorBgInputBrush`, `A2UiColorFgInputBrush`, `A2UiColorStrokeInputBrush`, `A2UiStrokeWidth`, `A2UiRadiusInput`, `A2UiControlInputPadding`, and `Rectangle#Pill` (`Fluent2Theme`).
- **Rationale**: Template-part descendant selectors under `a2ui|A2UiSurface` beat both host themes' `ControlTheme` defaults, remain reactive to dynamic Light↔Dark switches, `A2UiComposerStyles`, and consumer `surface.Resources[...]` overrides, and guarantee zero leakage outside `A2UiSurface` even when registered in `Application.Styles`.
- **Alternatives considered**:
  - `<StaticResource>` resource-key aliases in `<Styles.Resources>`: rejected because `StaticResource` freezes on load (breaking dynamic theme/preset switches) and leaks to host controls outside `A2UiSurface`.
  - Adding `Avalonia.Themes.*` package dependencies to `src/A2Ui.Avalonia`: rejected by constitution Principle II / `ArchitectureInvariantTests.ProjectFiles_AvaloniaLibraries_DoNotReferenceAvaloniaThemes`.
- *Unverified runtime detail*: Exact visual appearance of `TabControl` bottom strip border and `Slider` `:pointerover`/`:pressed` states under both `FluentTheme` and `Fluent2Theme` `12.2.2`. *Verification*: `tests/A2Ui.Avalonia.VisualTests/` pixel checks across `fluent` & `fluent2` × `fluent2` & `composer` × `light` & `dark` and host-isolation unit test.

---

## R4 — Avalonia `CalendarDatePicker`/`TimePicker` Template-Leak Fix, `Separator` Visibility, Weighted `Grid`, & `A2UiSurface` Canvas

- **Decision**:
  - **Fix `AVF-4` & `AVF-6` template leakage**: Unscoped `<Style Selector="Button">` (`A2UiDefaultStyles.axaml:133-142`) and `<Style Selector="TextBox">` (`:187-195`) currently override internal template parts inside `CalendarDatePicker` (`Button#PART_Button`, whose `Fluent2Theme` width is `20.0`, and `TextBox#PART_TextBox`) and `TimePicker` (`Button#PART_FlyoutButton`). Reset those inner template parts explicitly inside `CalendarDatePicker` / `TimePicker` selectors (removing button pill radius, `16,8`/`18,10` padding, `MinHeight=32`, and semibold font weight from `PART_Button`/`PART_FlyoutButton`, and removing inner border/padding/min-height from `CalendarDatePicker /template/ TextBox#PART_TextBox`), while applying DTCG input tokens (`A2UiColorBgInputBrush`, `A2UiColorFgInputBrush`, `A2UiColorStrokeInputBrush`, `A2UiStrokeWidth`, `A2UiRadiusInput`, `A2UiControlInputPadding`) to outer `CalendarDatePicker` and `TimePicker`.
  - **Fix `AVF-2` invisible `Separator` & `A2UiStrokeWidth` type trap**:
    - `A2UiStrokeWidth` (`A2UiTokens.axaml:93`) is `Thickness` (`1`), **not** `x:Double` — never bind `Height` or `Width` to `A2UiStrokeWidth`.
    - `DividerCatalogEntry.ApplyAxis` (`DisplayCatalogEntries.cs:109-128`) currently sets local `separator.Height = double.NaN` (`:117,124`), which overrides both `ControlTheme` (`Height="1"`) and Styles, collapsing `Fluent2Theme`'s `Separator` (`Build_2114`, which omits `Padding="{TemplateBinding Margin}"`). Replace local `double.NaN` assignments with `ClearValue(Layoutable.HeightProperty)` / `ClearValue(Layoutable.WidthProperty)`, and in `A2UiDefaultStyles.axaml` set `Separator.DividerHorizontal` (`Height="1"`, `MinHeight="1"`, `Background="{DynamicResource A2UiColorStrokeDefaultBrush}"`) and `Separator.DividerVertical` (`Width="1"`, `MinWidth="1"`, `Background="{DynamicResource A2UiColorStrokeDefaultBrush}"`). Setting explicit `Height="1"` also prevents `FluentTheme`'s `Padding="{TemplateBinding Margin}"` from inflating horizontal dividers.
  - **Weighted `Row`/`Column` grid spacing (`AVR-7`)**: In `LayoutCatalogEntries.cs:468-523` (`BuildWeightedGrid` / `PopulateWeightedGrid`), add CSS-like classes `A2UiWeightedRow` (for horizontal `Row` grids) and `A2UiWeightedColumn` (for vertical `Column` grids) styled in `A2UiDefaultStyles.axaml` with `ColumnSpacing="{DynamicResource A2UiSpaceM}"` / `RowSpacing="{DynamicResource A2UiSpaceM}"` so spacing dynamically follows Fluent 2 (`12px`) vs. Composer (`16px`).
  - **`A2UiSurface` canvas & outer padding (`AVR-9`)**: Add `a2ui|A2UiSurface` style to `A2UiDefaultStyles.axaml` setting `Background="{DynamicResource A2UiColorBgCanvasBrush}"`, `Foreground="{DynamicResource A2UiColorFgDefaultBrush}"`, and `themes:A2UiSpacing.UniformPadding="{DynamicResource A2UiSpaceL}"` (matching `A2UiComposerStyles.axaml:16-20`).
- **Rationale**: Fixes the exact verified root causes found via source & IL inspection rather than layering ad-hoc margins or pixel hacks.
- **Alternatives considered**:
  - Assigning `ColumnSpacing` locally from `surface.FindResource("A2UiSpaceM")`: rejected because it does not react dynamically when switching presets at runtime.
  - Using `A2UiStrokeWidth` directly on `Separator.Height`: rejected because `A2UiStrokeWidth` is a `Thickness` resource (type mismatch at runtime).

---

## R5 — Avalonia Unified Form Anatomy, `CheckHelper` / `invalid`, Orthogonal `ChoicePicker`, & `Slider` Readout

- **Decision**:
  - **Stacked field layout & `CheckHelper` coordination (`AVR-4`, `AVR-10`, `FR-008`, `FR-010`)**:
    - Create a lightweight internal helper (or extend `CheckHelper` minimally without over-engineering) that wraps labeled input controls in a vertical `StackPanel` (`Spacing = A2UiSpaceXs`): optional `TextBlock.FieldLabel` (when declared; required on `TextField`) + interactive control + validation callout container (`Border.Validation*`). Keep `CheckHelper.FindInner<T>` able to locate the interactive control cleanly whether or not a label precedes it, and keep `UpdateChecks` removing/updating only the validation callout children (never removing the label or input!).
    - Toggle the `"invalid"` style class on the interactive input control when `FirstFailingCheck` has `"error"` severity, and style `TextBox.invalid /template/ Border#PART_BorderElement` (plus `CalendarDatePicker.invalid`, `TimePicker.invalid`) with `BorderBrush="{DynamicResource A2UiColorDangerBorderBrush}"`.
    - On `TextFieldCatalogEntry`: set `PlaceholderText = context.Resolve(typed.Placeholder)` only (never falling back to `typed.Label`), and bind `TextBox` `PlaceholderForeground="{DynamicResource A2UiColorFgMutedBrush}"` in `A2UiDefaultStyles.axaml` (note `Fluent2Theme` sets `TextControlPlaceholderOpacity = 1.0`, so binding `PlaceholderForeground` to `A2UiColorFgMutedBrush` works deterministically on both `FluentTheme` and `Fluent2Theme`!).
    - On `ButtonCatalogEntry`: replace tooltip-only validation (`:40-53`, `:111-122`) with `CheckHelper.ApplyChecks` / `UpdateChecks` rendering the failing check callout visibly **below** the button while keeping `btn.IsEnabled = allPass` (and keeping `ModalCatalogEntry.HasButton` recursive `Panel` traversal working).
  - **Orthogonal `ChoicePickerCatalogEntry` (`AVR-8`, `FR-009`, `Session 2026-12-29` Q1)**:
    - Compose `variant` (`mutuallyExclusive` / `multipleSelection`), `displayStyle` (`checkbox` / `chips`), and `filterable` (`false` / `true`) orthogonally:
      1. Optional stacked `TextBlock.FieldLabel` (when `typed.Label` resolves non-empty).
      2. Optional search filter `TextBox` (`PlaceholderText = "Filter options..."`, `Classes.Add("choice-filter")`) when `typed.Filterable is true`, filtering displayed options live by case-insensitive substring match against label or value (matching `A2UiChoicePicker.razor:190-200`).
      3. Option host:
         - `displayStyle: "chips"`: `WrapPanel` (`Orientation.Horizontal`) of `ToggleButton.chip` supporting both `mutuallyExclusive` (toggling unchecks sibling chips; clicking active chip clears selection) and `multipleSelection` (matching `A2UiChoicePicker.razor:245-261`).
         - `displayStyle: "checkbox"` (default) + `mutuallyExclusive`: vertical `StackPanel` (`Spacing = A2UiSpaceXs`) of `RadioButton` controls sharing a unique `GroupName`.
         - `displayStyle: "checkbox"` (default) + `multipleSelection`: vertical `StackPanel` (`Spacing = A2UiSpaceXs`) of plain `CheckBox` controls (zero `ListBox` / double selection chrome).
      4. Remove `ComboBox`, `AutoCompleteBox`, and `ListBox` creation/update paths from `ChoicePickerCatalogEntry`.
  - **`SliderCatalogEntry` header row (`FR-009`)**:
    - Place a 2-column `Grid` (`*`, `Auto`) above `Slider` containing optional `TextBlock.FieldLabel` on the left and a right-aligned live numeric `TextBlock.SliderValue` on the right, updated live on `Slider.ValueChanged` and on `Update(...)` (keeping data-model write-back aligned with existing `Thumb.DragCompletedEvent` / keyboard semantics).
- **Rationale**: Eliminates missing labels, bright-white dark placeholders, `ListBox` double selection chrome, single-select filter lock-in, missing slider readouts, and tooltip-only button errors in one cohesive cross-renderer model.
- **Alternatives considered**:
  - Keeping `ComboBox` / `AutoCompleteBox` for `mutuallyExclusive`: rejected by spec (`FR-009`, `Session 2026-12-29` Q1 Option A).
  - Keeping `CheckHelper.FindInner` hardcoded to `Children[0]`: rejected because stacking a `Label` shifts the input to index `1`.

---

## R6 — Avalonia Block-Level Markdown, `Image.variant`, & Styled `Video`/`AudioPlayer` Cards

- **Decision**:
  - **Block-level Markdown (`AVR-5`, `FR-011`)**:
    - Update `AvaloniaMarkdownHelper` and `TextCatalogEntry`: when `MarkdownSubsetParser.Parse` produces a single block (non-list/non-code), keep rendering cleanly in a single `TextBlock` (preserving fast path and existing `Tag` metadata); when multiple blocks (headings, paragraphs, bullet lists) are present, render a vertical `StackPanel` (`Spacing = A2UiSpaceS`) of per-block controls:
      - Headings: `TextBlock` with `Heading1`–`Heading5` classes (styled in `A2UiDefaultStyles.axaml` via `A2UiFontSize2Xl`/`Xl`/`L`/`M`/`S` + bold weight).
      - Paragraphs: wrapped `TextBlock.Body` with vertical spacing.
      - List items: horizontal `Grid` (`Auto`, `*`) with bullet marker (`•`) + wrapped `TextBlock.Body` (preserving vertical spacing between items).
      - Inline code: subtle pill badge (`InlineUIContainer` wrapping `Border` with `A2UiColorBgSubtleBrush`, `A2UiRadiusControl` / small radius, and monospace `TextBlock` using `A2UiFontFamilyMono`).
    - Preserve intentional link/image stripping in `src/A2Ui.Core/Rendering/MarkdownSubsetParser.cs` unchanged.
    - *Unverified runtime detail*: `InlineUIContainer` baseline alignment & text-wrapping behavior under Avalonia `12.2.2` headless Skia + WASM. *Verification*: `A2Ui.Avalonia.Tests` Markdown tests and `A2Ui.Avalonia.VisualTests` `markdown` showcase scenario (fallback: monospace `Span` with background brush if `InlineUIContainer` introduces baseline glitches).
  - **`Image.variant` sizing (`AVR-3`, `FR-012`)**:
    - Port exact CSS dimensions from `src/A2Ui.Blazor/wwwroot/css/a2ui-default.css:274-303` to `ImageCatalogEntry` (`MediaCatalogEntries.cs:49-114`), defaulting null/unrecognized `typed.Variant` to `"mediumFeature"` per `catalogs/basic/v1/catalog.json`:
      - `icon`: `Width = 24; Height = 24;`
      - `avatar`: `Width = 40; Height = 40; Clip = new EllipseGeometry(new Rect(0, 0, 40, 40));` (and `Stretch.UniformToFill` when fit is omitted/`cover`)
      - `smallFeature`: `MaxWidth = 100;`
      - `mediumFeature` (default): `MaxWidth = 384;`
      - `largeFeature`: `MaxHeight = 400;`
      - `header`: `HorizontalAlignment = HorizontalAlignment.Stretch; Height = 200;` (and `Stretch.UniformToFill` when fit is omitted/`cover`)
    - Using `Image.Clip = new EllipseGeometry(...)` keeps the returned root control as `Image`, preserving `ImageCatalogEntry.Update` (`existing is not Image img`) and existing `FindAll<Image>` tests.
    - Also ensure `A2UiImage.razor` stays aligned if `variant` is omitted (defaulting `data-variant` to `"mediumFeature"` when null/empty only if needed; check no test asserts missing `data-variant`).
  - **Compact styled `Video` & `AudioPlayer` cards + `posterUrl` thumbnail (`AVR-2`, `FR-012`, `Session 2026-12-29` Q4)**:
    - Preserve committed `8e6a4a6` `MediaUrlPolicy.FormatSafeUrl` (`"data:<mime> (inline)"`) and `AudioPlayerCatalogEntry.FormatText` (`description` support).
    - Wrap both `Video` and `AudioPlayer` in compact styled `Border` cards (`A2UiColorBgSubtleBrush`, `A2UiColorStrokeDefaultBrush`, `A2UiStrokeWidth`, `A2UiRadiusControl`, `A2UiSpaceS` padding, bounded `MaxHeight = 360` so rendered height is `< 500px`).
    - Extend `VideoCatalogEntry` (`DisplayCatalogEntries.cs:132`) with backward-compatible optional constructor parameters: `(A2UiAvaloniaOptions? options = null, IA2UiImageLoader? imageLoader = null, ILogger<VideoCatalogEntry>? logger = null)` and pass `imageLoader` and `loggerFactory?.CreateLogger<VideoCatalogEntry>()` from `CatalogRegistry.CreateDefault` (`CatalogRegistry.cs:91`). When `typed.PosterUrl` resolves to an allowed URL (`MediaUrlPolicy.IsAllowed`), load the bitmap asynchronously via `IA2UiImageLoader.LoadAsync` into a bounded thumbnail `Image` (`MaxHeight = 240`, `Stretch = Stretch.Uniform`); on failure/absence/cancellation, keep the compact card summary cleanly without raw base64 text.
- **Rationale**: Reuses existing `IA2UiImageLoader` (`HttpA2UiImageLoader` already supports inline `data:image/*` and HTTP(S) on desktop and browser WASM) with minimal code and negligible WASM footprint.
- **Alternatives considered**:
  - Wrapping `Image` in a `Border` for circular `avatar` clip: rejected because `ImageCatalogEntry.Update` checks `existing is not Image` and tests use `FindAll<Image>`.
  - Adding a new media-loading service for `Video.posterUrl`: rejected (Principle V YAGNI — reuse `IA2UiImageLoader`).

---

## R7 — Expanded 10-Scenario `ThemeShowcaseMatrix` & Multi-Pixel `GalleryKitchenSink` Placeholder

- **Decision**:
  - Replace the `1×1` PNG data URL in `samples/A2Ui.Gallery.Shared/KitchenSink/GalleryKitchenSink.cs:19` with a valid fixed-aspect multi-pixel PNG data URL (e.g., `64×48` or `160×90` lightweight PNG).
  - Expand `samples/A2Ui.Gallery.Shared/VisualShowcase/ThemeShowcaseMatrix.cs` from 4 scenarios to **10 scenarios** (`+6`: `forms`, `icons-dark`, `media-variants`, `markdown`, `tabs-layout-dividers`, `disabled-controls`), keeping every scenario sized to fit unclipped within `1024×900`.
  - Exact scenario count impact:
    - `ThemeShowcaseCaptureTests` (`tests/A2Ui.Avalonia.VisualTests/`): `2 hosts × 2 presets × 2 modes × 10 scenarios` = **`80` Avalonia PNGs** (up from `32`).
    - `ThemeShowcaseCaptureE2eTests` (`tests/A2Ui.Blazor.E2E.Tests/`): `2 presets × 2 modes × 10 scenarios` = **`40` Blazor PNGs** (up from `16`).
    - Total showcase captures: **`120` PNGs** (up from `48`).
  - Update `tests/A2Ui.Core.Tests/DesignTokenTestHelperTests.cs:184-235` (which currently hardcodes the 4 scenario IDs) and the XML doc comment in `ThemeShowcaseCaptureE2eTests.cs:12`.
- **Rationale**: Eliminates the Milestone `008` viewport blind spot where the stretched `1×1` placeholder image pushed 16 of 18 Avalonia components below the `900px` viewport.
- **Alternatives considered**:
  - Keeping only 4 scenarios with a taller viewport: rejected because focused per-category scenarios make pixel diffs clearer and keep `tools/visual-diff --filter` targeted.

---

## R8 — Existing Test & Driver Migration Inventory

- **Decision**: Audit and update these verified existing test files and drivers in lock-step with the vertical-slice phases that change each contract:
  1. **Drivers**: `AvaloniaHeadlessTestDriver.cs` (`SelectChoicesAsync`, `ExtractState`, `InferComponentType`, `UnwrapInputContainer`, `BuildAttributes`, `ToolTip.GetTip` fallback), `BlazorBunitTestDriver.cs` (`BuildSnapshot`, `SetDateTimeAsync`), `PlaywrightRendererTestDriver.cs` (`InspectTreeAsync`, `SetDateTimeAsync`).
  2. **`ChoicePicker` control kinds**: `ChoicePickerCatalogEntryTests.cs`, `NewCatalogEntryTests.cs:170-187`, `BasicExampleTests.cs:508-510,785-787`, `DualThemeCompatibilityTests.cs:188,199-203`, `GalleryParityTests.cs:239-272,283-405`, `UpstreamRefinementsAndAdapterConformanceTests.cs:513`.
  3. **`PlaceholderText` → stacked `Label` & direct control casts**: `TextFieldCatalogEntryTests.cs`, `V10ComponentUpdatesTests.cs`, `InputWriteBackTests.cs`, `NewCatalogEntryTests.cs:252-253`, `DateTimeInputCatalogEntryTests.cs`, `ComplexLayoutTests.cs:32-39`, `LoginFormTests.cs:42-48`, `A2UiSurfaceTests.cs:488,561,657`, `GalleryParityTests.cs:186,200`, `UpstreamRefinementsAndAdapterConformanceTests.cs:349,816,819`, `V04WasmReadinessTests.cs:329`, `V10AvaloniaPhaseTests.cs:384`.
  4. **Omitted `DateTimeInput.enableDate` default (`false`/`false`)**: `DateTimeInputCatalogEntryTests.cs:15-25,111-128`, `InputWriteBackTests.cs:91-131`, `DualThemeCompatibilityTests.cs:68,211`, `tests/A2Ui.Wasm.E2E.Tests/Fixtures/ComposerE2ePayloads.cs:58`.
  5. **`A2UiSurface` background/padding & `Button` checks**: `DefaultStylesTests.cs:74-99,574` (`A2UiSurface` canvas/padding), `Integration/Basic/CheckValidationTests.cs:46-48` (visible below-button callout instead of `ToolTip`-only), `ButtonCatalogEntryTests.cs` (wrapper checks).
  6. **Showcase matrix test**: `DesignTokenTestHelperTests.cs:184-235`.
  7. **Preserved tests (must keep passing untouched)**: `ModalKeyboardAndOpenUrlE2eTests.cs:91-101` (`a2ui-modal-close`, `a2ui-textfield`), `RenderModeAndHydrationE2eTests.cs:137` (`a2ui-textfield`), `tests/A2Ui.Blazor.Tests/V04WasmReadinessTests.cs:200` (`svg.a2ui-icon`), `UnusedTokenInvariantTests.cs`, `ArchitectureInvariantTests.cs`.

---

## R9 — Release Train `0.8.0`, Budgets, & 4-Way Audit Tooling

- **Decision**:
  - Advance `<VersionPrefix>` in `Directory.Build.props:10` from `0.7.0` to `0.8.0` for the 5 `lock-step:a2ui` packages (`AgUi.Protocol`, `A2Ui.Core`, `A2Ui.AgUi`, `A2Ui.Avalonia`, `A2Ui.Blazor`). Keep the 3 independent preview Composer packages (`A2Ui.Composer`, `A2Ui.Composer.Blazor`, `A2Ui.Composer.Avalonia`) at `0.2.0-preview.1` (no `<LockStepTrain>`).
  - Verify Layer 3 Brotli budgets remain strictly satisfied (`< 2,240,049` B Blazor in `BlazorWasmComposerHostE2eTests.cs:18`, `< 5,423,711` B Avalonia in `AvaloniaWasmComposerHostE2eTests.cs:17`) and GitHub Pages plain-static Gzip budgets hold (`2,936,012` / `3,145,728` / `7,864,320` B in `GitHubPagesStaticSiteE2eTests.cs:21-23`).
  - Document font/emoji/variant decisions in `docs/theming.md` (Avalonia WASM `Inter` vs. Blazor `Segoe UI`/`system-ui`, upright muted `Text.variant = "caption"`, no bundled emoji fonts in `Blazejewicz.A2Ui.Avalonia`, scoped `FluentTheme`/`Fluent2Theme` resource keys, breaking `0.8.0` removal of non-standard `"danger"` button variant & its 3 tokens, custom-token/custom-variant passthrough guide, and upstream `@checks` note without upgrading `tests/composer-pin.json`).
  - Clarify `VisualAuditRunner` gap: `VisualAuditRunner` is **not** a tracked script in `tools/`. Phase 8 verification uses tracked `tools/verify.{ps1,sh} -E2E -Visual -Wasm`, `tools/visual-diff.{ps1,sh}`, and `tools/verify-real-composer.mjs`, plus an untracked ad-hoc local Playwright comparison into gitignored `.visual-cache/audit/` (zero PNG binaries committed to git).
- **Rationale**: Keeps the repository clean, honors lock-step train boundaries, and ensures Phase 8 verification relies strictly on real tracked tools plus gitignored visual inspection outputs.
- **Alternatives considered**:
  - Checking a new `VisualAuditRunner` tool into `tools/`: rejected (YAGNI — `tools/visual-diff.{ps1,sh}` + `tools/verify-real-composer.mjs` already cover automated visual regression).
  - Bumping `A2Ui.Composer*` to `0.3.0-preview.1`: rejected because committed hotfix `15ada2d` changed no public API.

---

## R10 — Two-Suite Transitive Blind Behavioral Parity Architecture

- **Decision**: Prove functional parity across Upstream Angular (`ng-basic-catalog`), Blazor, and Avalonia transitively (`Upstream Angular ≡ Blazor` + `Blazor ≡ Avalonia` ⇒ `Upstream Angular ≡ Blazor ≡ Avalonia`) from **one shared declarative JSON corpus** (`tests/A2Ui.Renderer.ContractTests/Behaviors/basic-catalog-behaviors.json`, tagged per scenario with `upstreamCompatible`):
  - **Suite 1 (Layer 4, Node + Playwright — `Upstream Angular ⇔ Blazor WASM`)**:
    - New tracked script `tools/verify-behavioral-parity.mjs` (wired into `.github/workflows/composer-nightly.yml` and runnable locally against `.composer-src`).
    - Executes all `"upstreamCompatible": true` scenarios blindly using DOM/ARIA roles, accessible labels, visible text, and `USER_ACTION` postMessage payloads against both Upstream Angular (`ng-basic-catalog`) and Blazor WASM Composer Host — plus `RENDER_SUCCESS`/`SURFACE_RESIZE` health checks on Avalonia WASM (which renders to `<canvas>` and does not expose DOM ARIA).
  - **Suite 2 (Tier 1/2, pure `.NET`, 100% Node-free — `Blazor ⇔ Avalonia`)**:
    - New `BasicCatalogBehavioralParityContractSuite` in `tests/A2Ui.Renderer.ContractTests/Suites/BasicCatalogBehavioralParityContractSuite.cs` loading the **exact same JSON file** and executing **100%** of scenarios (including `@checks` scenarios tagged `"upstreamCompatible": false` solely due to pinned `00a78e4`, since non-standard `"danger"` is removed in `0.8.0`) blindly via `IA2UiRendererTestDriver` (extended with `IRenderedSurfaceHandle.FilterChoicesAsync`).
    - Executed deterministically across `AvaloniaContractTests` and `BlazorContractTests` on every standard `dotnet test` / `tools/verify` run.
- **Rationale**:
  - Avalonia headless lacks full DOM ARIA parity, and Avalonia WASM renders to `<canvas>`, so directly driving Avalonia with Angular Playwright ARIA selectors is brittle and loses `@checks` coverage.
  - Splitting into two suites backed by one declarative JSON corpus keeps Tier 0/1/2 100% Node-free and offline (Constitution Principle III), covers all 18 Basic Catalog `v1` behaviors end-to-end against pinned `00a78e4`, and lets future `tests/composer-pin.json` upgrades pull `@checks` scenarios into Suite 1 simply by flipping `"upstreamCompatible": true`.
- **Alternatives considered**:
  - Running only separate Blazor/Avalonia unit tests: rejected because it does not prove identical behavior blindly against Upstream Angular or across both local renderers.
  - Running Node/Playwright inside Tier 0/1 `.NET` tests: rejected (violates Constitution Principle III offline/deterministic requirement).
