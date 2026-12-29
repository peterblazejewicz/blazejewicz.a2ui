# Data Model & Visual Contracts: Milestone `009`

**Feature**: `specs/009-visual-design-parity-and-theme-alignment/spec.md`  
**Date**: 2026-12-29

---

## 1. Blazor CSS Selector & Razor Class Mapping

All rules reside in `src/A2Ui.Blazor/wwwroot/css/a2ui-default.css` inside `@layer a2ui.base` (preserving `@layer a2ui.base, a2ui.composer;`, zero `.razor.css`, zero `MarkupString`, zero inline `style="..."`).

| ID | Component File | Emitted Razor Class(es) | CSS Action |
| :--- | :--- | :--- | :--- |
| `BLZ-1` *(Committed `0d2ff61`)* | `A2UiIcon.razor` | `svg.a2ui-icon` | Preserve `svg.a2ui-icon { fill: currentColor; }` |
| `BLZ-2` | `A2UiTextField.razor` | `.a2ui-textfield` (on `<input>` and `<textarea>`) | Share token rules with `.a2ui-input` / `.a2ui-textarea`; `textarea.a2ui-textfield` inherits base font, `min-height: 5.5rem`, `resize: vertical` |
| `BLZ-3` | `A2UiDateTimeInput.razor` | `.a2ui-datetime-input`, `.a2ui-datetime-label`, `.a2ui-datetime-field`, `.a2ui-datetime-pair` | Stacked label + full-width token-styled input(s); equal-width 2-column grid/flex row for `.a2ui-datetime-pair` |
| `BLZ-4` | `A2UiChoicePicker.razor` | `.a2ui-choice-option`, `.a2ui-choice-picker-chip-list`, `.a2ui-choice-picker-filter` | `.a2ui-choice-option` inline-flex + `gap: var(--a2ui-space-s)`; `.a2ui-choice-picker-chip-list` flex-wrap + `gap: var(--a2ui-space-s)`; `.a2ui-choice-picker-filter` shares input token styling |
| `BLZ-5` | `A2UiAudioPlayer.razor` | `<figure class="a2ui-audio-player">`, `<figcaption class="a2ui-audio-description">` | `margin: 0; display: flex; flex-direction: column; gap: var(--a2ui-space-xs);`; move `<figcaption>` **above** `<audio controls>` |
| `BLZ-6` | `A2UiButton.razor`, `A2UiCheckBox.razor` | `.a2ui-button-wrapper`, `.a2ui-checkbox-wrapper` | Vertical flex column wrapper (`gap: var(--a2ui-space-xs)`) so `.a2ui-validation-error` stacks below control (avoid `.a2ui-field` on `CheckBox` to prevent bold label specificity leak) |
| `BLZ-7` | `A2UiModal.razor` | `.a2ui-modal-close` | `display: flex; margin-inline-start: auto; margin-block-end: var(--a2ui-space-xs);` (top-right alignment; keep class name) |
| `BLZ-8` | `A2UiButton.razor`, `A2UiVideo.razor` | `.a2ui-button .a2ui-text`, `.a2ui-video` | `.a2ui-button .a2ui-text { font-weight: inherit; }`; `.a2ui-video { max-height: 400px; }` |
| `BLZ-9` | Validation callouts | `.a2ui-validation-error` (`[data-severity="error\|warning\|info"]`) | Full `border: var(--a2ui-stroke-width) solid ...; border-radius: var(--a2ui-radius-control);` with per-severity `border-color` |
| `Slider` | `A2UiSlider.razor` | `.a2ui-slider-header`, `.a2ui-slider-value`, `.a2ui-slider` | Header row (`justify-content: space-between`) with left label + right-aligned live numeric `<output>`; `background: transparent` + softened runnable-track dark styling |

---

## 2. Avalonia `A2UiSurface`-Scoped Styling & Dual Host-Theme Template Parts (`12.2.2`)

Every native control override is scoped beneath `a2ui|A2UiSurface` using `{DynamicResource A2Ui...}` (zero `<StaticResource>` aliases in `<Styles.Resources>`, zero `Avalonia.Themes.*` references in `src/`).

