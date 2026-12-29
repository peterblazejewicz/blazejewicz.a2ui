# Contract: Avalonia Dual Host-Theme Fidelity & Control Parity

**Scope**: `src/A2Ui.Avalonia/` + `src/A2Ui.Core/Components/DateTimeInputComponent.cs` + `AvaloniaHeadlessTestDriver`  
**Package Invariants**: Zero `Avalonia.Themes.*` dependencies on `src/`; `<IsAotCompatible>true</IsAotCompatible>` and `<SupportedPlatform Include="browser" />`; zero `#if BROWSER` divergence in shared rendering; zero SpecKit planning IDs in comments.

---

## 1. `A2UiDefaultStyles.axaml` & `A2UiComposerStyles.axaml`

- **Surface canvas & padding**: Style `a2ui|A2UiSurface` in `A2UiDefaultStyles.axaml` with `Background="{DynamicResource A2UiColorBgCanvasBrush}"`, `Foreground="{DynamicResource A2UiColorFgDefaultBrush}"`, and `themes:A2UiSpacing.UniformPadding="{DynamicResource A2UiSpaceL}"` (consistent with `A2UiComposerStyles.axaml`).
- **Buttons (`AVF-1`, `AVR-1`, `AVR-11`) & custom-variant passthrough**:
  - Remove `Button.danger` styles (`A2UiDefaultStyles.axaml:166-173`) and `color.danger.bg`/`bg-hover`/`fg` tokens (`71` base/Blazor [`69+2`], `67` Avalonia [`57+10`], `41` Composer, `76` WCAG pairs; `color.danger.surface`/`text`/`border` retained for validation callouts and invalid borders).
  - Keep property-level setters on `Button.accent`, `Button.borderless`, and `Button:disabled` **and** add matching `/template/ ContentPresenter#PART_ContentPresenter` selectors for normal, `:pointerover`, `:pressed`, and `:disabled` so both `FluentTheme` and `Fluent2Theme` render exact active DTCG fills and foregrounds (`#FFFFFF` on `#0F6CBD`/`#115EA3`/`#3F51B5`, `A2UiColorBrandTextBrush` on `borderless`).
  - Prevent `TextBlock.Body` from overriding `Button.Foreground` via variant-scoped `Button TextBlock.Body` / `Button.accent TextBlock.Body` / `Button.borderless TextBlock.Body` / `Button:disabled TextBlock.Body` rules.
  - Dim disabled buttons (`Button:disabled` opacity/muted foreground) distinctly from enabled buttons.
  - **`ButtonCatalogEntry.ApplyVariant`**: `"default"` / empty → no variant class; `"primary"` → `"accent"`; any other valid ASCII identifier matching `^[A-Za-z][A-Za-z0-9_-]*$` → `btn.Classes.Add(variant)` (rejecting whitespace or unsafe characters). Verified by internal Avalonia headless + Skia functional tests adding custom brush resources and `<Style Selector="a2ui|A2UiSurface Button.secondary">` with zero C# changes.
- **Native controls scoped strictly inside `a2ui|A2UiSurface` (`AVF-3`, `AVF-6`)**:
  - Use descendant selectors under `a2ui|A2UiSurface` with `{DynamicResource}` (no `<StaticResource>` resource aliases in `<Styles.Resources>`).
  - Cover `CheckBox`, `Slider`, `RadioButton`, `TabControl` / `TabItem` (both `Border#PART_SelectedPipe` for `FluentTheme` and `Rectangle#PART_SelectedPipe` for `Fluent2Theme`), plus custom-catalog / host-composed `ListBoxItem` (`ContentPresenter#PART_ContentPresenter`, `Rectangle#PressedBackground`, `Rectangle#SelectionIndicator`) and `ComboBox` (`A2UiColorBgInputBrush`, `A2UiColorFgInputBrush`, `A2UiColorStrokeInputBrush`, `A2UiStrokeWidth`, `A2UiRadiusInput`, `A2UiControlInputPadding`, `Rectangle#Pill`).
  - Zero visual mutation to identical controls placed outside `A2UiSurface`.
