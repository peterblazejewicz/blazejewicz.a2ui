# Theming and Theme Swapping

`Blazejewicz.A2Ui` generates its Blazor CSS and Avalonia XAML theme tokens from a single set of bounded W3C DTCG `2025.10` JSON files, keeping both renderers in visual parity with Fluent 2 defaults and an optional A2UI Composer overlay.

---

## 1. Overview: Single-Source DTCG `2025.10` Tokens

Canonical source files live under `tokens/`:

- `tokens/fluent2.tokens.json` — base Fluent 2 semantic theme (32 mode-aware color tokens + 39 mode-invariant structural, spacing, radius, and typography tokens = 71 tokens total).
- `tokens/composer.tokens.json` — sparse overlay overriding selected Fluent 2 token paths for upstream A2UI Composer parity.

The pure-.NET generator `tools/A2Ui.TokenGen` validates both JSON files (type checking, alias resolution, cycle detection, and strict `light`/`dark` mode pairs) and emits four deterministic, UTF-8 (no BOM), LF-terminated artifacts (`71` Blazor CSS custom properties = `69` wired + `2` palette-only allowlisted; `67` Avalonia XAML resource keys = `57` wired + `10` allowlisted, omitting unitless `font.lineHeight.*`; `41` Avalonia Composer XAML keys / `44` Blazor Composer CSS properties):

| Target | Base Output | Composer Overlay Output |
|--------|-------------|-------------------------|
| Blazor CSS | `src/A2Ui.Blazor/wwwroot/css/a2ui-tokens.css` (`@layer a2ui.base`) | `src/A2Ui.Blazor/wwwroot/css/a2ui-composer.css` (`@layer a2ui.composer`) |
| Avalonia XAML | `src/A2Ui.Avalonia/Themes/A2UiTokens.axaml` (`A2UiTokens`) | `src/A2Ui.Avalonia/Themes/A2UiComposerTokens.axaml` (`A2UiComposerTokens`) |

Do not hand-edit generated files. Regenerate or verify zero drift with:

```bash
# Regenerate all four artifacts atomically
dotnet run --project tools/A2Ui.TokenGen/A2Ui.TokenGen.csproj

# Verify committed artifacts match tokens/*.tokens.json byte-for-byte (exit code 1 on drift)
dotnet run --project tools/A2Ui.TokenGen/A2Ui.TokenGen.csproj -- --check

# Optional inner-loop watcher (re-emits atomically on tokens/ edits; cannot be combined with --check)
dotnet run --project tools/A2Ui.TokenGen/A2Ui.TokenGen.csproj -- --watch
```

Pass `--root <repo-root>` to override repository root discovery (defaults to walking upward from the current directory or `AppContext.BaseDirectory` to `A2Ui.slnx`).

---

## 1a. Visual Verification and Cached Before/After Diff

- **Unused-token invariant (`tests/A2Ui.Core.Tests/UnusedTokenInvariantTests.cs`):** Fails Tier 0 if any emitted Avalonia (`67` keys: `57` wired + `10` allowlisted) or Blazor (`71` keys: `69` wired + `2` allowlisted) token is unused without an explicit allowlist entry or if any allowlist entry goes stale:
  - Avalonia allowlisted (`10` keys): `A2UiColorShadowCardBrush`, `A2UiColorShadowModalBrush`, `A2UiColorOverlayBackdropBrush`, `A2UiFontFamilyBase`, `A2UiStrokeWidthFocus`, `A2UiFocusOffset`, `A2UiSpaceXl`, `A2UiColorFgSecondaryBrush`, `A2UiFontWeightMedium`, `A2UiFontWeightRegular`.
  - Blazor palette-only allowlisted (`2` keys): `--a2ui-color-fg-secondary`, `--a2ui-space-xl`.
- **Two-suite blind behavioral parity (`tests/A2Ui.Renderer.ContractTests/Behaviors/basic-catalog-behaviors.json`):** Single declarative corpus executed blindly across renderers:
  - **Suite 1 (Layer 4, Node + Playwright):** `tools/verify-behavioral-parity.mjs` compares pinned Upstream Angular (`ng-basic-catalog`) against the published Blazor WASM Composer host (plus `RENDER_SUCCESS`/`SURFACE_RESIZE` checks on Avalonia WASM) for every scenario with `upstreamCompatible: true`.
  - **Suite 2 (Tier 1/2, pure `.NET`):** `BasicCatalogBehavioralParityContractSuite` executes 100% of scenarios (including `upstreamCompatible: false` `@checks` validation scenarios) identically against both Blazor (bUnit) and Avalonia (`AvaloniaHeadlessTestDriver`). Note: `disabled-controls` disables the button via failing `@checks` because Basic Catalog `v1` has no `disabled` property on input controls.