| Control | `FluentTheme` Template Part(s) | `Fluent2Theme` Template Part(s) | Bound DTCG Tokens |
| :--- | :--- | :--- | :--- |
| `A2UiSurface` | — | — | `A2UiColorBgCanvasBrush`, `A2UiColorFgDefaultBrush`, `A2UiSpacing.UniformPadding` = `A2UiSpaceL` |
| `Button` (`default`, `.accent`, `.borderless`, `:disabled`, + custom ASCII variant passthrough) | `ContentPresenter#PART_ContentPresenter` | `ContentPresenter#PART_ContentPresenter` | `A2UiColorBrandBgBrush`/`HoverBrush`/`FgBrush`, `A2UiColorBrandTextBrush`/`HoverBrush`, muted/dimmed `:disabled` (non-standard `.danger` & `color.danger.bg`/`bg-hover`/`fg` removed) |
| `TextBlock.Body` inside `Button` | — | — | Variant-matched foreground (never overrides `Button.Foreground` with default fg) |
| `Separator` (`.DividerHorizontal`, `.DividerVertical`) | `<Border>` (uses `Height`/`Width`; avoid local `double.NaN`) | `<Border>` (no `Padding` binding) | `Background = A2UiColorStrokeDefaultBrush`, `Height="1"` / `Width="1"` (note: `A2UiStrokeWidth` is `Thickness`, not `x:Double`) |
| `CheckBox` (`:checked`) | `Border#NormalRectangle`, `Path#CheckGlyph` | `Border#NormalRectangle`, `Path#CheckGlyph` | `A2UiColorBrandBgBrush`, `A2UiColorBrandBgHoverBrush`, `A2UiColorBrandFgBrush` |
| `Slider` | `RepeatButton#PART_DecreaseButton`, `RepeatButton#PART_IncreaseButton`, `Thumb` | `RepeatButton#PART_DecreaseButton`, `RepeatButton#PART_IncreaseButton`, `Thumb` | `A2UiColorBrandBgBrush`, `A2UiColorBrandBgHoverBrush`, `A2UiColorBgSubtleBrush` |
| `RadioButton` (`:checked`) | `Ellipse#CheckOuterEllipse`, `Ellipse#CheckGlyph` | `Ellipse#CheckOuterEllipse`, `Ellipse#CheckGlyph` | `A2UiColorBrandBgBrush`, `A2UiColorBrandFgBrush` |
| `TabControl` / `TabItem` | `Border#PART_SelectedPipe` (`Background`), `ContentPresenter#PART_SelectedContentHost` | `Rectangle#PART_SelectedPipe` (`Fill`), `ContentPresenter#PART_SelectedContentHost` | `A2UiColorStrokeDefaultBrush` bottom rule, `A2UiColorBrandTextBrush` active, `A2UiColorFgMutedBrush` inactive, `A2UiSpaceM` panel top padding |
| `ListBoxItem` *(custom/host controls)* | `ContentPresenter#PART_ContentPresenter` | `Rectangle#PressedBackground`, `Rectangle#SelectionIndicator` | `A2UiColorBrandBgBrush` / `A2UiColorBgSubtleBrush` |
| `ComboBox` *(custom/host controls)* | `Border#Background`, `PathIcon#DropDownGlyph` | `Border#Background`, `Rectangle#Pill` | `A2UiColorBgInputBrush`, `A2UiColorFgInputBrush`, `A2UiColorStrokeInputBrush`, `A2UiStrokeWidth`, `A2UiRadiusInput`, `A2UiControlInputPadding` |
| `TextBox` | `Border#PART_BorderElement`, `TextBlock#PART_FloatingPlaceholder` | `Border#PART_BorderElement`, `TextBlock#PART_FloatingPlaceholder` | `PlaceholderForeground = A2UiColorFgMutedBrush`; `.invalid` → `BorderBrush = A2UiColorDangerBorderBrush` |
| `CalendarDatePicker` | `Border#Background`, `TextBox#PART_TextBox`, `Button#PART_Button` | `Border#Background`, `TextBox#PART_TextBox`, `Button#PART_Button` (`20px` icon button) | Reset leaked `Button`/`TextBox` style props on template parts; apply DTCG input tokens to outer control |
| `TimePicker` | `Button#PART_FlyoutButton` | `Button#PART_FlyoutButton` | Reset leaked `Button` style props on `PART_FlyoutButton`; apply DTCG input tokens to outer control |
| Weighted `Grid` (`.A2UiWeightedRow` / `.A2UiWeightedColumn`) | — | — | `ColumnSpacing` / `RowSpacing` = `A2UiSpaceM` (`12` Fluent 2 / `16` Composer) |

---

## 3. Unified Form-Field Anatomy & Validation State Model

