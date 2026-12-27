# Data Model: DTCG Fluent 2 Design Tokens and Replaceable Styling

**Feature**: `001-dtcg-fluent2-tokens-and-styling`  
**Date**: 2026-12-27  
**Branch**: `feat/milestone-001`  
**Spec**: [spec.md](spec.md) | **Research**: [research.md](research.md)

This document defines the conceptual entities, validation invariants, and state transitions for the bounded W3C DTCG `2025.10` token generator and the `A2UiSurface` style-attachment lifecycle.

---

## 1. Token Generator Domain Entities

### 1.1 `DesignTokenDocument`

Represents one canonical JSON token source file (`tokens/fluent2.tokens.json` or `tokens/composer.tokens.json`).

| Field | Type | Constraints |
|-------|------|-------------|
| `Role` | `Base` \| `Overlay` | `fluent2.tokens.json` is `Base`; `composer.tokens.json` is `Overlay` |
| `SourcePath` | `string` (repo-relative path) | Must exist and parse as valid UTF-8 JSON object |
| `Tokens` | `IReadOnlyList<TokenDefinition>` | Unique dot-separated `Path` values; deterministic traversal order |

**Validation rules**:
- Root MUST be a JSON object.
- Keys beginning with `$` are DTCG metadata (`$schema`, `$description`, `$type`, `$extensions`); other keys are groups or token objects.
- Nested `$type` inherits from nearest enclosing group unless overridden on the token itself.
- Empty token documents fail validation.
- For `Overlay` documents, every `TokenDefinition.Path` MUST match an existing token in the `Base` document with the exact same `Type`.

---

### 1.2 `TokenType`

Closed enumeration of supported W3C DTCG `2025.10` `$type` values:

| Value | DTCG JSON Shape | CSS Output | Avalonia Output |
|-------|----------------|------------|-----------------|
| `Color` | `"#rrggbb"` or `"#rrggbbaa"` (sRGB hex) | `#rrggbb` or `rgb(r g b / a)` | `SolidColorBrush` (`#RRGGBB`, `#AARRGGBB`, or `Transparent`) |
| `Dimension` | `{ "value": <number>, "unit": "px" \| "rem" }` | `<value><unit>` (e.g., `4px`, `1rem`) | `radius.*` → `<CornerRadius>`; `stroke.width*` and uniform `control.*.padding` → `<Thickness>`; paired `control.<name>.padding-x` + `control.<name>.padding-y` (`button`, `input`) → composite `<Thickness x:Key="A2UiControl<Name>Padding">X,Y</Thickness>` (if an overlay overrides only one axis, the complementary axis resolves from the base Fluent 2 document); all other dimensions (`space.*`, `font.size.*`, `control.divider.spacing`, `control.min-height`, `focus.offset`) → `<x:Double>` (DIPs; `rem` multiplied by `16`) |
| `FontFamily` | `string[]` (non-empty, CSP-safe system names) | Comma-separated CSS font stack | `FontFamily` (comma-separated) |
| `FontWeight` | integer `100..900` (multiple of `100`) | `<integer>` (e.g., `600`) | `FontWeight` enum name (e.g., `SemiBold`) |
| `Number` | finite JSON number | Invariant decimal (e.g., `1.5`) | `x:Double` (invariant decimal) |

Any other `$type` (e.g., `shadow`, `cubicBezier`, `duration`, `gradient`, `oklch`) fails validation immediately.

---

### 1.3 `TokenDefinition`

A leaf object containing `$value`.

| Field | Type | Constraints |
|-------|------|-------------|
| `Path` | `string` | Dot-separated segments (e.g., `color.bg.surface-nested`), unique per document |
| `Type` | `TokenType` | Explicit or group-inherited; MUST be one of the 5 allowed types |
| `DefaultValue` | `JsonElement` (literal or `{alias}`) | Required `$value`; MUST equal `Modes.Light` when mode-aware |
| `Modes` | `ModeValues?` | Optional `$extensions["a2ui.modes"]` with both `light` and `dark` required |
| `Description` | `string?` | Optional `$description` metadata |

**Validation rules**:
- If `Modes` is present, both `light` and `dark` entries MUST exist and resolve to the declared `Type`.
- When `Modes` is present, `$value` MUST match `Modes.Light` identically (prevents DTCG single-value drift).
- Aliases match exact pattern `{<dot-path>}` with no embedded whitespace or nesting.
- Unresolved alias targets, self-references, and multi-hop cycles fail validation with the full offending path/chain.

---

### 1.4 `ModeValues`