- **Expanded 10-scenario visual showcase (`ThemeShowcaseMatrix.cs`):** Covers `kitchen-sink`, `nested-cards`, `button-variants`, `validation-callouts`, `forms`, `icons-dark`, `media-variants`, `markdown`, `tabs-layout-dividers`, and `disabled-controls` = **`120` PNGs** (`80` Avalonia across `FluentTheme`/`Fluent2Theme` × `fluent2`/`composer` × `light`/`dark`, plus `40` Blazor across `fluent2`/`composer` × `light`/`dark`).
- **Isolated Avalonia Skia visual suite (`tests/A2Ui.Avalonia.VisualTests/`):** Runs real Skia rasterization (`UseSkia()`, `UseHeadlessDrawing = false`, `WithInterFont()`) tagged `[Trait("Category", "Visual")]`, excluded from default Tier 0/1 runs and invoked via `tools/verify.ps1 -Visual` / `bash tools/verify.sh --visual`.
- **Cached same-OS visual diff (`tools/visual-diff.ps1` / `tools/visual-diff.sh` + `tools/A2Ui.VisualDiff/`):** Pure-.NET SkiaSharp PNG comparator emitting a self-contained HTML report (`.visual-cache/report/index.html`) using a single warm reusable git worktree at `.visual-cache/worktree/`. Supports `--base` / `-Base <ref>`, `--renderer` / `-Renderer auto|avalonia|blazor|all` (auto-scoped by default), `--filter` / `-Filter <pattern>`, `--fail-on-diff` / `-FailOnDiff`, `--refresh-base` / `-RefreshBase`, and `--out` / `-Out <path>`.

### Intentional Cross-Renderer Differences

- **Typography stack:** Avalonia visual tests bundle `Inter` (`WithInterFont()`) for deterministic cross-OS rasterization, while Blazor inherits the browser's `Segoe UI` / `system-ui` stack.
- **`Text.variant = "caption"`:** Renders upright in muted foreground (`color.fg.muted`) across both renderers.
- **Emoji fonts:** `Blazejewicz.A2Ui.Avalonia` does not bundle emoji fonts; hosts requiring color emoji rendering supply their own system or bundled emoji font family.
- **Upstream `@checks` & Markdown image stripping:** Scenarios containing `@checks` and `markdown-strips-links-and-images` are tagged `upstreamCompatible: false` (pinned `a2ui-project/composer` at `00a78e4` does not yet evaluate `@checks` and renders Markdown `![img](...)` URLs as live `<img>` requests rather than stripping them); both remain 100% enforced by Suite 2 (`Blazor ⇔ Avalonia`).

---

## 2. Blazor Theming

`Blazejewicz.A2Ui.Blazor` enforces strict CSP (`style-src 'self'` without `'unsafe-inline'`): zero `MarkupString`, zero inline `style` attributes, and zero `.razor.css` component isolation files. All styling is driven through opt-in stylesheets and `--a2ui-*` CSS custom properties.

### Cascade Layer Ordering

Both `a2ui-default.css` (which imports `a2ui-tokens.css`) and `a2ui-composer.css` declare the sibling sublayer order under the top-level `a2ui` layer:

```css
@layer a2ui.base, a2ui.composer;
```

Because `a2ui.composer` is declared after `a2ui.base`, Composer overrides always beat Fluent 2 defaults regardless of selector specificity, and both sit below unlayered host application CSS.

Keep three cascade edge cases in mind:

1. **Do not pre-declare `@layer a2ui.composer, a2ui.base;`** before loading the library stylesheets — CSS locks layer order on first declaration, which would invert the overlay so `a2ui.base` overrides `a2ui.composer`.
2. **Avoid putting rules directly inside the parent `@layer a2ui { ... }` block** — in CSS Cascade Layers, rules placed directly in a parent layer override nested sublayers (`a2ui.base` and `a2ui.composer`).
3. **Unlayered `:root` overrides mode-aware dark tokens** unless you also scope your override for dark mode (for example with `:root[data-a2ui-theme="dark"]` or `@media (prefers-color-scheme: dark)`), because unlayered rules always outrank layered dark-mode blocks.

### Workflow (a): Override Individual `--a2ui-*` Tokens

Load the default stylesheet in your host document, then override only the tokens you need in unlayered host CSS — no `!important` or selector escalation required:

```html
<link rel="stylesheet" href="_content/Blazejewicz.A2Ui.Blazor/css/a2ui-default.css" />
<link rel="stylesheet" href="app.css" />
```

```css
/* app.css (unlayered) */
:root {
  --a2ui-color-brand-bg: #1e40af;
  --a2ui-color-brand-bg-hover: #1e3a8a;
  --a2ui-color-brand-text: #1e40af;
  --a2ui-radius-card: 12px;
}

/* Scope dark-mode overrides so unlayered :root does not lock the light value */
:root[data-a2ui-theme="dark"],
:root[data-theme="dark"],
:root.dark-theme,
:root.a2ui-dark {
  --a2ui-color-brand-bg: #3b82f6;
  --a2ui-color-brand-text: #93c5fd;
}

@media (prefers-color-scheme: dark) {
  :root:not([data-a2ui-theme="light"]):not([data-theme="light"]):not(.a2ui-light) {
    --a2ui-color-brand-bg: #3b82f6;
    --a2ui-color-brand-text: #93c5fd;
  }
}
```

### Workflow (b): Switch Between Fluent 2 and Composer Parity

Load `a2ui-composer.css` immediately after `a2ui-default.css` to apply the A2UI Composer overlay (`@layer a2ui.composer`):