Applies to `TextField`, `DateTimeInput`, `ChoicePicker`, and `Slider` on both renderers (plus `Button` and `CheckBox` vertical validation callout stacking):

| Slot | Required? | Content / Behavior |
| :--- | :--- | :--- |
| **Header / Label row** | When `label` is declared (`TextField.label` is required in `catalog.json`) | Persistent `Label` (`FontSizeS`, `SemiBold`, `FgDefault`); for `Slider`, 2-column row with left `Label` and right-aligned live numeric value readout |
| **Interactive control** | Yes (except `DateTimeInput` when both flags are `false`) | Full-width token-styled control; `PlaceholderText` reserved exclusively for `typed.Placeholder` (never `typed.Label`); gets `.invalid` / `aria-invalid="true"` and `DangerBorder` stroke when first failing check has severity `"error"` |
| **Validation callout** | When `FirstFailingCheck` is non-null | Stacked immediately below control; full `1px` (`A2UiStrokeWidth` / `--a2ui-stroke-width`) border with `A2UiRadiusControl` / `--a2ui-radius-control` and severity-colored `*SurfaceBrush`/`*BorderBrush`/`*TextBrush` (`error`, `warning`, `info`) |

---

## 4. `DateTimeInput` 4-State Matrix (`catalogs/basic/v1/catalog.json` Defaults)

Omitted `enableDate` and `enableTime` both default to `false`.

| `enableDate` | `enableTime` | Blazor Output | Avalonia Output | Wire / Model Format |
| :---: | :---: | :--- | :--- | :--- |
| `false` *(or omitted)* | `false` *(or omitted)* | Wrapper + optional label/validation only (no `<input>`) | Wrapper + optional label/validation only (no picker) | Unchanged |
| `true` | `false` *(or omitted)* | Single full-width `<input type="date">` | Single full-width `CalendarDatePicker` | `yyyy-MM-dd` |
| `false` *(or omitted)* | `true` | Single full-width `<input type="time">` | Single full-width `TimePicker` | `HH:mm:ss` |
| `true` | `true` | `.a2ui-datetime-pair` (`role="group"`): equal-width `<input type="date">` + `<input type="time">` | 2-column `*, *` `Grid` (`ColumnSpacing = A2UiSpaceS`): `CalendarDatePicker` + `TimePicker` | `yyyy-MM-ddTHH:mm:ss` (offset preserved on read) |

---

## 5. `ChoicePicker` Orthogonal 8-State Matrix

`variant`, `displayStyle`, and `filterable` compose orthogonally on both Blazor and Avalonia (no `ComboBox`, `AutoCompleteBox`, or `ListBox` in `ChoicePicker`).

| `variant` | `displayStyle` | `filterable` | Blazor Control | Avalonia Control | Selection Cardinality |
| :--- | :--- | :---: | :--- | :--- | :--- |
| `mutuallyExclusive` | `checkbox` *(default)* | `false` | `<input type="radio">` group | `StackPanel` of `RadioButton` (shared `GroupName`) | 0 or 1 |
| `mutuallyExclusive` | `checkbox` *(default)* | `true` | Search `<input type="search">` + radio group | Filter `TextBox` + `RadioButton` stack | 0 or 1 |
| `multipleSelection` | `checkbox` *(default)* | `false` | `<input type="checkbox">` list | `StackPanel` of plain `CheckBox` | 0..N |
| `multipleSelection` | `checkbox` *(default)* | `true` | Search `<input type="search">` + checkbox list | Filter `TextBox` + `CheckBox` stack | 0..N |
| `mutuallyExclusive` | `chips` | `false` | `.a2ui-choice-picker-chip-list` (`button.a2ui-chip`) | `WrapPanel` of `ToggleButton.chip` (single-select) | 0 or 1 |
| `mutuallyExclusive` | `chips` | `true` | Search `<input type="search">` + chip list | Filter `TextBox` + chip `WrapPanel` (single-select) | 0 or 1 |
| `multipleSelection` | `chips` | `false` | `.a2ui-choice-picker-chip-list` (`button.a2ui-chip`) | `WrapPanel` of `ToggleButton.chip` (multi-select) | 0..N |
| `multipleSelection` | `chips` | `true` | Search `<input type="search">` + chip list | Filter `TextBox` + chip `WrapPanel` (multi-select) | 0..N |

---

## 6. `Image.variant` Sizing & Clip Contract

Mirrors `src/A2Ui.Blazor/wwwroot/css/a2ui-default.css:274-303` and `catalogs/basic/v1/catalog.json` default (`mediumFeature`).