- **Template-leak resets for `CalendarDatePicker` & `TimePicker` (`AVF-4`, `AVF-6`)**:
  - Reset leaked `Button` and `TextBox` style properties on `CalendarDatePicker /template/ Button#PART_Button`, `CalendarDatePicker /template/ TextBox#PART_TextBox`, and `TimePicker /template/ Button#PART_FlyoutButton` so `Fluent2Theme`'s `20px` calendar icon is unclipped and outer `CalendarDatePicker` / `TimePicker` display DTCG input tokens (`A2UiColorBgInputBrush`, `A2UiColorFgInputBrush`, `A2UiColorStrokeInputBrush`, `A2UiStrokeWidth`, `A2UiRadiusInput`, `A2UiControlInputPadding`).
- **`TextBox` placeholder & `.invalid` state (`AVR-10`, `FR-010`)**:
  - `a2ui|A2UiSurface TextBox`: `PlaceholderForeground="{DynamicResource A2UiColorFgMutedBrush}"`.
  - `.invalid` on `TextBox`, `CalendarDatePicker`, `TimePicker`: `BorderBrush="{DynamicResource A2UiColorDangerBorderBrush}"` (also targeting `/template/ Border#PART_BorderElement` for `TextBox`).
- **`Separator` (`AVF-2`)**:
  - `Separator.DividerHorizontal`: `Height="1"`, `MinHeight="1"`, `Background="{DynamicResource A2UiColorStrokeDefaultBrush}"`.
  - `Separator.DividerVertical`: `Width="1"`, `MinWidth="1"`, `Background="{DynamicResource A2UiColorStrokeDefaultBrush}"`.
  - Never bind `Height` or `Width` to `A2UiStrokeWidth` (it is `Thickness`, not `x:Double`).
- **Weighted `Grid` spacing (`AVR-7`)**:
  - `Grid.A2UiWeightedRow`: `ColumnSpacing="{DynamicResource A2UiSpaceM}"`.
  - `Grid.A2UiWeightedColumn`: `RowSpacing="{DynamicResource A2UiSpaceM}"`.
- **Markdown heading & inline code styles (`AVR-5`)**:
  - `TextBlock.Heading1`–`TextBlock.Heading5` mapped to DTCG `A2UiFontSize2Xl`/`Xl`/`L`/`M`/`S` + bold weight.
  - Inline code badge `Border.InlineCode` (`A2UiColorBgSubtleBrush`, small corner radius, subtle horizontal padding) wrapping monospace `TextBlock` (`A2UiFontFamilyMono`).
- **Allowlist safety**: Do **not** reference any of the 10 allowlisted Avalonia tokens (`UnusedTokenInvariantTests.cs:16-28`) unless intentionally updating `UnusedTokenInvariantTests` (`67` emitted = `57` wired + `10` allowlisted after removing `color.danger.bg`/`bg-hover`/`fg`).

## 2. Catalog Entry & Core API Contracts

- **`DateTimeInputComponent.cs:18` & `InputCatalogEntries.cs:136`**: Update stale XML doc comments from `(default true)` to `(default false)`.
- **`DividerCatalogEntry.ApplyAxis` (`DisplayCatalogEntries.cs:109-128`)**: Replace local `separator.Height = double.NaN` (`:117,124`) with `ClearValue(Layoutable.HeightProperty)` / `ClearValue(Layoutable.WidthProperty)`.
- **`LayoutCatalogEntries.BuildWeightedGrid` / `PopulateWeightedGrid` (`:468-524`)**: Add `"A2UiWeightedRow"` (for `Row`) or `"A2UiWeightedColumn"` (for `Column`) class to the constructed `Grid`.
- **`TextFieldCatalogEntry` (`InputCatalogEntries.cs:26-132`)**: Persistent stacked `TextBlock.FieldLabel` above `TextBox`; `PlaceholderText = context.Resolve(typed.Placeholder)` strictly (never `typed.Label`); error severity adds `"invalid"` class via `CheckHelper`.
- **`DateTimeInputCatalogEntry` (`InputCatalogEntries.cs:144-595`)**:
  - Default `enableDate = typed.EnableDate ?? false;` and `enableTime = typed.EnableTime ?? false;`.
  - `(false, false)`: empty/label+validation wrapper only (no picker).
  - `(true, true)`: 2-column `*, *` `Grid` (`ColumnSpacing = A2UiSpaceS`) holding `CalendarDatePicker` + `TimePicker` under one stacked `TextBlock.FieldLabel`.
  - `PlaceholderText` never receives `typed.Label`.