| Field | Type | Constraints |
|-------|------|-------------|
| `Light` | `JsonElement` (literal or `{alias}`) | Required |
| `Dark` | `JsonElement` (literal or `{alias}`) | Required |

---

### 1.5 `ResolvedToken`

Output of alias resolution and validation, ready for target emitters.

| Field | Type | Description |
|-------|------|-------------|
| `Path` | `string` | Canonical DTCG dot path |
| `Type` | `TokenType` | Resolved token type |
| `CssName` | `string` | `--a2ui-<kebab-path>` |
| `AvaloniaKey` | `string` | `A2Ui<PascalPath>` (`Brush` suffix appended for `TokenType.Color`) |
| `IsModeAware` | `bool` | `true` if emitted inside light/dark scopes; `false` if invariant |
| `LightValue` | `ResolvedValue` | Validated concrete value for light mode (or invariant value) |
| `DarkValue` | `ResolvedValue` | Validated concrete value for dark mode (equals `LightValue` if invariant) |

---

### 1.6 `GeneratedArtifact`

Represents one deterministic output emitted by `tools/A2Ui.TokenGen`.

| Artifact Path (repo-relative) | Source | Format / Encoding |
|-------------------------------|--------|-------------------|
| `src/A2Ui.Blazor/wwwroot/css/a2ui-tokens.css` | `fluent2.tokens.json` | CSS (`@layer a2ui.base, a2ui.composer;` + `@layer a2ui.base`), UTF-8 no BOM, LF |
| `src/A2Ui.Blazor/wwwroot/css/a2ui-composer.css` | `composer.tokens.json` over `fluent2.tokens.json` | CSS (`@layer a2ui.base, a2ui.composer;` + `@layer a2ui.composer`), UTF-8 no BOM, LF |
| `src/A2Ui.Avalonia/Themes/A2UiTokens.axaml` | `fluent2.tokens.json` | Avalonia `ResourceDictionary`, UTF-8 no BOM, LF |
| `src/A2Ui.Avalonia/Themes/A2UiComposerTokens.axaml` | `composer.tokens.json` over `fluent2.tokens.json` | Avalonia `ResourceDictionary`, UTF-8 no BOM, LF |

**Invariants**:
- All 4 artifacts are produced in memory before any file write occurs; any validation error aborts with zero partial writes.
- Repeating generation produces identical raw bytes (`Span<byte>.SequenceEqual`).

---

## 2. `A2UiSurface` Style-Attachment State Machine (Avalonia)

Tracks DI-managed style instances separately from manually added consumer styles in `src/A2Ui.Avalonia/Controls/A2UiSurface.cs`.

| Field | Type | Initial State (in both constructors) |
|-------|------|--------------------------------------|
| `_appliedDefaultStyles` | `A2UiDefaultStyles?` | `new A2UiDefaultStyles()` added to `this.Styles` |
| `_appliedComposerStyles` | `A2UiComposerStyles?` | `null` |

### Transitions on `ApplyHostServices(IServiceProvider? services)`

| `options.UseDefaultStyles` (default `true`) | `options.UseComposerTheme` (default `false`) | Action on `_appliedDefaultStyles` | Action on `_appliedComposerStyles` |
|---------------------------------------------|----------------------------------------------|-----------------------------------|------------------------------------|
| `true` | `false` | If `null` and no manual `A2UiDefaultStyles` exists, instantiate and `Styles.Insert(0, ...)` | If non-null, remove from `Styles` and clear field |
| `true` | `true` | If `null` and no manual `A2UiDefaultStyles` exists, instantiate and `Styles.Insert(0, ...)` | If `null` and no manual `A2UiComposerStyles` exists, instantiate and `Styles.Add(...)` |
| `false` | `false` | If non-null, remove from `Styles` and clear field | If non-null, remove from `Styles` and clear field |
| `false` | `true` | If non-null, remove from `Styles` and clear field | If `null` and no manual `A2UiComposerStyles` exists, instantiate and `Styles.Add(...)` |

**Invariants**:
- Manually added `A2UiDefaultStyles` or `A2UiComposerStyles` instances (not created by `A2UiSurface`) are never removed by `ApplyHostServices`.
- Re-enabling `UseDefaultStyles` inserts at index `0` so `A2UiDefaultStyles` always sits below `A2UiComposerStyles` and consumer overrides.
- Before `HostServices` is attached, `new A2UiSurface()` behaves identically to `0.4.0` (`A2UiDefaultStyles` attached, `A2UiComposerStyles` absent).