| `variant` | Blazor CSS | Avalonia `Image` Properties |
| :--- | :--- | :--- |
| `icon` | `width: 24px; height: 24px;` | `Width = 24; Height = 24;` |
| `avatar` | `width: 40px; height: 40px; border-radius: 50%; object-fit: cover;` | `Width = 40; Height = 40; Clip = new EllipseGeometry(new Rect(0, 0, 40, 40));` (`UniformToFill` when fit omitted) |
| `smallFeature` | `max-width: 100px;` | `MaxWidth = 100;` |
| `mediumFeature` *(default)* | `width: 100%; max-width: 24rem;` (`384px`) | `MaxWidth = 384;` |
| `largeFeature` | `max-height: 400px;` | `MaxHeight = 400;` |
| `header` | `width: 100%; height: 200px; object-fit: cover;` | `HorizontalAlignment = Stretch; Height = 200;` (`UniformToFill` when fit omitted) |

---

## 7. Expanded 10-Scenario `ThemeShowcaseMatrix`

Viewport remains `1024×900`. Scenario naming: `{renderer}-{host}-{preset}-{mode}-{scenario}.png`.

| # | Scenario ID | Status | Primary Coverage |
| :---: | :--- | :--- | :--- |
| 1 | `kitchen-sink` | Updated (`GalleryKitchenSink.cs` multi-pixel PNG) | All 18 Basic Catalog `v1` components |
| 2 | `nested-cards` | Existing | 3-level card surface & stroke alternation |
| 3 | `button-variants` | Updated (standard Basic Catalog `v1`) | `default`, `primary`, `borderless` foreground & fill fidelity (`danger` removed) |
| 4 | `validation-callouts` | Existing | `error`, `warning`, `info` full `1px` border callouts + invalid input borders |
| 5 | `forms` | **New** | `TextField` (short/long/placeholder), `DateTimeInput` (date, time, dual), `ChoicePicker` (radio, checkbox, chips, filterable), `Slider` (label + readout) |
| 6 | `icons-dark` | **New** | 12+ Basic Catalog icons verifying foreground `currentColor` inheritance in dark mode |
| 7 | `media-variants` | **New** | All 6 `Image.variant` values (including circular `avatar`), `Video` (inline base64 + poster card), `AudioPlayer` (description above + inline base64) |
| 8 | `markdown` | **New** | Headings `h1`–`h5`, paragraphs, bullet list items, inline code pill, stripped link safety |
| 9 | `tabs-layout-dividers` | **New** | `Tabs` strip/active underline/panel padding, weighted `Row`/`Column` `A2UiSpaceM` gaps, horizontal & vertical `Divider` |
| 10 | `disabled-controls` | **New** | Disabled `Button` (with & without failing check below button), disabled `TextField`, `CheckBox`, `Slider`, `ChoicePicker` |

- **Avalonia captures**: `2 hosts (fluent, fluent2) × 2 presets (fluent2, composer) × 2 modes (light, dark) × 10 scenarios` = **`80` PNGs**.
- **Blazor captures**: `2 presets (fluent2, composer) × 2 modes (light, dark) × 10 scenarios` = **`40` PNGs**.
- **Total**: **`120` PNGs** (up from `48`).

---

## 8. `0.8.0` Package Train & Payload Budgets

| Group | Packages | Version | Notes |
| :--- | :--- | :--- | :--- |
| `lock-step:a2ui` (`<LockStepTrain>a2ui</LockStepTrain>`) | `AgUi.Protocol`, `A2Ui.Core`, `A2Ui.AgUi`, `A2Ui.Avalonia`, `A2Ui.Blazor` | `0.7.0` → **`0.8.0`** | Inherited from `Directory.Build.props`; exact `[version]` intra-repo pinning |
| Independent Preview Composer (no `<LockStepTrain>`) | `A2Ui.Composer`, `A2Ui.Composer.Blazor`, `A2Ui.Composer.Avalonia` | **`0.2.0-preview.1`** (unchanged) | `15ada2d` changed internal measurement only (no public API change) |

