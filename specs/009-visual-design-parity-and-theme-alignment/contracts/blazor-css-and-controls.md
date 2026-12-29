# Contract: Blazor CSS Reconciliation & Control Composition

**Scope**: `src/A2Ui.Blazor/` + Blazor contract drivers (`BlazorBunitTestDriver`, `PlaywrightRendererTestDriver`)  
**CSP Invariant**: Strict CSP (`style-src 'self'` without `'unsafe-inline'`); zero `MarkupString`, zero inline `style="..."`, zero `.razor.css`; all rules inside `@layer a2ui.base` in `src/A2Ui.Blazor/wwwroot/css/a2ui-default.css`.

---

## 1. Preserved Existing Contracts (Do Not Break)

- `svg.a2ui-icon { fill: currentColor; }` (`a2ui-default.css:319-321`) — asserted by `V04WasmReadinessTests.DefaultStylesheet_SetsCurrentColorFillOnDirectSvgIcon` and `CspAndAccessibilityAxeE2eTests.DarkMode_SvgIcons_InheritForegroundFillAndPreserveSizingAsync`.
- `.a2ui-textfield` class retained on `<input>` and `<textarea>` (`A2UiTextField.razor`) — asserted by `RenderModeAndHydrationE2eTests.cs:137` and `ModalKeyboardAndOpenUrlE2eTests.cs:95`.
- `.a2ui-modal-close` class retained on modal close `<button>` (`A2UiModal.razor`) — asserted by `ModalKeyboardAndOpenUrlE2eTests.cs:91-101`.
- Allowlisted unused tokens `--a2ui-color-fg-secondary` and `--a2ui-space-xl` remain unreferenced (`UnusedTokenInvariantTests.cs:31-35, 93-94`; updated count `71` emitted = `69` wired + `2` allowlisted after removing `color.danger.bg`/`bg-hover`/`fg`).
- Remove `.a2ui-button[data-variant="danger"]` (`a2ui-default.css:828-837`). Preserve `A2UiButton.razor` `data-variant="@variant"` passthrough so consumers can define custom tokens + `.a2ui-button[data-variant="secondary"]` with zero C# changes (covered by an internal strict-CSP Blazor functional test).

## 2. Stylesheet Additions & Reconciliations (`a2ui-default.css`)

1. **TextField (`BLZ-2`)**:
   - Extend `.a2ui-input, .a2ui-textarea, .a2ui-datetime` selector groups (`:focus`, `::placeholder`, `:disabled`, `@media (prefers-reduced-motion: reduce)`) to include `.a2ui-textfield`, `.a2ui-datetime-field`, and `.a2ui-choice-picker-filter`.
   - Extend `.a2ui-textarea` rule to include `textarea.a2ui-textfield` (`font-family: inherit; min-height: 5.5rem; resize: vertical;`).
2. **DateTimeInput (`BLZ-3`)**:
   - `.a2ui-datetime-input`: flex column with `gap: var(--a2ui-space-xs); width: 100%; min-width: 0;`.
   - `.a2ui-datetime-label`: `color: var(--a2ui-color-fg-default); font-size: var(--a2ui-font-size-s); font-weight: var(--a2ui-font-weight-semibold);`.
   - `.a2ui-datetime-pair`: `display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: var(--a2ui-space-s); width: 100%;`.
3. **ChoicePicker (`BLZ-4`)**:
   - `.a2ui-choice-option`: `display: inline-flex; align-items: center; gap: var(--a2ui-space-s); cursor: pointer;`.
   - `.a2ui-choice-picker-chip-list`: `display: flex; flex-wrap: wrap; gap: var(--a2ui-space-s);`.
4. **AudioPlayer (`BLZ-5`)**:
   - `.a2ui-audio-player`: `margin: 0; display: flex; flex-direction: column; gap: var(--a2ui-space-xs); width: 100%;`.
   - `.a2ui-audio-description`: `color: var(--a2ui-color-fg-default); font-size: var(--a2ui-font-size-s); font-weight: var(--a2ui-font-weight-semibold);`.
5. **Button & CheckBox Vertical Validation Wrappers (`BLZ-6`)**:
   - `.a2ui-button-wrapper`: `display: inline-flex; flex-direction: column; align-items: flex-start; gap: var(--a2ui-space-xs);`.
   - `.a2ui-checkbox-wrapper`: `display: flex; flex-direction: column; align-items: flex-start; gap: var(--a2ui-space-xs);`.