```html
<link rel="stylesheet" href="_content/Blazejewicz.A2Ui.Blazor/css/a2ui-default.css" />
<link rel="stylesheet" href="_content/Blazejewicz.A2Ui.Blazor/css/a2ui-composer.css" />
```

To switch back to Fluent 2 defaults, remove or disable the `a2ui-composer.css` stylesheet link. Because `a2ui-composer.css` contains only the overridden tokens and uses the same light/dark selectors inside `@layer a2ui.composer`, no markup changes are needed.

### Workflow (c): Replace Styling Completely

Omit both `a2ui-default.css` and `a2ui-composer.css` and write your own stylesheet against the stable `.a2ui-*` class hooks emitted by the Blazor components:

- Layout and containers: `.a2ui-surface`, `.a2ui-node`, `.a2ui-flex-item`, `.a2ui-row`, `.a2ui-column`, `.a2ui-card`, `.a2ui-list`, `.a2ui-list-item`, `.a2ui-divider`, `.a2ui-unknown`
- Typography and feedback: `.a2ui-text`, `.a2ui-icon`, `.a2ui-validation-error`, `.a2ui-media-blocked`
- Controls and inputs: `.a2ui-button`, `.a2ui-button-wrapper`, `.a2ui-field`, `.a2ui-textfield`, `.a2ui-input`, `.a2ui-textarea`, `.a2ui-checkbox`, `.a2ui-checkbox-wrapper`, `.a2ui-choice-picker`, `.a2ui-choice-option`, `.a2ui-choice-picker-chip-list`, `.a2ui-choice-picker-filter`, `.a2ui-chip`, `.a2ui-datetime-pair`, `.a2ui-slider-header`, `.a2ui-slider-value`, `.a2ui-slider`
- Navigation and overlays: `.a2ui-tabs`, `.a2ui-tablist`, `.a2ui-tab`, `.a2ui-tabpanel`, `dialog.a2ui-modal`, `.a2ui-modal-close`
- Media: `.a2ui-image`, `.a2ui-audio-player`, `.a2ui-audio-description`, `.a2ui-video`

### Custom `Button.variant` Passthrough (Breaking `0.8.0` Removal of `danger`)

As of `0.8.0`, the non-standard `danger` button variant and its three unused tokens (`color.danger.bg`, `color.danger.bg-hover`, `color.danger.fg`) have been removed from the base theme and both renderers. Validation callout tokens (`color.danger.surface`, `color.danger.text`, `color.danger.border`) remain unchanged for error callouts and `.invalid` input borders.

Both renderers pass any safe ASCII identifier `Button.variant` matching `^[A-Za-z][A-Za-z0-9_-]*$` through as a styling hook with zero C# changes:

- **Blazor:** Emits `typed.Variant` into `data-variant="<variant>"` on `.a2ui-button` (HTML attribute-encoded); style `.a2ui-button[data-variant="secondary"]` in unlayered host CSS (child `.a2ui-text` inherits `color` and `font-weight`).
- **Avalonia:** Adds the matching class on `Button` when it satisfies `^[A-Za-z][A-Za-z0-9_-]*$`; style `a2ui|A2UiSurface Button.secondary` (and `/template/ ContentPresenter#PART_ContentPresenter`). **Note:** When defining a custom Avalonia button variant with a dark background, also style `a2ui|A2UiSurface Button.secondary TextBlock.Body` so the foreground overrides the default `TextBlock.Body` brush.

### Light and Dark Theme Hooks

Both `a2ui-tokens.css` and `a2ui-composer.css` recognize the following root-level hooks:

| Mode | Selectors |
|------|-----------|
| Light | `:root`, `:root[data-a2ui-theme="light"]`, `:root[data-theme="light"]`, `:root.a2ui-light` |
| Dark (explicit) | `:root[data-a2ui-theme="dark"]`, `:root[data-theme="dark"]`, `:root.dark-theme`, `:root.a2ui-dark` |
| Dark (OS preference) | `@media (prefers-color-scheme: dark)` guarded by `:root:not([data-a2ui-theme="light"]):not([data-theme="light"]):not(.a2ui-light)` |

Precedence behavior:

1. An explicit light hook (`data-a2ui-theme="light"`, `data-theme="light"`, or `.a2ui-light`) disables the OS dark-mode media rule so the surface stays light even when the OS prefers dark.
2. An explicit dark hook (`data-a2ui-theme="dark"`, `data-theme="dark"`, `.dark-theme`, or `.a2ui-dark`) forces dark tokens regardless of OS preference.
3. With no explicit hook, the surface follows `prefers-color-scheme` and defaults to light.

---

## 3. Avalonia Theming

`Blazejewicz.A2Ui.Avalonia` ships with zero `Avalonia.Themes.*` package dependencies. All built-in tokens live in compiled, trim-safe, NativeAOT-safe `ResourceDictionary` types:

- `Blazejewicz.A2Ui.Avalonia.Themes.A2UiTokens` — merged inside `A2UiDefaultStyles` (`Themes/A2UiDefaultStyles.axaml`).
- `Blazejewicz.A2Ui.Avalonia.Themes.A2UiComposerTokens` — merged inside `A2UiComposerStyles` (`Themes/A2UiComposerStyles.axaml`).

