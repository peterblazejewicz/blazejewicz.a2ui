# Contract: Component Highlighting (`HIGHLIGHT_COMPONENT`) and Theme Presets (`?preset=`)

**Feature**: `003-composer-gallery-and-highlight-dx` | **Date**: 2026-12-27 | **Packages**: `Blazejewicz.A2Ui.Composer*` & WASM Hosts

## 1. `SupportsHighlight` DI Registration Defaults

| Registration Extension | Default `A2UiComposerOptions.SupportsHighlight` | Caller Opt-Out |
|---|---|---|
| `AddA2UiComposer(...)` | `false` *(unchanged)* | Caller may set `true` |
| `AddA2UiComposerBlazor(...)` | `true` *(applied before caller `configure`)* | Caller may set `false` |
| `AddA2UiComposerAvalonia(...)` | `true` *(applied before caller `configure`)* | Caller may set `false` |

- `ComposerBridgeSession.StartAsync` continues to emit `supportsHighlight: true` on `RENDERER_READY` only when `options.SupportsHighlight` is `true`, omitting it otherwise.

## 2. Blazor `A2UiComposerHost` Highlight Contract

- **Files**: `src/A2Ui.Composer.Blazor/Components/A2UiComposerHost.razor`, `A2UiComposerHost.razor.cs`, `wwwroot/js/a2ui-composer-blazor.js`, `[NEW] wwwroot/css/a2ui-composer-host.css`, `samples/A2Ui.Blazor.Composer.Host/wwwroot/index.html`.
- **State subscription**: Subscribes to `Session.HighlightRequested`; clears active highlight when `SurfacesChanged` removes the targeted surface or on `DisposeAsync`.
- **Host attributes (for bUnit & DOM inspection)**: Root `.a2ui-composer-host` emits:
  - `data-a2ui-highlight-surface` (active `surfaceId` or omitted when cleared)
  - `data-a2ui-highlight-component` (active `componentId` or omitted when cleared)
  - `data-a2ui-highlight-label` (optional `label` or omitted when absent/cleared)
- **JS interop (`a2ui-composer-blazor.js`)**: Exports `[NEW] setHighlight(hostElement, surfaceId, componentId, label)`.
  - Invoked lazily from `OnAfterRenderAsync` *only* when highlight state changes (so non-highlight bUnit tests without JS module mocks continue to pass).
  - Locates target node via exact attribute equality (`getAttribute("data-a2ui-surface-id") === surfaceId`, `getAttribute("data-a2ui-id") === componentId`); never builds CSS selectors from untrusted strings.
  - Clears all previous `[data-a2ui-highlighted]` markers before applying the new target.
  - Sets `data-a2ui-highlighted="true"` and optional `data-a2ui-highlight-label` on the matched element only; unknown targets leave nothing highlighted.
- **Styling (`a2ui-composer-host.css`)**:
  - Uses `outline` + `outline-offset` (zero layout shift) and `::after { content: attr(data-a2ui-highlight-label); position: absolute; ... }` (`pointer-events: none`, ellipsis truncation).
  - Zero `MarkupString`, zero inline `style="..."`, zero inline `<script>`, zero child DOM mutation inside Blazor's `RenderTree`.

## 3. Avalonia `A2UiComposerHost` Highlight Contract

- **Files**: `src/A2Ui.Composer.Avalonia/Controls/A2UiComposerHost.cs`.
- **Public inspection property**: `[NEW] public ComposerHighlightEventArgs? ActiveHighlight { get; private set; }` (returns `null` when cleared).
- **Layout preservation**: `this.Content` remains `this._surfacePanel` (`StackPanel`); no wrapper `Grid`/`Canvas` added.
- **Target resolution**: Within `this._surfaces[surfaceId]`, searches visual descendants (and logical descendants fallback) for `AutomationProperties.GetAutomationId(control) == componentId` (matches `A2UiRenderer.ApplyAutomationId`).
- **Adorner visual**: Attaches a non-hit-testable (`IsHitTestVisible = false`) container via `AdornerLayer.SetAdorner(target, adorner)` and `AdornerLayer.SetIsClipEnabled(adorner, false)` containing a `2px` `Border` (`{DynamicResource A2UiColorStrokeFocusBrush}` fallback `#0F6CBD`) and optional plain-text `TextBlock` badge (`TextTrimming.CharacterEllipsis`, `MaxWidth = 240`).
- **Cleanup**: Calls `AdornerLayer.SetAdorner(previous, null)` on target switch, explicit clear (`null`/empty/missing IDs), unknown target, surface removal/replacement in `SyncSurfaces`, and `Dispose()`.

## 4. Theme Preset Switching (`?preset=fluent2|composer`)

```csharp
namespace Blazejewicz.A2Ui.Composer;

public enum ComposerThemePreset
{
    Fluent2 = 0,
    Composer = 1,
}

public static class ComposerThemePresetParser
{
    public static ComposerThemePreset ParseFromUri(string? uri);
    public static ComposerThemePreset ParsePresetValue(string? value);
}
```

- Missing, empty, or unrecognized values return `ComposerThemePreset.Fluent2`.
- `"composer"` (case-insensitive) returns `ComposerThemePreset.Composer`.
- Unrelated query parameters (including `?origin=...`) are ignored and preserved verbatim.
- **Blazor WASM host**:
  - `samples/A2Ui.Blazor.Composer.Host/wwwroot/index.html` removes static `a2ui-composer.css` link and loads `[NEW] <script type="module" src="js/preset-init.js"></script>` (plus `a2ui-composer-host.css`).
  - `preset-init.js` sets `<html data-a2ui-preset="fluent2|composer">` and dynamically inserts `_content/Blazejewicz.A2Ui.Blazor/css/a2ui-composer.css` before `css/host.css` only when `preset === "composer"`.
- **Avalonia WASM host**:
  - `samples/A2Ui.Avalonia.Composer.Host/Program.cs` parses `args[0]` via `ComposerThemePresetParser.ParseFromUri` and sets `avaloniaOptions.UseComposerTheme = preset == ComposerThemePreset.Composer;`.
  - `samples/A2Ui.Avalonia.Composer.Host/wwwroot/main.js` sets `document.documentElement.setAttribute("data-a2ui-preset", preset)` with matching query parsing.
- **Orthogonality**: `SET_THEME` (`light`/`dark`) updates `data-a2ui-theme` / `RequestedThemeVariant` without altering the active preset.

## 5. Custom Theme-Swapping Documentation

`docs/theming.md` and `[NEW] docs/composer-dx.md` must accurately document:
- Switching `?preset=fluent2` (default) vs. `?preset=composer` in both WASM Composer hosts.
- Swapping in a consumer-specific Blazor CSS stylesheet (unlayered `--a2ui-*` overrides or omitting `a2ui-default.css`) inside a Composer preview host while preserving strict CSP.
- Swapping in a consumer-specific Avalonia `ResourceDictionary` (`Application.Resources` / `A2UiAvaloniaOptions.UseDefaultStyles = false`) inside a Composer preview host.
