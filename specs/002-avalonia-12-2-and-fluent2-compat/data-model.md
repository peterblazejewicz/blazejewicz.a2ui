# Data Model: Avalonia 12.2 Upgrade, Fluent2 Compatibility, and Gallery Theme Toggles

**Feature**: `002-avalonia-12-2-and-fluent2-compat`  
**Date**: 2026-12-27  
**Spec**: [spec.md](spec.md)

This document defines the conceptual entities, invariants, validation rules, and state transitions introduced or constrained by Milestone 2.

---

## 1. Host Theme System

Represents the official or custom theme stack supplied by an Avalonia host application (never referenced by shipped A2UI library packages).

| Field | Description | Constraints |
|-------|-------------|-------------|
| `Kind` | `FluentTheme`, `Fluent2Theme`, or `Custom` | Shipped libraries (`Blazejewicz.A2Ui.Avalonia`, `Blazejewicz.A2Ui.Composer.Avalonia`) MUST NOT depend on any `Avalonia.Themes.*` package |
| `PackageId` | `Avalonia.Themes.Fluent`, `Avalonia.Themes.Fluent2`, or none (`Custom`) | Pinned in `Directory.Packages.props` at `12.2.2` for official themes; tests and samples only |
| `UseDefaultStyles` | Host opt-in flag (`A2UiAvaloniaOptions.UseDefaultStyles`) | Defaults to `true`; `false` disables automatic `A2UiDefaultStyles` attachment on `A2UiSurface` |
| `UseComposerTheme` | Host opt-in overlay flag (`A2UiAvaloniaOptions.UseComposerTheme`) | Defaults to `false`; orthogonal to `UseDefaultStyles` |

---

## 2. Theme Variant

Represents the active brightness mode applied to a host window, surface, or gallery document at runtime.

| Field | Description | Constraints |
|-------|-------------|-------------|
| `Mode` | `Light` or `Dark` | Binary in both Galleries (initial mode: `Light` per Clarification Q2) |
| `AvaloniaValue` | `ThemeVariant.Light` or `ThemeVariant.Dark` | Applied to `Window.RequestedThemeVariant` and `Application.Current.RequestedThemeVariant` (when running inside `Gallery.App`) |
| `BlazorAttributeValue` | `"light"` or `"dark"` | Applied to `<html data-a2ui-theme="...">` and `.gallery-shell[data-a2ui-theme="..."]` |

---

## 3. Fallback Brush Override

Represents a minimal, consumer-overridable default brush entry added to `src/A2Ui.Avalonia/Themes/A2UiDefaultStyles.axaml` strictly when a verified upstream Avalonia `12.2.2` WinUI 3 resource gap affects an A2UI control under `<Fluent2Theme/>`.

| Field | Description | Constraints |
|-------|-------------|-------------|
| `ResourceKey` | Missing upstream Avalonia brush key (e.g., tracked under `#22567`) | MUST be reproduced by `DualThemeCompatibilityTests` or sample verification before adding |
| `TargetThemes` | `ThemeDictionaries` (`Light` and `Dark`) inside `A2UiDefaultStyles.axaml` | MUST NOT modify generated `A2UiTokens.axaml` / `A2UiComposerTokens.axaml` |
| `UpstreamIssue` | Issue reference explaining why the fallback exists | Required inline comment (behavior/constraint only; no SpecKit planning IDs) |
| `OverridableByHost` | `bool` | MUST be `true` (resolved via `{DynamicResource}` so consumer dictionaries win) |

---

## 4. Sample Theme Adoption Decision

Represents the per-sample verification outcome for each of the three Avalonia sample hosts.