Host applications that use Avalonia Fluent controls declare `Avalonia.Themes.Fluent` (`<FluentTheme />`) or `Avalonia.Themes.Fluent2` (`<Fluent2Theme />`) directly. `Blazejewicz.A2Ui.Avalonia` (`12.2.2` baseline) renders all 18 Basic Catalog `v1` controls cleanly under both themes and under custom host themes in `Light` and `Dark` variants.

### Logical-Tree Resource Precedence and Workflow (a): Override Tokens

Avalonia resolves `{DynamicResource}` lookups upward through the logical tree, checking control-level resources before styles attached to the control, and checking `Application.Resources` / `Application.Styles` above that.

- **Per-surface overrides** — set entries on `surface.Resources` (no library or DI changes needed; `A2UiDefaultStyles` is resolved via `{DynamicResource}` so overrides take effect immediately on that `A2UiSurface`):

```xml
<a2ui:A2UiSurface>
  <a2ui:A2UiSurface.Resources>
    <SolidColorBrush x:Key="A2UiColorBrandBgBrush" Color="#1E40AF" />
    <CornerRadius x:Key="A2UiRadiusCard">12</CornerRadius>
  </a2ui:A2UiSurface.Resources>
</a2ui:A2UiSurface>
```

- **App-wide overrides** — because `A2UiSurface` attaches its own `A2UiDefaultStyles` at index `0` by default (which sits closer to the surface than `Application.Resources` and `Application.Styles`), **first set `options.UseDefaultStyles = false;`** so neither application-level approach is shadowed:

```csharp
services.AddA2UiAvalonia(options =>
{
    options.UseDefaultStyles = false;
});
```

Then choose either option:

  1. **`Application.Resources` (searched before `Application.Styles`)** — register `<themes:A2UiDefaultStyles />` once in `Application.Styles` and place your overrides in `Application.Resources` (with `ThemeDictionaries` for light/dark color brushes):

```xml
<Application xmlns="https://github.com/avaloniaui"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:themes="using:Blazejewicz.A2Ui.Avalonia.Themes">
  <Application.Resources>
    <ResourceDictionary>
      <ResourceDictionary.ThemeDictionaries>
        <ResourceDictionary x:Key="Light">
          <SolidColorBrush x:Key="A2UiColorBrandBgBrush" Color="#1E40AF" />
        </ResourceDictionary>
        <ResourceDictionary x:Key="Dark">
          <SolidColorBrush x:Key="A2UiColorBrandBgBrush" Color="#3B82F6" />
        </ResourceDictionary>
      </ResourceDictionary.ThemeDictionaries>
      <CornerRadius x:Key="A2UiRadiusCard">12</CornerRadius>
    </ResourceDictionary>
  </Application.Resources>
  <Application.Styles>
    <themes:A2UiDefaultStyles />
  </Application.Styles>
</Application>
```

  2. **`Application.Styles` (reverse / last-added-wins order)** — register `<themes:A2UiDefaultStyles />` first and append an override style dictionary after it in `Application.Styles` (matching the pattern used by `A2UiComposerStyles`).

### Workflow (b): Switch to Composer Parity

Enable `A2UiAvaloniaOptions.UseComposerTheme`:

```csharp
services.AddA2UiAvalonia(options =>
{
    options.UseComposerTheme = true;
});
```

`UseComposerTheme` is orthogonal to `UseDefaultStyles`:

- When `UseDefaultStyles` is `true` (default), `A2UiSurface` keeps its DI-managed `A2UiDefaultStyles` instance at index `0` in `Styles` so `A2UiComposerStyles` and consumer overrides always sit above it.
- When `UseDefaultStyles` is `false`, `A2UiSurface` removes only its own DI-managed `A2UiDefaultStyles` instance and never removes any `A2UiDefaultStyles` instance added manually by the host application.
- For manual XAML registration without DI, add `<themes:A2UiComposerStyles />` after `<themes:A2UiDefaultStyles />`.

### Workflow (c): Full Theme Replacement

Set `A2UiAvaloniaOptions.UseDefaultStyles = false` and do not register `<themes:A2UiDefaultStyles />`. All built-in controls remain rendered with their logical classes (`TextBlock.Heading1`–`Heading5`, `TextBlock.Body`, `TextBlock.Caption`, `TextBlock.FieldLabel`, `TextBlock.SliderValue`, `Border.Card`, `Border.MediaCard`, `Border.InlineCode`, `Border.ModalCard`, `Border.ValidationError`, `Border.ValidationWarning`, `Border.ValidationInfo`, `Button.accent`, `Button.borderless`, `Button.ModalClose`, `ToggleButton.chip`, `Grid.A2UiWeightedRow`, `Grid.A2UiWeightedColumn`, `Grid.DateTimeComposite`, `StackPanel.ChoiceOptions`, `StackPanel.ChoicePickerBody`, `StackPanel.MarkdownDocument`, `TextBlock.ValidationError`, `TextBlock.ValidationWarning`, `TextBlock.ValidationInfo`) so you can supply a complete custom stylesheet.

Built-in native control styles (`Button`, `TextBox`, `CheckBox`, `RadioButton`, `Slider`, `TabControl`/`TabItem`, `ListBoxItem`, `ComboBox`, `CalendarDatePicker`, `TimePicker`) are scoped strictly under `a2ui|A2UiSurface` so host controls outside the surface are never mutated under either `FluentTheme` or `Fluent2Theme`.

