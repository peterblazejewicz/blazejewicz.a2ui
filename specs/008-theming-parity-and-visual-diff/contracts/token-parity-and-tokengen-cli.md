# Contract: Avalonia Token Parity, `A2UiSpacing`, and `A2Ui.TokenGen` CLI

**Feature**: `008-theming-parity-and-visual-diff` | **Date**: 2026-12-28 | **Spec**: [spec.md](../spec.md)

---

## 1. The 13 Newly Wired Avalonia Tokens

### Group A — Composer-Overridden Parity Gaps (4)

| Token Key | Type | Fluent 2 / Composer | Blazor Equivalent | Avalonia Wiring Site |
|---|---|---|---|---|
| `A2UiControlDividerSpacing` | `x:Double` | `12` / `0` | `--a2ui-control-divider-spacing` | `DividerCatalogEntry.ApplyAxis` (`DisplayCatalogEntries.cs`) sets class `DividerHorizontal` or `DividerVertical` (removing local `Margin`); `A2UiDefaultStyles.axaml` binds `themes:A2UiSpacing.VerticalMargin` / `HorizontalMargin`. |
| `A2UiSpaceM` | `x:Double` | `12` / `16` | `--a2ui-space-m` | Remove local `Spacing = 8`/`4` in `LayoutCatalogEntries.cs:109, 162, 201-202`, `A2UiRenderer.cs:176`, and `InteractiveCatalogEntries.cs:26` (horizontal); assign classes `A2UiColumn`, `A2UiRow`, `A2UiCardContent`, `A2UiSurfaceStack`, `A2UiListHorizontal`; `A2UiDefaultStyles.axaml` sets `Spacing="{DynamicResource A2UiSpaceM}"`. *(Do NOT touch `InteractiveCatalogEntries.cs:79` `Spacing = 6`.)* |
| `A2UiRadiusControl` | `CornerRadius` | `4` / `10` | `--a2ui-radius-control` | `A2UiDefaultStyles.axaml` sets `CornerRadius="{DynamicResource A2UiRadiusControl}"` on `Border.ValidationError`, `Border.ValidationWarning`, `Border.ValidationInfo`, and `Button.ModalClose`. |
| `A2UiColorDangerBorderBrush` | `SolidColorBrush` | `#C50F1F`/`#F28B82` · Composer `#D32F2F`/`#F28B82` | `--a2ui-color-danger-border` | `A2UiDefaultStyles.axaml` sets `BorderBrush="{DynamicResource A2UiColorDangerBorderBrush}"` on `Border.ValidationError`. |

### Group B — Remaining Spacing, Sizing & Validation Callout Gaps (9)

| Token Key | Type | Value | Blazor Equivalent | Avalonia Wiring Site |
|---|---|---|---|---|
| `A2UiSpaceXs` | `x:Double` | `4` | `--a2ui-space-xs` | `Border.ValidationError`/`Warning`/`Info` (`UniformPadding`), `Button.ModalClose` (`UniformPadding`, replacing literal `Padding="4"`), and `StackPanel.ValidationField` (`Spacing`, replacing `CheckHelper.cs:34` `Spacing = 2`). |
| `A2UiSpaceS` | `x:Double` | `8` | `--a2ui-space-s` | `StackPanel.A2UiListVertical` (`InteractiveCatalogEntries.cs:26` vertical), `StackPanel.ModalContent` (`InteractiveCatalogEntries.cs:206`), and `StackPanel.DateTimeComposite` (`InputCatalogEntries.cs:541`) via `Spacing="{DynamicResource A2UiSpaceS}"`. |
| `A2UiSpaceL` | `x:Double` | `16` | `--a2ui-space-l` | `A2UiComposerStyles.axaml:19` replaces literal `Padding="16"` on `a2ui|A2UiSurface` with `themes:A2UiSpacing.UniformPadding="{DynamicResource A2UiSpaceL}"`. |
| `A2UiControlMinHeight` | `x:Double` | `32` | `--a2ui-control-min-height` | `A2UiDefaultStyles.axaml` sets `MinHeight="{DynamicResource A2UiControlMinHeight}"` on `Button`, `TextBox`, `ComboBox`, `AutoCompleteBox`, `CalendarDatePicker`, and `TimePicker` (`Button.ModalClose` keeps its later `MinHeight="30"` override). |
| `A2UiColorDangerSurfaceBrush` | `SolidColorBrush` | `#FDF3F4` / `#3B161A` | `--a2ui-color-danger-surface` | `Border.ValidationError` `Background`. |
| `A2UiColorWarningSurfaceBrush` | `SolidColorBrush` | `#FFF9F0` / `#332409` | `--a2ui-color-warning-surface` | `Border.ValidationWarning` `Background`. |
| `A2UiColorWarningBorderBrush` | `SolidColorBrush` | `#9A5B00` / `#FCD34D` | `--a2ui-color-warning-border` | `Border.ValidationWarning` `BorderBrush`. |
| `A2UiColorInfoSurfaceBrush` | `SolidColorBrush` | `#EFF6FC` / `#132A42` | `--a2ui-color-info-surface` | `Border.ValidationInfo` `Background`. |
| `A2UiColorInfoBorderBrush` | `SolidColorBrush` | `#0F6CBD` / `#62ABF5` | `--a2ui-color-info-border` | `Border.ValidationInfo` `BorderBrush`. |