- **`ChoicePickerCatalogEntry` (`InputCatalogEntries.cs:596-1278`)**:
  - Persistent stacked `TextBlock.FieldLabel` (when declared).
  - Optional filter `TextBox` (`PlaceholderText = "Filter options..."`, class `"choice-filter"`) when `filterable: true`.
  - Option host: `WrapPanel` of `ToggleButton.chip` (`displayStyle: "chips"`, supporting both single & multi-select); `StackPanel` of `RadioButton` (`mutuallyExclusive` + `checkbox`); `StackPanel` of plain `CheckBox` (`multipleSelection` + `checkbox`). Zero `ComboBox`, `AutoCompleteBox`, or `ListBox`.
- **`SliderCatalogEntry` (`InputCatalogEntries.cs:1387-1549`)**:
  - Header `Grid` (`*`, `Auto`) above `Slider`: optional left `TextBlock.FieldLabel` + right-aligned live numeric `TextBlock.SliderValue` updated on `Slider.ValueChanged` and `Update`.
- **`ButtonCatalogEntry` (`ButtonCatalogEntry.cs`)**:
  - Preserve `IsEnabled = allPass`; replace `ToolTip`-only checks with `CheckHelper.ApplyChecks` / `UpdateChecks` so failing checks render a visible callout below the button (keeping `ModalCatalogEntry.HasButton` working).
- **`CheckHelper` (`CheckHelper.cs`)**:
  - Support vertical field wrappers containing an optional leading `Label` without breaking `FindInner<T>` or removing the label/input during `UpdateChecks`; toggle `"invalid"` class on the target input control for `"error"` severity.
- **`AvaloniaMarkdownHelper` & `TextCatalogEntry`**:
  - Single block: `TextBlock` (preserving fast path and `Tag` metadata).
  - Multi-block: vertical `StackPanel` (`Spacing = A2UiSpaceS`) with `Heading1`–`Heading5` classes, paragraph breaks, bullet list rows (`•` marker + wrapped body), and subtle inline code pill badges (preserving `MarkdownSubsetParser` link/image stripping).
- **`ImageCatalogEntry` (`MediaCatalogEntries.cs:15-182`)**:
  - Default null/unrecognized `typed.Variant` to `"mediumFeature"`.
  - Apply exact Blazor sizing table (`icon` 24×24, `avatar` 40×40 circular `EllipseGeometry` clip, `smallFeature` max-width 100, `mediumFeature` max-width 384, `largeFeature` max-height 400, `header` full width × 200). Keep root control as `Image`.
- **`VideoCatalogEntry` & `AudioPlayerCatalogEntry` (`DisplayCatalogEntries.cs:132-203`) & `CatalogRegistry.CreateDefault` (`CatalogRegistry.cs:91`)**:
  - Preserve `8e6a4a6` `MediaUrlPolicy.FormatSafeUrl` and `AudioPlayer.description`.
  - Render compact styled `Border` cards (`< 500px` height).
  - Extend `VideoCatalogEntry` ctor with optional `(A2UiAvaloniaOptions? options = null, IA2UiImageLoader? imageLoader = null, ILogger<VideoCatalogEntry>? logger = null)` wired from `CatalogRegistry.CreateDefault`, asynchronously decoding allowed `posterUrl` thumbnails via `IA2UiImageLoader.LoadAsync` (falling back cleanly to card summary on absence/invalid/error).
- **`AvaloniaHeadlessTestDriver`**:
  - Support `RadioButton` group / `CheckBox` stack / filter `TextBox` + `WrapPanel` in `SelectChoicesAsync`, `ExtractState`, and `InferComponentType`.
  - Update `UnwrapInputContainer` and `BuildAttributes` to handle optional leading `TextBlock.FieldLabel` before the interactive control and read below-button validation callouts.