### Avalonia Token Parity Notes

All 13 cross-renderer spacing, sizing, corner-radius, and validation callout tokens (`A2UiControlDividerSpacing`, `A2UiSpaceXs`, `A2UiSpaceS`, `A2UiSpaceM`, `A2UiSpaceL`, `A2UiRadiusControl`, `A2UiControlMinHeight`, `A2UiColorDangerSurfaceBrush`, `A2UiColorDangerBorderBrush`, `A2UiColorWarningSurfaceBrush`, `A2UiColorWarningBorderBrush`, `A2UiColorInfoSurfaceBrush`, `A2UiColorInfoBorderBrush`) are wired in `A2UiDefaultStyles.axaml`, `A2UiComposerStyles.axaml`, and the catalog entries:

- The first failing validation check wraps its `TextBlock.Validation*` inside a `Border.ValidationError`, `Border.ValidationWarning`, or `Border.ValidationInfo` callout styled with the matching surface/border brushes and `A2UiRadiusControl`.
- Internal attached-property helper `A2UiSpacing` (`UniformPadding`, `TopPadding`, `VerticalMargin`, `HorizontalMargin`) applies `x:Double` spacing resources as `Thickness` values at `BindingPriority.Style` (storing/disposing the style handle so consumer `LocalValue` assignments are never cleared).
- Unitless `font.lineHeight.heading` and `font.lineHeight.body` are intentionally omitted from Avalonia XAML emission (CSS-only) because Avalonia `TextBlock.LineHeight` expects device-independent pixels rather than unitless multipliers.

### Light and Dark Switching

Both `A2UiTokens` and `A2UiComposerTokens` declare `ResourceDictionary.ThemeDictionaries` with `x:Key="Light"` and `x:Key="Dark"`. Switch modes by setting Avalonia's `RequestedThemeVariant` on `Application`, `Window`, or an individual `A2UiSurface`:

```csharp
using Avalonia.Styling;

Application.Current!.RequestedThemeVariant = ThemeVariant.Dark;
// or ThemeVariant.Light / ThemeVariant.Default (follow OS)
```

### Monospace Font Override

Markdown inline code spans resolve their font in the following order:

1. `A2UiAvaloniaOptions.MonospaceFontFamily` (when non-`null`)
2. The `A2UiFontFamilyMono` theme resource
3. `A2UiAvaloniaOptions.DefaultMonospaceFontFamily` (`Consolas, Menlo, monospace`)

On Browser/WASM or headless Linux environments without system monospace fonts, set `MonospaceFontFamily` to a bundled font resource:

```csharp
services.AddA2UiAvalonia(options =>
{
    options.MonospaceFontFamily = new FontFamily("avares://MyApp/Assets/Fonts#JetBrains Mono");
});
```

---

## 4. Composer Host Theme Presets (`?preset=`) and Custom Theme Swapping

Both standalone WASM Composer preview hosts (`samples/A2Ui.Blazor.Composer.Host` and `samples/A2Ui.Avalonia.Composer.Host`) support the `?preset=fluent2|composer` query parameter, orthogonal to Composer's `SET_THEME` (`light`/`dark`) toggle and preserving `?origin=...` bridge origin resolution.

| Query Parameter | Resolved Preset | Blazor Styling | Avalonia Styling |
|-----------------|-----------------|----------------|------------------|
| *(omitted)*, `?preset=fluent2`, or unrecognized | `fluent2` *(default)* | `a2ui-default.css` (`@layer a2ui.base`) only; `data-a2ui-preset="fluent2"` (`a2ui-composer.css` is not downloaded) | `A2UiDefaultStyles` only (`UseComposerTheme = false`); `data-a2ui-preset="fluent2"` |
| `?preset=composer` *(case-insensitive)* | `composer` | `a2ui-default.css` + `a2ui-composer.css` (`@layer a2ui.composer`); `data-a2ui-preset="composer"` | `A2UiDefaultStyles` + `A2UiComposerStyles` (`UseComposerTheme = true`); `data-a2ui-preset="composer"` |

- Query matching reads the first exact-case `preset` key (matching `URLSearchParams.get("preset")` and `ComposerThemePresetParser.ParseFromUri`), compares values case-insensitively, and safely falls back to `fluent2` for missing, empty, or unrecognized values.
- In Blazor, `samples/A2Ui.Blazor.Composer.Host/wwwroot/js/preset-init.js` runs as an external CSP-safe ES module (zero inline `<script>`), setting `<html data-a2ui-preset="...">` and inserting `_content/Blazejewicz.A2Ui.Blazor/css/a2ui-composer.css` immediately before `css/host.css` only when `preset === "composer"`.
- In Avalonia, `samples/A2Ui.Avalonia.Composer.Host/Program.cs` parses `args[0]` via `ComposerThemePresetParser.ParseFromUri` to assign `A2UiAvaloniaOptions.UseComposerTheme`, while `wwwroot/main.js` mirrors `data-a2ui-preset` on `<html>`.

### Swapping in a Custom Consumer Theme Inside Composer Previews