---

## 2. Internal Attached-Property Helper: `A2UiSpacing`

Namespace: `Blazejewicz.A2Ui.Avalonia.Themes`  
Type: `internal static class A2UiSpacing` (`src/A2Ui.Avalonia/Themes/A2UiSpacing.cs`)

| Attached Property | Type | Target Property Set | Behavior |
|---|---|---|---|
| `UniformPaddingProperty` | `StyledProperty<double>` | `Border.PaddingProperty` / `TemplatedControl.PaddingProperty` | Sets `new Thickness(v)` at `BindingPriority.Style`; clears value when `double.IsNaN(v)`. |
| `VerticalMarginProperty` | `StyledProperty<double>` | `Layoutable.MarginProperty` | Sets `new Thickness(0, v)` at `BindingPriority.Style`; clears value when `double.IsNaN(v)`. |
| `HorizontalMarginProperty` | `StyledProperty<double>` | `Layoutable.MarginProperty` | Sets `new Thickness(v, 0)` at `BindingPriority.Style`; clears value when `double.IsNaN(v)`. |

Default value for all three attached properties: `double.NaN`. Zero `ResourcesChanged` subscriptions; reacts directly to `{DynamicResource}` updates.

---

## 3. `CheckHelper` Validation Callout Tree

Each failing check in `CheckHelper.AddErrorTextBlocks` (`src/A2Ui.Avalonia/Catalog/Entries/CheckHelper.cs`) emits:

```text
Border (Classes: ValidationError | ValidationWarning | ValidationInfo)
└── TextBlock (Classes: ValidationError | ValidationWarning | ValidationInfo, TextWrapping: Wrap)
```

Preserves `TextBlock.ValidationError` / `ValidationWarning` / `ValidationInfo` selectors while providing full per-message callout styling (`Background`, `BorderBrush`, `BorderThickness`, `CornerRadius`, `Padding`).

---

## 4. `tools/A2Ui.TokenGen` CLI Contract

```text
dotnet run --project tools/A2Ui.TokenGen/A2Ui.TokenGen.csproj -- [--check | --watch] [--root <path>]
```

| Flag | Behavior | Exit Codes |
|---|---|---|
| *(none)* | Validates `tokens/{fluent2,composer}.tokens.json` and writes all 4 artifacts atomically (UTF-8 no BOM, LF). | `0` success, `1` validation/IO/usage error |
| `--check` | Verifies checked-in artifacts match in-memory output byte-for-byte without writing. | `0` up to date, `1` drift/error |
| `--watch` | Runs initial generation, then watches `tokens/` (`Changed`, `Created`, `Renamed`) with ~150 ms debounce and 3×30 ms `IOException` retry; invalid/partial JSON logs to stderr, preserves previous valid artifacts, leaves 0 `.tmp` files, and keeps watching until Ctrl+C / cancellation. | `0` clean cancellation, `1` usage error (`--check --watch`, missing `--root` value, invalid root) |
| `--root <path>` | Overrides repo root discovery (defaults to walking upward to `A2Ui.slnx`). | — |

**Internal test seam**:
```csharp
internal static int RunWatch(
    string repoRoot,
    CancellationToken cancellationToken,
    TimeSpan? debounce = null,
    TextWriter? stdout = null,
    TextWriter? stderr = null
);
```

**Explicit constraint**: No MSBuild `BeforeTargets` may invoke `A2Ui.TokenGen` to auto-mutate checked-in `src/` files.