| Budget Guard | Limit | Test Location |
| :--- | :--- | :--- |
| Blazor WASM Host (Layer 3 Brotli) | `< 2,240,049` B | `tests/A2Ui.Wasm.E2E.Tests/Suites/BlazorWasmComposerHostE2eTests.cs:18` |
| Avalonia WASM Host (Layer 3 Brotli) | `< 5,423,711` B | `tests/A2Ui.Wasm.E2E.Tests/Suites/AvaloniaWasmComposerHostE2eTests.cs:17` |
| GitHub Pages Blazor `_framework/` (Gzip) | `<= 2,936,012` B | `tests/A2Ui.Wasm.E2E.Tests/Suites/GitHubPagesStaticSiteE2eTests.cs:21` |
| GitHub Pages Blazor total host (Gzip) | `<= 3,145,728` B | `tests/A2Ui.Wasm.E2E.Tests/Suites/GitHubPagesStaticSiteE2eTests.cs:22` |
| GitHub Pages Avalonia (Gzip) | `<= 7,864,320` B | `tests/A2Ui.Wasm.E2E.Tests/Suites/GitHubPagesStaticSiteE2eTests.cs:23` |
| Blazor token invariant | `71` emitted = `69` wired + `2` allowlisted (`color.danger.bg`/`bg-hover`/`fg` removed) | `tests/A2Ui.Core.Tests/UnusedTokenInvariantTests.cs:93-94` |
| Avalonia token invariant | `67` emitted = `57` wired + `10` allowlisted (`color.danger.bg`/`bg-hover`/`fg` removed; Composer `41`) | `tests/A2Ui.Core.Tests/UnusedTokenInvariantTests.cs:60-61` |
| WCAG 2.2 AA contrast matrix (`TokenInvariant.WcagContrastPairs`) | `76` pairs (`38` templates × `2` themes) | `tests/A2Ui.Core.Tests/DesignTokenContrastTests.cs:107-108` |

---

## 9. Shared Declarative Behavioral Parity Corpus (`BasicCatalogBehaviorScenario`)

Stored in `tests/A2Ui.Renderer.ContractTests/Behaviors/basic-catalog-behaviors.json` (single source of truth for Suite 1 Layer 4 and Suite 2 Tier 1/2).

| Field | Type / Constraints | Purpose |
| :--- | :--- | :--- |
| `BasicCatalogBehaviorScenario.ScenarioId` | `string` (required, unique kebab-case) | Stable identifier reported identically by Suite 1 and Suite 2 |
| `BasicCatalogBehaviorScenario.Component` | `string` (required, Basic Catalog `v1` component name) | Groups coverage across all 18 Basic Catalog `v1` components |
| `BasicCatalogBehaviorScenario.UpstreamCompatible` | `bool` (required) | `true` for payloads accepted by pinned `a2ui-project/composer` (`00a78e4`); `false` strictly for `@checks` (executed by Suite 2 only until `composer-pin.json` advances) |
| `BasicCatalogBehaviorScenario.Messages` | `JsonArray` (required, ordered `v1.0` envelopes) | Initial A2UI surface payloads sent verbatim to each renderer |
| `BasicCatalogBehaviorScenario.Steps` | `array` (required, declarative interaction steps: `setText`, `click`, `setChecked`, `filterChoices`, `selectChoices`, `setSlider`, `setDateTime`, `selectTab`, `closeModal`) | Renderer-blind user interactions mapped to ARIA/Playwright in Suite 1 and `IRenderedSurfaceHandle` (including `FilterChoicesAsync`) in Suite 2 |
| `BasicCatalogBehaviorScenario.Expectations` | `array` (required, declarative assertions: `labelVisible`, `textVisible`, `textAbsent`, `actionEmitted`, `modalOpen`, `nodeCount`, `valueEquals`, `validationVisible`, `errorBorder`) | Identical expected outcomes enforced blindly in Suite 1 (`Upstream Angular ⇔ Blazor WASM`) and Suite 2 (`Blazor ⇔ Avalonia`) |

### Two-Suite Execution Matrix

| Suite | Layer / Tooling | Renderers | Scenario Subset |
| :--- | :--- | :--- | :--- |
| **Suite 1** | Layer 4 (`tools/verify-behavioral-parity.mjs`, Node + Playwright, `.github/workflows/composer-nightly.yml`) | Upstream Angular (`ng-basic-catalog`) ⇔ Blazor WASM Composer Host (+ `RENDER_SUCCESS`/`SURFACE_RESIZE` on Avalonia WASM) | `UpstreamCompatible == true` |
| **Suite 2** | Tier 1/2 (`BasicCatalogBehavioralParityContractSuite`, pure `.NET`, Node-free) | Blazor (bUnit) ⇔ Avalonia (`AvaloniaHeadlessTestDriver`) | 100% (`true` + `false`) |
