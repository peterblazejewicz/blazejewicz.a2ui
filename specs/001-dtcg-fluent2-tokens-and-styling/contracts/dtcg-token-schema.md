# Contract: Bounded W3C DTCG `2025.10` Token Schema & Generator CLI

**Feature**: `001-dtcg-fluent2-tokens-and-styling`  
**Date**: 2026-12-27  
**Branch**: `feat/milestone-001`  
**Related**: [data-model.md](../data-model.md) | [token-taxonomy-and-migration.md](token-taxonomy-and-migration.md)

---

## 1. JSON File Structure

Canonical files live under `tokens/`:
- `tokens/fluent2.tokens.json` — Base Fluent 2 theme (all semantic tokens).
- `tokens/composer.tokens.json` — Overlay subset overriding selected Fluent 2 token paths for upstream A2UI Composer parity.

### Minimal Valid Example

```json
{
  "$description": "Blazejewicz.A2Ui Fluent 2 semantic tokens (bounded W3C DTCG 2025.10 subset)",
  "color": {
    "$type": "color",
    "bg": {
      "canvas": {
        "$value": "#f5f5f5",
        "$extensions": {
          "a2ui.modes": {
            "light": "#f5f5f5",
            "dark": "#1f1f1f"
          }
        }
      }
    }
  },
  "radius": {
    "$type": "dimension",
    "card": {
      "$value": { "value": 8, "unit": "px" }
    }
  },
  "font": {
    "family": {
      "$type": "fontFamily",
      "mono": {
        "$value": ["ui-monospace", "SFMono-Regular", "Menlo", "Monaco", "Consolas", "Liberation Mono", "Courier New", "monospace"]
      }
    },
    "weight": {
      "$type": "fontWeight",
      "semibold": {
        "$value": 600
      }
    },
    "lineHeight": {
      "$type": "number",
      "body": {
        "$value": 1.5
      }
    }
  }
}
```

---

## 2. Allowed Types and Validation Rules

| `$type` | Accepted Literal Format | Rejected Examples |
|---------|------------------------|-------------------|
| `color` | `#rrggbb` or `#rrggbbaa` (hex digits `0-9a-fA-F`) | `oklch(...)`, `rgb(...)`, named colors (`red`), `{}` color objects, 3-digit `#fff` |
| `dimension` | `{ "value": <number>, "unit": "px" \| "rem" }` | `"8px"` string form, unsupported units (`em`, `pt`, `%`), NaN/Infinity |
| `fontFamily` | Non-empty JSON array of non-empty strings (no URLs or `@import`) | Empty array, bare string, external font reference |
| `fontWeight` | Integer `100`, `200`, `300`, `400`, `500`, `600`, `700`, `800`, `900` | `"bold"`, `450`, `50`, `1000` |
| `number` | Finite JSON number | Numeric strings, `null`, booleans |

### Alias Syntax
- Exact string matching `^\{[a-zA-Z0-9-]+(?:\.[a-zA-Z0-9-]+)*\}$`.
- Resolves against the same document first; for `tokens/composer.tokens.json`, may also resolve against `tokens/fluent2.tokens.json`.
- Target token MUST exist and share the same `$type`.
- Self-references and multi-hop cycles fail validation immediately.

### Mode-Awareness Rules
- `$extensions["a2ui.modes"]`, when present, MUST be a JSON object with **exact** keys `"light"` and `"dark"` (no extra or missing keys).
- `$value` MUST equal `$extensions["a2ui.modes"]["light"]` so standard single-value DTCG consumers always read the light default.
- Mode-invariant tokens omit `$extensions["a2ui.modes"]`.

---

## 3. Target Formatting Rules

### Naming Convention
- **Blazor CSS**: DTCG path `a.b.c` → `--a2ui-a-b-c` (all lowercase kebab-case).
- **Avalonia XAML**: DTCG path `a.b.c` → `A2UiABC` (PascalCase segments joined, splitting hyphenated segments too: `surface-nested` → `SurfaceNested`). Append `Brush` suffix when `$type == "color"`.

### Value Conversion