6. **Modal Close Alignment (`BLZ-7`)**:
   - `.a2ui-modal-close`: `display: flex; margin-inline-start: auto; margin-block-end: var(--a2ui-space-xs);` (positions `×` at top-right).
7. **Button Child Text Weight & Video Cap (`BLZ-8`)**:
   - `.a2ui-button .a2ui-text` (and `[data-variant="body"]`): `font-weight: inherit;` (preserves `--a2ui-font-weight-button`).
   - `.a2ui-video`: add `max-height: 400px;`.
8. **Validation Callout Full Border (`BLZ-9`)**:
   - `.a2ui-validation-error`: replace `border-inline-start: 3px solid ...` with `border: var(--a2ui-stroke-width) solid var(--a2ui-color-danger-border); border-radius: var(--a2ui-radius-control);`.
   - `[data-severity="warning"]` → `border-color: var(--a2ui-color-warning-border);`.
   - `[data-severity="info"]` → `border-color: var(--a2ui-color-info-border);`.
9. **Slider Header & Softened Dark Track**:
   - `.a2ui-slider-header`: `display: flex; align-items: baseline; justify-content: space-between; gap: var(--a2ui-space-s);`.
   - `.a2ui-slider-value`: `color: var(--a2ui-color-fg-muted); font-size: var(--a2ui-font-size-s); font-variant-numeric: tabular-nums; margin-inline-start: auto;`.
   - `.a2ui-slider`: replace rectangular `background: var(--a2ui-color-bg-subtle);` with `background: transparent;`, adding `::-webkit-slider-runnable-track` / `::-moz-range-track` styled with `background: var(--a2ui-color-stroke-default); height: 4px; border-radius: var(--a2ui-radius-pill);`.

## 3. Razor Component DOM Contracts

- **`A2UiDateTimeInput.razor`**:
  - Defaults: `enableDate = typed.EnableDate ?? false;`, `enableTime = typed.EnableTime ?? false;` (per `catalogs/basic/v1/catalog.json`).
  - `(false, false)`: renders `<div class="a2ui-datetime-input">` with optional label and optional validation callout only (zero `<input>` elements).
  - `(true, true)`: renders `<div class="a2ui-datetime-pair" role="group" aria-labelledby="@labelId">` containing `<input type="date" class="a2ui-datetime-field" aria-label="Date" ...>` and `<input type="time" class="a2ui-datetime-field" aria-label="Time" ...>`. Writes combined ISO 8601 (`yyyy-MM-ddTHH:mm:ss` when both parts present, or partial ISO string / preserves existing opposite part when editing one side).
- **`A2UiAudioPlayer.razor`**:
  - Renders `<figcaption class="a2ui-audio-description">` **before** `<audio class="a2ui-audio" controls ...>` (or blocked media notice).
- **`A2UiButton.razor`**:
  - Wraps `<button class="a2ui-button" data-variant="@variant" ...>` and optional `<span class="a2ui-validation-error" ...>` inside `<div class="a2ui-button-wrapper">`.
  - Passes arbitrary `typed.Variant` through to `data-variant="@variant"` for zero-C# consumer styling under strict CSP (verified by an internal test adding custom CSS tokens + `.a2ui-button[data-variant="secondary"]`).
- **`A2UiCheckBox.razor`**:
  - Wraps `<label class="a2ui-checkbox">` and optional `<span class="a2ui-validation-error" ...>` inside `<div class="a2ui-checkbox-wrapper">`.
- **`A2UiImage.razor`**:
  - Default omitted or unrecognized `typed.Variant` to `"mediumFeature"` (emitting `data-variant="mediumFeature"` per `catalogs/basic/v1/catalog.json` and `data-model.md` §6 `Image.variant`).
- **`A2UiSlider.razor`**:
  - Renders `<div class="a2ui-slider-header">` with optional `<label class="a2ui-label">` on the left and `<output class="a2ui-slider-value" for="@this._inputId">@formattedValue</output>` on the right (always shown even if label is omitted).
- **Contract Test Drivers**:
  - `BlazorBunitTestDriver` (`BuildSnapshot`, `SetDateTimeAsync`) and `PlaywrightRendererTestDriver` (`InspectTreeAsync`, `SetDateTimeAsync`): when a `DateTimeInput` node contains both `input[type="date"]` and `input[type="time"]`, combine their values into `yyyy-MM-ddTHH:mm:ss` for snapshot inspection and split ISO date-time strings across both inputs during `SetDateTimeAsync` so upstream `restaurant_list_booking.yaml` passes.