| Sample Project | Theme Candidate | Allowed Outcomes | Fallback Requirement |
|----------------|-----------------|------------------|----------------------|
| `samples/A2Ui.Avalonia.Gallery` | `<Fluent2Theme/>` | `Adopted` / `FallbackToFluentTheme` | If `FallbackToFluentTheme`, document upstream issue link in `App.axaml` and `CHANGELOG.md` |
| `samples/A2Ui.Avalonia.Shell` | `<Fluent2Theme/>` | `Adopted` / `FallbackToFluentTheme` | If `FallbackToFluentTheme`, document upstream issue link in `App.axaml` and `CHANGELOG.md` |
| `samples/A2Ui.Avalonia.Composer.Host` | `<Fluent2Theme/>` | `Adopted` / `FallbackToFluentTheme` | If `FallbackToFluentTheme`, document upstream issue link in `App.cs` and `CHANGELOG.md`; must pass trimmed WASM publish + `CompressedBudgetBytes` (`5_423_711`) |

**State transition**: `Unevaluated` → (`VerifiedClean` → `Adopted`) OR (`BlockedByUpstreamDefect` → `FallbackToFluentTheme`). Local copies of upstream Avalonia control templates are disallowed (Clarification Q1).

---

## 5. Gallery Theme Toggle State

Represents the binary interactive runtime brightness setting across both Galleries.

| Field | `A2Ui.Avalonia.Gallery` | `A2Ui.Blazor.Gallery` |
|-------|-------------------------|-----------------------|
| State field | `GalleryViewModel.IsDarkTheme` (`bool`) | `GalleryWorkspace._isDarkTheme` (`bool`) |
| Initial value | `false` (`Light`) | `false` (`Light`) |
| Command / handler | `ToggleThemeCommand` (`[RelayCommand]`) | `ToggleThemeAsync()` (`@onclick`) |
| Toggle label | `"Dark mode"` (when light) / `"Light mode"` (when dark) | `"Dark mode"` (when light) / `"Light mode"` (when dark), `aria-pressed="@(_isDarkTheme ? "true" : "false")"` |
| Persistence | In-memory for window lifetime | In-memory per page session; resets to `Light` on route navigation (`/server`, `/wasm`, `/auto`) or reload (no `localStorage`, no URL query params) |

**State transitions**:
- **Avalonia Gallery**: `Light (default)` ⇄ `Dark` via `ToggleThemeCommand`, updating `RequestedThemeVariant` on the window (and `Application.Current` when present in `Gallery.App`) so shell `ThemeDictionaries` and `A2UiSurface` switch together.
- **Blazor Gallery**: `Light (default, SSR <html data-a2ui-theme="light">)` ⇄ `Dark` via `ToggleThemeAsync()`, calling `setGalleryTheme("light" | "dark")` in `wwwroot/js/gallery-theme.js` and updating `.gallery-shell[data-a2ui-theme]`. On `OnAfterRenderAsync(firstRender: true)` after navigation or reload, resets to `Light` via `setGalleryTheme("light")`.

---

## 6. Package Release Train

Represents the strict version boundary separating the core lock-step packages from the independent preview Composer packages.

| Train | Tag / Property | Projects | `0.4.0` Baseline | Milestone 2 Target |
|-------|----------------|----------|------------------|--------------------|
| `lock-step:a2ui` | `<LockStepTrain>a2ui</LockStepTrain>` (uses `Directory.Build.props` `<VersionPrefix>`) | `AgUi.Protocol`, `A2Ui.Core`, `A2Ui.AgUi`, `A2Ui.Avalonia`, `A2Ui.Blazor` | `0.4.0` | `0.5.0` |
| Preview Composer | No `<LockStepTrain>` (per-project `<VersionPrefix>0.1.0</VersionPrefix>`) | `A2Ui.Composer`, `A2Ui.Composer.Blazor`, `A2Ui.Composer.Avalonia` | `0.1.0-preview.1` | `0.1.0-preview.1` (unchanged) |

**Validation rule**: `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs` enforces `<LockStepTrain>a2ui</LockStepTrain>` on the 5 lock-step packages and its absence on the 3 preview Composer packages.