| `$type` | Blazor CSS Emission | Avalonia XAML Emission |
|---------|--------------------|-----------------------|
| `color` (opaque `#rrggbb`) | `#rrggbb` | `<SolidColorBrush x:Key="..." Color="#RRGGBB" />` |
| `color` (`#rrggbbaa`, `aa < ff`) | `rgb(r g b / a)` (2-3 decimals, invariant) | `<SolidColorBrush x:Key="..." Color="#AARRGGBB" />` (alpha moved to front; `#00000000` → `Transparent`) |
| `dimension` (`px` / `rem`; `rem` = `value * 16` DIPs) | `<value><unit>` | `radius.*` → `<CornerRadius x:Key="...">v</CornerRadius>`; `stroke.width*` and uniform `control.*.padding` → `<Thickness x:Key="...">v</Thickness>`; paired `control.<name>.padding-x` + `padding-y` (`button`, `input`) → composite `<Thickness x:Key="A2UiControlButtonPadding">X,Y</Thickness>` / `<Thickness x:Key="A2UiControlInputPadding">X,Y</Thickness>` (single-axis overlay falls back to base Fluent 2 axis); scalar dimensions (`space.*`, `font.size.*`, `control.divider.spacing`, `control.min-height`, `focus.offset`) → `<x:Double x:Key="...">v</x:Double>` |
| `fontFamily` | Quote entries containing spaces, comma-joined | Comma-joined plain font family string in `<FontFamily x:Key="...">...</FontFamily>` |
| `fontWeight` | `<integer>` | `<FontWeight x:Key="...">Name</FontWeight>` (`100`=`Thin`, `200`=`ExtraLight`, `300`=`Light`, `400`=`Normal`, `500`=`Medium`, `600`=`SemiBold`, `700`=`Bold`, `800`=`ExtraBold`, `900`=`Black`) |
| `number` | Invariant decimal | `<x:Double x:Key="...">value</x:Double>` |

### Blazor CSS Scope Structure
- `a2ui-tokens.css` emits `@layer a2ui.base, a2ui.composer;` and wraps all rules in `@layer a2ui.base { ... }` (base tokens and explicit light hooks on `:root, :root[data-a2ui-theme="light"], :root[data-theme="light"], :root.a2ui-light`; dark tokens on `@media (prefers-color-scheme: dark)` guarded by `:root:not([data-a2ui-theme="light"]):not([data-theme="light"]):not(.a2ui-light)` and on `:root[data-a2ui-theme="dark"], :root[data-theme="dark"], :root.dark-theme, :root.a2ui-dark`).
- `a2ui-composer.css` emits `@layer a2ui.base, a2ui.composer;` and uses the identical selector set inside `@layer a2ui.composer { ... }` and emits only tokens overridden by `tokens/composer.tokens.json`.
- Both files include a generated header comment stating the canonical source path and prohibiting manual edits.

### Avalonia AXAML Scope Structure
- `A2UiTokens.axaml` emits `<ResourceDictionary xmlns="https://github.com/avaloniaui" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" x:Class="Blazejewicz.A2Ui.Avalonia.Themes.A2UiTokens">` with `<ResourceDictionary.ThemeDictionaries>` containing `x:Key="Light"` and `x:Key="Dark"` dictionaries for mode-aware tokens, followed by mode-invariant resources.
- `A2UiComposerTokens.axaml` emits the same shape with `x:Class="Blazejewicz.A2Ui.Avalonia.Themes.A2UiComposerTokens"` containing only tokens overridden by `tokens/composer.tokens.json`.

### File Encoding & Determinism
- UTF-8 without BOM.
- LF (`\n`) line endings only, trailing LF at EOF.
- `CultureInfo.InvariantCulture` for all numeric formatting.
- Zero timestamps, zero host paths, zero non-deterministic dictionary ordering.

---

## 4. `tools/A2Ui.TokenGen` CLI Contract

```text
dotnet run --project tools/A2Ui.TokenGen/A2Ui.TokenGen.csproj [-- --check] [--root <repo-root>]
```

| Mode | Behavior | Exit Code |
|------|----------|-----------|
| *(default)* | Parses & validates both canonical JSON files, builds all 4 artifacts in memory, then writes them to disk atomically. | `0` on success; `1` on validation/IO failure (zero partial writes). |
| `--check` | Parses & validates both canonical JSON files, builds all 4 artifacts in memory, compares raw UTF-8 bytes against disk files, reports every out-of-sync path to stderr. | `0` when all 4 files match byte-for-byte; `1` on validation error or drift. |
| `--root <path>` | Overrides repository root discovery (defaults to walking up from `AppContext.BaseDirectory` or current directory to find `A2Ui.slnx`). | Same as above. |
