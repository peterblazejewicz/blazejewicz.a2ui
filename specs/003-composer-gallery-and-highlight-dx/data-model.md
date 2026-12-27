# Data Model: Composer Gallery Coverage, Component Highlighting, Theme Presets, and Node.js LTS Governance

**Feature**: `003-composer-gallery-and-highlight-dx` | **Date**: 2026-12-27 | **Spec**: [spec.md](spec.md)

This document defines the logical entities, attributes, validation rules, and state transitions for Milestone 3. Newly proposed types/members are marked `[NEW]`.

---

## 1. Basic Catalog Composer Data Set (`[NEW] BasicCatalogComposerData`)

Reusable helper in `Blazejewicz.A2Ui.Composer` encapsulating Basic Catalog `v1` preview payloads and additive custom-catalog merging.

| Member / Field | Type | Constraints / Rules |
|---|---|---|
| `ComponentUsages` | `IReadOnlyDictionary<string, ComposerComponentUsage>` (returned fresh per call) | Exactly 18 keys matching `catalogs/basic/v1/catalog.json` (`AudioPlayer`, `Button`, `Card`, `CheckBox`, `ChoicePicker`, `Column`, `DateTimeInput`, `Divider`, `Icon`, `Image`, `List`, `Modal`, `Row`, `Slider`, `Tabs`, `Text`, `TextField`, `Video`). Every `Usage` entry is valid `v1.0` component JSON with media URLs allowed by `MediaUrlPolicy` and strict CSP (`img-src 'self' https: data:; media-src 'self' https: data:`). |
| `Demos` | `IReadOnlyList<ComposerDemo>` (returned fresh per call) | 5 curated `v1.0` demos: `interactive-button` (`"Interactive Button"`), `profile-form` (`"Profile Form"`), `validated-signup` (`"Validated Signup Form"`), `workspace-tabs-and-modal` (`"Tabs, List & Modal"`), `media-showcase` (`"Media & Icons Showcase"`). Every `A2Ui` envelope list begins with `createSurface` targeting `A2UiProtocol.BasicCatalogIdV10`. |
| `MergeCustomCatalog` (`catalogSchema`, `demos`, `componentUsages`) | `JsonElement? catalogSchema`, `IEnumerable<ComposerDemo>? demos`, `IReadOnlyDictionary<string, ComposerComponentUsage>? componentUsages` | Additive merge onto caller-supplied `A2UiComposerOptions`: appends non-duplicate catalog schemas; replaces matching demo by `Id` or appends new demo; upserts component usage by component type key (`StringComparer.Ordinal`). Never mutates shared internal templates. |

### Relationships
- Consumed by `samples/A2Ui.Blazor.Composer.Host` and `samples/A2Ui.Avalonia.Composer.Host` via `A2UiComposerOptions`.
- Reuses existing `ComposerDemo` and `ComposerComponentUsage` records from `src/A2Ui.Composer/ComposerMessages.cs`.

---

## 2. Component Highlight Target (`ComposerHighlightEventArgs`)

Represents the active or cleared inspection highlight driven by inbound `HIGHLIGHT_COMPONENT` bridge messages (`src/A2Ui.Composer/ComposerMessages.cs`).

| Attribute | Type | Validation / Rules |
|---|---|---|
| `SurfaceId` | `string?` | Required together with `ComponentId` to activate a highlight; empty/missing clears highlight. |
| `ComponentId` | `string?` | Required together with `SurfaceId` to activate a highlight; empty/missing clears highlight. |
| `Label` | `string?` | Optional plain-text label. Always rendered escaped/plain-text (CSS `attr(...)` in Blazor; `TextBlock.Text` in Avalonia), truncated with ellipsis if long. Never interpreted as HTML. |

### State Transitions

```text
Inactive
  --[HIGHLIGHT_COMPONENT with non-empty (surfaceId, componentId) matching rendered node]--> Active(surfaceId, componentId, label?)
Active(s1, c1, l1)
  --[HIGHLIGHT_COMPONENT with different valid (s2, c2, l2)]--> Active(s2, c2, l2)   // previous highlight cleared atomically
Active(s1, c1, l1)
  --[HIGHLIGHT_COMPONENT with null / empty / missing IDs]--> Inactive
Active(s1, c1, l1)
  --[HIGHLIGHT_COMPONENT targeting unknown surfaceId or componentId]--> Inactive
Active(s1, c1, l1)
  --[deleteSurface(s1) or non-streaming RENDER_A2UI replacing s1]--> Inactive
Active(s1, c1, l1)
  --[Host Disposed]--> Inactive
```