- **Blazor Composer Host:** Load your unlayered stylesheet after `a2ui-default.css` (and after `a2ui-composer-host.css`) to override `--a2ui-*` custom properties without `!important` — scoping dark-mode tokens under `:root[data-a2ui-theme="dark"]` so unlayered `:root` rules do not lock light values during `SET_THEME`. To replace defaults completely, omit `a2ui-default.css` and target the `.a2ui-*` class hooks under strict CSP (`style-src 'self'`, zero inline `style="..."`).
- **Avalonia Composer Host:** Set `avaloniaOptions.UseDefaultStyles = false;` in `AddA2UiComposerAvalonia(..., configureAvalonia: ...)` and register your custom `ResourceDictionary` (with `Light` and `Dark` `ThemeDictionaries`) in `Application.Resources` or `Application.Styles` (see Section 3 above for logical-tree precedence).

For `.nvmrc`, Chrome 142+ Local Network Access prompts, and Layer 4 verification against `a2ui-project/composer`, see [`docs/composer-dx.md`](composer-dx.md).

---

## 5. Complete 71-Token Reference

### Color Tokens (32, Mode-Aware `SolidColorBrush`)

All color tokens emit `<SolidColorBrush x:Key="..." Color="..." />` inside the `Light` and `Dark` theme dictionaries in Avalonia and custom properties in Blazor CSS. Opaque hex values emit `#rrggbb` in CSS and `#RRGGBB` in XAML; translucent values emit `rgb(r g b / a)` (or `transparent` for `#00000000`) in CSS and `#AARRGGBB` (or `Transparent` for `#00000000`) in XAML.

| DTCG Path | Fluent 2 Light / Dark | Composer Light / Dark *(override)* | Blazor CSS Custom Property | Avalonia Resource Key |
|-----------|----------------------|-------------------------------------|---------------------------|-----------------------|
| `color.bg.canvas` | `#f5f5f5` / `#1f1f1f` | `#ffffff` / `#1c1e22` | `--a2ui-color-bg-canvas` | `A2UiColorBgCanvasBrush` |
| `color.bg.surface` | `#ffffff` / `#292929` | `#ffffff` / `#1c1e22` | `--a2ui-color-bg-surface` | `A2UiColorBgSurfaceBrush` |
| `color.bg.surface-nested` | `#f0f0f0` / `#333333` | `#f6f7f9` / `#25282e` | `--a2ui-color-bg-surface-nested` | `A2UiColorBgSurfaceNestedBrush` |
| `color.bg.subtle` | `#ebebeb` / `#383838` | `#f1f3f5` / `#2a2d34` | `--a2ui-color-bg-subtle` | `A2UiColorBgSubtleBrush` |
| `color.bg.subtle-hover` | `#e0e0e0` / `#424242` | `#e4e7eb` / `#353942` | `--a2ui-color-bg-subtle-hover` | `A2UiColorBgSubtleHoverBrush` |
| `color.bg.input` | `#ffffff` / `#1b1b1b` | `#fafafa` / `#151619` | `--a2ui-color-bg-input` | `A2UiColorBgInputBrush` |
| `color.fg.default` | `#242424` / `#ffffff` | `#202124` / `#eef0f3` | `--a2ui-color-fg-default` | `A2UiColorFgDefaultBrush` |
| `color.fg.secondary` | `#424242` / `#d6d6d6` | `#202124` / `#eef0f3` | `--a2ui-color-fg-secondary` | `A2UiColorFgSecondaryBrush` |
| `color.fg.muted` | `#5c5c5c` / `#adadad` | `#5f6368` / `#b9bec8` | `--a2ui-color-fg-muted` | `A2UiColorFgMutedBrush` |
| `color.fg.input` | `#242424` / `#ffffff` | `#202124` / `#eef0f3` | `--a2ui-color-fg-input` | `A2UiColorFgInputBrush` |
| `color.stroke.default` | `#d1d1d1` / `#525252` | `#e4e4e7` / `#35383f` | `--a2ui-color-stroke-default` | `A2UiColorStrokeDefaultBrush` |
| `color.stroke.card` | `#e0e0e0` / `#474747` | `#00000000` / `#00000000` | `--a2ui-color-stroke-card` | `A2UiColorStrokeCardBrush` |
| `color.stroke.card-nested` | `#c7c7c7` / `#5c5c5c` | `#e4e4e7` / `#35383f` | `--a2ui-color-stroke-card-nested` | `A2UiColorStrokeCardNestedBrush` |
| `color.stroke.input` | `#707070` / `#8a8a8a` | `#858b96` / `#767f90` | `--a2ui-color-stroke-input` | `A2UiColorStrokeInputBrush` |
| `color.stroke.focus` | `#0f6cbd` / `#62abf5` | `#3f51b5` / `#a9b8ff` | `--a2ui-color-stroke-focus` | `A2UiColorStrokeFocusBrush` |
| `color.brand.bg` | `#0f6cbd` / `#115ea3` | `#3f51b5` / `#3f51b5` | `--a2ui-color-brand-bg` | `A2UiColorBrandBgBrush` |
| `color.brand.bg-hover` | `#115ea3` / `#0f6cbd` | `#35459a` / `#4c5fd5` | `--a2ui-color-brand-bg-hover` | `A2UiColorBrandBgHoverBrush` |
| `color.brand.fg` | `#ffffff` / `#ffffff` | `#ffffff` / `#ffffff` | `--a2ui-color-brand-fg` | `A2UiColorBrandFgBrush` |
| `color.brand.text` | `#0f6cbd` / `#62abf5` | `#3f51b5` / `#a9b8ff` | `--a2ui-color-brand-text` | `A2UiColorBrandTextBrush` |
| `color.brand.text-hover` | `#115ea3` / `#77b7f7` | `#35459a` / `#c5d0ff` | `--a2ui-color-brand-text-hover` | `A2UiColorBrandTextHoverBrush` |
| `color.danger.surface` | `#fdf3f4` / `#3b161a` | *(inherit)* | `--a2ui-color-danger-surface` | `A2UiColorDangerSurfaceBrush` |
| `color.danger.text` | `#9e0b18` / `#f6b8bc` | *(inherit)* | `--a2ui-color-danger-text` | `A2UiColorDangerTextBrush` |
| `color.danger.border` | `#c50f1f` / `#f28b82` | `#d32f2f` / `#f28b82` | `--a2ui-color-danger-border` | `A2UiColorDangerBorderBrush` |
| `color.warning.surface` | `#fff9f0` / `#332409` | *(inherit)* | `--a2ui-color-warning-surface` | `A2UiColorWarningSurfaceBrush` |
| `color.warning.text` | `#6b3e00` / `#fce19c` | *(inherit)* | `--a2ui-color-warning-text` | `A2UiColorWarningTextBrush` |
| `color.warning.border` | `#9a5b00` / `#fcd34d` | *(inherit)* | `--a2ui-color-warning-border` | `A2UiColorWarningBorderBrush` |
| `color.info.surface` | `#eff6fc` / `#132a42` | *(inherit)* | `--a2ui-color-info-surface` | `A2UiColorInfoSurfaceBrush` |
| `color.info.text` | `#0c5394` / `#b4d6fa` | *(inherit)* | `--a2ui-color-info-text` | `A2UiColorInfoTextBrush` |
| `color.info.border` | `#0f6cbd` / `#62abf5` | *(inherit)* | `--a2ui-color-info-border` | `A2UiColorInfoBorderBrush` |
| `color.overlay.backdrop` | `#00000066` / `#000000b3` | *(inherit)* | `--a2ui-color-overlay-backdrop` | `A2UiColorOverlayBackdropBrush` |
| `color.shadow.card` | `#0000001f` / `#00000059` | `#00000000` / `#00000000` | `--a2ui-color-shadow-card` | `A2UiColorShadowCardBrush` |
| `color.shadow.modal` | `#00000033` / `#00000080` | *(inherit)* | `--a2ui-color-shadow-modal` | `A2UiColorShadowModalBrush` |