---

## 3. Host Theme Preset (`[NEW] ComposerThemePreset`)

Orthogonal visual preset selected via `?preset=` query parameter, independent of `ComposerBridgeSession.CurrentTheme` (`"light"` | `"dark"`).

| Value | Wire / Query Value | Blazor Styling | Avalonia Styling |
|---|---|---|---|
| `Fluent2` *(default)* | `"fluent2"` (or omitted / unrecognized) | `a2ui-default.css` (`@layer a2ui.base`) only; `data-a2ui-preset="fluent2"` | `A2UiDefaultStyles` only (`UseComposerTheme = false`) |
| `Composer` | `"composer"` (case-insensitive) | `a2ui-default.css` + `a2ui-composer.css` (`@layer a2ui.composer`); `data-a2ui-preset="composer"` | `A2UiDefaultStyles` + `A2UiComposerStyles` (`UseComposerTheme = true`) |

### Parsing Rules (`[NEW] ComposerThemePresetParser`)
- Case-insensitive match on `"composer"` → `Composer`; `"fluent2"`, missing, empty, or unrecognized → `Fluent2`.
- Parses only the `preset` query key; ignores and preserves `?origin=...` and any unrelated parameters.
- Duplicate `preset` query keys: evaluates the first key value cleanly without throwing.

---

## 4. Node.js LTS Tooling Pin (`NodeToolingPin`)

Single-source JavaScript runtime pin used strictly by optional local/CI Composer verification tooling (zero dependency in core `.NET` builds).

| Field | Artifact | Field / Format | Expected Value |
|---|---|---|---|
| `Nvmrc` | `.nvmrc` `[NEW]` | Plain major version string (LF-terminated) | `24` |
| `ComposerPinNodeVersion` | `tests/composer-pin.json` | JSON property `nodeVersion` | `"24"` |
| `WorkflowNodeVersionFile` | `.github/workflows/composer-nightly.yml` | `actions/setup-node@v4` `with.node-version-file` | `.nvmrc` |
| `PackageJsonEngines` | Repo-managed `package.json` *(none in Milestone 3; future guard)* | `engines.node` / `engines.npm` | Must include matching pinned Node major line (`24`) if ever added |

**Validation rule**: Enforced by `[NEW] ArchitectureInvariantTests.NodeToolingPin_MatchesNvmrcComposerPinAndWorkflows` in `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs`.

---

## 5. Preview Composer Package Train Metadata (`PreviewComposerPackageMetadata`)

Package train separation maintained across `src/`.

| Project | `Train` | `LockStepTrain` (`<LockStepTrain>`) | `Version` |
|---|---|---|---|
| `src/AgUi.Protocol/AgUi.Protocol.csproj` | `lock-step:a2ui` | `a2ui` | `0.5.0` *(unchanged)* |
| `src/A2Ui.Core/A2Ui.Core.csproj` | `lock-step:a2ui` | `a2ui` | `0.5.0` *(unchanged)* |
| `src/A2Ui.AgUi/A2Ui.AgUi.csproj` | `lock-step:a2ui` | `a2ui` | `0.5.0` *(unchanged)* |
| `src/A2Ui.Avalonia/A2Ui.Avalonia.csproj` | `lock-step:a2ui` | `a2ui` | `0.5.0` *(unchanged)* |
| `src/A2Ui.Blazor/A2Ui.Blazor.csproj` | `lock-step:a2ui` | `a2ui` | `0.5.0` *(unchanged)* |
| `src/A2Ui.Composer/A2Ui.Composer.csproj` | Preview Composer | *(omitted)* | `0.2.0-preview.1` *(bumped from `0.1.0-preview.1`)* |
| `src/A2Ui.Composer.Blazor/A2Ui.Composer.Blazor.csproj` | Preview Composer | *(omitted)* | `0.2.0-preview.1` *(bumped from `0.1.0-preview.1`)* |
| `src/A2Ui.Composer.Avalonia/A2Ui.Composer.Avalonia.csproj` | Preview Composer | *(omitted)* | `0.2.0-preview.1` *(bumped from `0.1.0-preview.1`)* |