### Structural, Spacing, Radius, and Typography Tokens (39, Mode-Invariant)

Avalonia XAML resource types emitted by `tools/A2Ui.TokenGen` (67 keys total; unitless `font.lineHeight.*` are CSS-only and omitted from XAML): `CornerRadius` for `A2UiRadius*`; `Thickness` for `A2UiStrokeWidth*`, `A2UiControlCardPadding`, `A2UiControlModalPadding`, and composite `A2UiControlButtonPadding` / `A2UiControlInputPadding` (from `padding-x,padding-y`); `x:Double` for `A2UiSpace*`, `A2UiFontSize*`, `A2UiControlDividerSpacing`, `A2UiControlMinHeight`, and `A2UiFocusOffset`; `FontFamily` for `A2UiFontFamily*`; `FontWeight` for `A2UiFontWeight*`.

| DTCG Path | `$type` | Fluent 2 Value | Composer Override | Blazor CSS Property | Avalonia Resource Key |
|-----------|---------|----------------|-------------------|---------------------|-----------------------|
| `space.xs` | `dimension` | `4px` | — | `--a2ui-space-xs` | `A2UiSpaceXs` (`x:Double`) |
| `space.s` | `dimension` | `8px` | — | `--a2ui-space-s` | `A2UiSpaceS` (`x:Double`) |
| `space.m` | `dimension` | `12px` | `16px` | `--a2ui-space-m` | `A2UiSpaceM` (`x:Double`) |
| `space.l` | `dimension` | `16px` | — | `--a2ui-space-l` | `A2UiSpaceL` (`x:Double`) |
| `space.xl` | `dimension` | `24px` | — | `--a2ui-space-xl` | `A2UiSpaceXl` (`x:Double`) |
| `radius.control` | `dimension` | `4px` | `10px` | `--a2ui-radius-control` | `A2UiRadiusControl` (`CornerRadius`) |
| `radius.card` | `dimension` | `8px` | `24px` | `--a2ui-radius-card` | `A2UiRadiusCard` (`CornerRadius`) |
| `radius.button` | `dimension` | `4px` | `24px` | `--a2ui-radius-button` | `A2UiRadiusButton` (`CornerRadius`) |
| `radius.input` | `dimension` | `4px` | `10px` | `--a2ui-radius-input` | `A2UiRadiusInput` (`CornerRadius`) |
| `radius.modal` | `dimension` | `8px` | `24px` | `--a2ui-radius-modal` | `A2UiRadiusModal` (`CornerRadius`) |
| `radius.pill` | `dimension` | `999px` | — | `--a2ui-radius-pill` | `A2UiRadiusPill` (`CornerRadius`) |
| `stroke.width` | `dimension` | `1px` | — | `--a2ui-stroke-width` | `A2UiStrokeWidth` (`Thickness`) |
| `stroke.width-card` | `dimension` | `1px` | `0px` | `--a2ui-stroke-width-card` | `A2UiStrokeWidthCard` (`Thickness`) |
| `stroke.width-card-nested` | `dimension` | `1px` | `1px` | `--a2ui-stroke-width-card-nested` | `A2UiStrokeWidthCardNested` (`Thickness`) |
| `stroke.width-focus` | `dimension` | `2px` | — | `--a2ui-stroke-width-focus` | `A2UiStrokeWidthFocus` (`Thickness`) |
| `font.family.base` | `fontFamily` | `["Segoe UI Variable", "Segoe UI", "system-ui", "-apple-system", "Roboto", "Helvetica Neue", "Arial", "sans-serif"]` | — | `--a2ui-font-family-base` | `A2UiFontFamilyBase` (`FontFamily`) |
| `font.family.mono` | `fontFamily` | `["ui-monospace", "SFMono-Regular", "Menlo", "Monaco", "Consolas", "Liberation Mono", "Courier New", "monospace"]` | — | `--a2ui-font-family-mono` | `A2UiFontFamilyMono` (`FontFamily`) |
| `font.size.xs` | `dimension` | `12px` | `13px` | `--a2ui-font-size-xs` | `A2UiFontSizeXs` (`x:Double`) |
| `font.size.s` | `dimension` | `14px` | `14px` | `--a2ui-font-size-s` | `A2UiFontSizeS` (`x:Double`) |
| `font.size.m` | `dimension` | `16px` | `16px` | `--a2ui-font-size-m` | `A2UiFontSizeM` (`x:Double`) |
| `font.size.l` | `dimension` | `20px` | `20px` | `--a2ui-font-size-l` | `A2UiFontSizeL` (`x:Double`) |
| `font.size.xl` | `dimension` | `24px` | `28px` | `--a2ui-font-size-xl` | `A2UiFontSizeXl` (`x:Double`) |
| `font.size.2xl` | `dimension` | `28px` | `32px` | `--a2ui-font-size-2xl` | `A2UiFontSize2Xl` (`x:Double`) |
| `font.weight.regular` | `fontWeight` | `400` | — | `--a2ui-font-weight-regular` | `A2UiFontWeightRegular` (`FontWeight`) |
| `font.weight.medium` | `fontWeight` | `500` | — | `--a2ui-font-weight-medium` | `A2UiFontWeightMedium` (`FontWeight`) |
| `font.weight.semibold` | `fontWeight` | `600` | — | `--a2ui-font-weight-semibold` | `A2UiFontWeightSemibold` (`FontWeight`) |
| `font.weight.bold` | `fontWeight` | `700` | — | `--a2ui-font-weight-bold` | `A2UiFontWeightBold` (`FontWeight`) |
| `font.weight.button` | `fontWeight` | `{font.weight.semibold}` | `{font.weight.medium}` | `--a2ui-font-weight-button` | `A2UiFontWeightButton` (`FontWeight`) |
| `font.lineHeight.heading` | `number` | `1.25` | `1.25` | `--a2ui-font-line-height-heading` | *(CSS-only; omitted from Avalonia XAML)* |
| `font.lineHeight.body` | `number` | `1.5` | `1.5` | `--a2ui-font-line-height-body` | *(CSS-only; omitted from Avalonia XAML)* |
| `control.card.padding` | `dimension` | `16px` | `24px` | `--a2ui-control-card-padding` | `A2UiControlCardPadding` (`Thickness`) |
| `control.button.padding-x` | `dimension` | `16px` | `18px` | `--a2ui-control-button-padding-x` | *(composed into `A2UiControlButtonPadding` `Thickness`)* |
| `control.button.padding-y` | `dimension` | `8px` | `10px` | `--a2ui-control-button-padding-y` | *(composed into `A2UiControlButtonPadding` `Thickness`)* |
| `control.input.padding-x` | `dimension` | `10px` | — | `--a2ui-control-input-padding-x` | *(composed into `A2UiControlInputPadding` `Thickness`)* |
| `control.input.padding-y` | `dimension` | `8px` | — | `--a2ui-control-input-padding-y` | *(composed into `A2UiControlInputPadding` `Thickness`)* |
| `control.modal.padding` | `dimension` | `24px` | `24px` | `--a2ui-control-modal-padding` | `A2UiControlModalPadding` (`Thickness`) |
| `control.divider.spacing` | `dimension` | `12px` | `0px` | `--a2ui-control-divider-spacing` | `A2UiControlDividerSpacing` (`x:Double`) |
| `control.min-height` | `dimension` | `32px` | — | `--a2ui-control-min-height` | `A2UiControlMinHeight` (`x:Double`) |
| `focus.offset` | `dimension` | `2px` | — | `--a2ui-focus-offset` | `A2UiFocusOffset` (`x:Double`) |
