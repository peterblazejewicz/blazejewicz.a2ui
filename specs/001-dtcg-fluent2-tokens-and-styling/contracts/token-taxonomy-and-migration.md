# Contract: Fluent 2 Semantic Token Taxonomy and `0.4.0` → `0.5.0` Migration Map

**Feature**: `001-dtcg-fluent2-tokens-and-styling`  
**Date**: 2026-12-27  
**Branch**: `feat/milestone-001`  
**Related**: [dtcg-token-schema.md](dtcg-token-schema.md) | [research.md](../research.md)

This contract defines the complete Fluent 2 semantic token taxonomy (Clarification Q3, Option B) emitted from `tokens/fluent2.tokens.json` and `tokens/composer.tokens.json`, the WCAG 2.2 AA verified contrast matrix, and the complete `0.4.0` → `0.5.0` key migration table.

---

## 1. Canonical Color Tokens (`$type: "color"`, Light / Dark)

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
| `color.danger.bg` | `#c50f1f` / `#c50f1f` | `#d32f2f` / `#f28b82` | `--a2ui-color-danger-bg` | `A2UiColorDangerBgBrush` |
| `color.danger.bg-hover` | `#a4262c` / `#b10e1c` | `#b71c1c` / `#f6a59e` | `--a2ui-color-danger-bg-hover` | `A2UiColorDangerBgHoverBrush` |
| `color.danger.fg` | `#ffffff` / `#ffffff` | `#ffffff` / `#450a0a` | `--a2ui-color-danger-fg` | `A2UiColorDangerFgBrush` |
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

---

## 2. Canonical Structural, Spacing, Radius, and Typography Tokens

| DTCG Path | `$type` | Fluent 2 Value | Composer Override | Blazor CSS Property | Avalonia Resource Key |
|-----------|---------|----------------|-------------------|---------------------|-----------------------|
| `space.xs` | `dimension` | `4px` | — | `--a2ui-space-xs` | `A2UiSpaceXs` |
| `space.s` | `dimension` | `8px` | — | `--a2ui-space-s` | `A2UiSpaceS` |
| `space.m` | `dimension` | `12px` | `16px` | `--a2ui-space-m` | `A2UiSpaceM` |
| `space.l` | `dimension` | `16px` | — | `--a2ui-space-l` | `A2UiSpaceL` |
| `space.xl` | `dimension` | `24px` | — | `--a2ui-space-xl` | `A2UiSpaceXl` |
| `radius.control` | `dimension` | `4px` | `10px` | `--a2ui-radius-control` | `A2UiRadiusControl` |
| `radius.card` | `dimension` | `8px` | `24px` | `--a2ui-radius-card` | `A2UiRadiusCard` |
| `radius.button` | `dimension` | `4px` | `24px` | `--a2ui-radius-button` | `A2UiRadiusButton` |
| `radius.input` | `dimension` | `4px` | `10px` | `--a2ui-radius-input` | `A2UiRadiusInput` |
| `radius.modal` | `dimension` | `8px` | `24px` | `--a2ui-radius-modal` | `A2UiRadiusModal` |
| `radius.pill` | `dimension` | `999px` | — | `--a2ui-radius-pill` | `A2UiRadiusPill` |
| `stroke.width` | `dimension` | `1px` | — | `--a2ui-stroke-width` | `A2UiStrokeWidth` |
| `stroke.width-card` | `dimension` | `1px` | `0px` | `--a2ui-stroke-width-card` | `A2UiStrokeWidthCard` |
| `stroke.width-card-nested` | `dimension` | `1px` | `1px` | `--a2ui-stroke-width-card-nested` | `A2UiStrokeWidthCardNested` |
| `stroke.width-focus` | `dimension` | `2px` | — | `--a2ui-stroke-width-focus` | `A2UiStrokeWidthFocus` |
| `font.family.base` | `fontFamily` | `["Segoe UI Variable", "Segoe UI", "system-ui", "-apple-system", "Roboto", "Helvetica Neue", "Arial", "sans-serif"]` | — | `--a2ui-font-family-base` | `A2UiFontFamilyBase` |
| `font.family.mono` | `fontFamily` | `["ui-monospace", "SFMono-Regular", "Menlo", "Monaco", "Consolas", "Liberation Mono", "Courier New", "monospace"]` | — | `--a2ui-font-family-mono` | `A2UiFontFamilyMono` |
| `font.size.xs` | `dimension` | `12px` | `13px` | `--a2ui-font-size-xs` | `A2UiFontSizeXs` |
| `font.size.s` | `dimension` | `14px` | `14px` | `--a2ui-font-size-s` | `A2UiFontSizeS` |
| `font.size.m` | `dimension` | `16px` | `16px` | `--a2ui-font-size-m` | `A2UiFontSizeM` |
| `font.size.l` | `dimension` | `20px` | `20px` | `--a2ui-font-size-l` | `A2UiFontSizeL` |
| `font.size.xl` | `dimension` | `24px` | `28px` | `--a2ui-font-size-xl` | `A2UiFontSizeXl` |
| `font.size.2xl` | `dimension` | `28px` | `32px` | `--a2ui-font-size-2xl` | `A2UiFontSize2Xl` |
| `font.weight.regular` | `fontWeight` | `400` | — | `--a2ui-font-weight-regular` | `A2UiFontWeightRegular` |
| `font.weight.medium` | `fontWeight` | `500` | — | `--a2ui-font-weight-medium` | `A2UiFontWeightMedium` |
| `font.weight.semibold` | `fontWeight` | `600` | — | `--a2ui-font-weight-semibold` | `A2UiFontWeightSemibold` |
| `font.weight.bold` | `fontWeight` | `700` | — | `--a2ui-font-weight-bold` | `A2UiFontWeightBold` |
| `font.weight.button` | `fontWeight` | `{font.weight.semibold}` | `{font.weight.medium}` | `--a2ui-font-weight-button` | `A2UiFontWeightButton` |
| `font.lineHeight.heading` | `number` | `1.25` | `1.25` | `--a2ui-font-line-height-heading` | `A2UiFontLineHeightHeading` |
| `font.lineHeight.body` | `number` | `1.5` | `1.5` | `--a2ui-font-line-height-body` | `A2UiFontLineHeightBody` |
| `control.card.padding` | `dimension` | `16px` | `24px` | `--a2ui-control-card-padding` | `A2UiControlCardPadding` |
| `control.button.padding-x` | `dimension` | `16px` | `18px` | `--a2ui-control-button-padding-x` | *(composed into `A2UiControlButtonPadding` `Thickness`)* |
| `control.button.padding-y` | `dimension` | `8px` | `10px` | `--a2ui-control-button-padding-y` | *(composed into `A2UiControlButtonPadding` `Thickness`)* |
| `control.input.padding-x` | `dimension` | `10px` | — | `--a2ui-control-input-padding-x` | *(composed into `A2UiControlInputPadding` `Thickness`)* |
| `control.input.padding-y` | `dimension` | `8px` | — | `--a2ui-control-input-padding-y` | *(composed into `A2UiControlInputPadding` `Thickness`)* |
| `control.modal.padding` | `dimension` | `24px` | `24px` | `--a2ui-control-modal-padding` | `A2UiControlModalPadding` (`Thickness`) |
| `control.divider.spacing` | `dimension` | `12px` | `0px` | `--a2ui-control-divider-spacing` | `A2UiControlDividerSpacing` (`x:Double`) |
| `control.min-height` | `dimension` | `32px` | — | `--a2ui-control-min-height` | `A2UiControlMinHeight` (`x:Double`) |
| `focus.offset` | `dimension` | `2px` | — | `--a2ui-focus-offset` | `A2UiFocusOffset` (`x:Double`) |

Avalonia XAML resource types emitted by `tools/A2Ui.TokenGen`: `CornerRadius` for `A2UiRadius*`; `Thickness` for `A2UiStrokeWidth*`, `A2UiControlCardPadding`, `A2UiControlModalPadding`, and composite `A2UiControlButtonPadding` / `A2UiControlInputPadding` (from `padding-x,padding-y`); `x:Double` for `A2UiSpace*`, `A2UiFontSize*`, `A2UiControlDividerSpacing`, `A2UiControlMinHeight`, `A2UiFocusOffset`, and `A2UiFontLineHeight*`; `FontFamily` for `A2UiFontFamily*`; `FontWeight` for `A2UiFontWeight*`.

---

## 3. Verified WCAG 2.2 AA Contrast Matrix (Pre-Verified)

- **Fluent 2 Light**: `fg.default/bg.canvas` `14.24:1`, `fg.default/bg.surface` `15.52:1`, `fg.default/bg.surface-nested` `13.62:1`, `fg.secondary/bg.surface-nested` `8.82:1`, `fg.muted/bg.surface` `6.69:1`, `fg.muted/bg.canvas` `6.13:1`, `fg.muted/bg.surface-nested` `5.87:1`, `brand.fg/brand.bg` `5.38:1`, `brand.fg/brand.bg-hover` `6.66:1`, `brand.text/bg.surface` `5.38:1`, `brand.text/bg.canvas` `4.94:1`, `brand.text/bg.surface-nested` `4.72:1`, `brand.text/bg.subtle` `4.52:1`, `brand.text-hover/bg.subtle` `5.59:1`, `stroke.input/bg.input` `4.95:1` (req 3.0:1), `danger.fg/danger.bg` `6.07:1`, `danger.text/danger.surface` `7.68:1`, `warning.text/warning.surface` `8.67:1`, `info.text/info.surface` `7.18:1`.
- **Fluent 2 Dark**: `fg.default/bg.canvas` `16.48:1`, `fg.default/bg.surface` `14.55:1`, `fg.default/bg.surface-nested` `12.63:1`, `fg.secondary/bg.surface-nested` `8.69:1`, `fg.muted/bg.canvas` `7.34:1`, `fg.muted/bg.surface` `6.48:1`, `fg.muted/bg.surface-nested` `5.63:1`, `fg.muted/bg.subtle` `5.23:1`, `brand.fg/brand.bg` `6.66:1`, `brand.fg/brand.bg-hover` `5.38:1`, `brand.text/bg.canvas` `6.80:1`, `brand.text/bg.surface` `6.00:1`, `brand.text/bg.surface-nested` `5.21:1`, `brand.text/bg.subtle` `4.84:1`, `brand.text-hover/bg.subtle` `5.53:1`, `stroke.input/bg.input` `4.99:1` (req 3.0:1), `danger.fg/danger.bg` `6.07:1`, `danger.text/danger.surface` `9.50:1`, `danger.border/bg.surface` `6.09:1`, `warning.text/warning.surface` `11.73:1`, `info.text/info.surface` `9.70:1`.
- **Composer Light (nested)**: `fg.default/bg.surface-nested` `15.02:1`, `fg.muted/bg.surface-nested` `5.64:1`, `brand.text/bg.surface-nested` `6.41:1`.
- **Composer Dark (nested)**: `fg.default/bg.surface-nested` `12.94:1`, `fg.muted/bg.surface-nested` `7.92:1`, `brand.text/bg.surface-nested` `7.73:1`.

*(All additional Composer and contrast pairs will be asserted automatically by the WCAG 2.2 AA contrast unit test in `tests/A2Ui.Core.Tests/` and Tier 2 AxeCore scans in `tests/A2Ui.Blazor.E2E.Tests/`.)*

---

## 4. `0.4.0` → `0.5.0` Migration Mapping (Intentional Pre-`1.0` Break)

### Blazor CSS Custom Properties

| `0.4.0` Token | `0.5.0` Token |
|--------------|--------------|
| `--a2ui-color-background` | `--a2ui-color-bg-canvas` |
| `--a2ui-color-on-background` | `--a2ui-color-fg-default` |
| `--a2ui-color-surface` | `--a2ui-color-bg-surface` |
| *(new)* | `--a2ui-color-bg-surface-nested` |
| `--a2ui-color-on-surface` | `--a2ui-color-fg-default` |
| `--a2ui-color-primary` | `--a2ui-color-brand-bg` |
| `--a2ui-color-primary-hover` | `--a2ui-color-brand-bg-hover` |
| `--a2ui-color-primary-light` / `-dark` | *(removed; explicit tokens replace `color-mix`)* |
| `--a2ui-color-on-primary` | `--a2ui-color-brand-fg` |
| `--a2ui-color-accent-text` | `--a2ui-color-brand-text` |
| `--a2ui-color-accent-text-hover` | `--a2ui-color-brand-text-hover` |
| `--a2ui-color-secondary` | `--a2ui-color-bg-subtle` |
| `--a2ui-color-secondary-light` / `-dark` | *(removed)* |
| `--a2ui-color-secondary-hover` | `--a2ui-color-bg-subtle-hover` |
| `--a2ui-color-on-secondary` | `--a2ui-color-fg-default` |
| `--a2ui-color-border` | `--a2ui-color-stroke-default` |
| `--a2ui-card-border` | `--a2ui-stroke-width-card solid var(--a2ui-color-stroke-card)` |
| *(new)* | `--a2ui-color-stroke-card-nested` |
| `--a2ui-textfield-border` | `--a2ui-stroke-width solid var(--a2ui-color-stroke-input)` |
| `--a2ui-textfield-color-border-focus` | `--a2ui-color-stroke-focus` |
| `--a2ui-border-width` | `--a2ui-stroke-width` |
| `--a2ui-border-radius` | `--a2ui-radius-control` |
| `--a2ui-card-border-radius` | `--a2ui-radius-card` |
| `--a2ui-button-border-radius` | `--a2ui-radius-button` |
| `--a2ui-textfield-border-radius` | `--a2ui-radius-input` |
| `--a2ui-modal-border-radius` | `--a2ui-radius-modal` |
| `--a2ui-color-input` | `--a2ui-color-bg-input` |
| `--a2ui-color-on-input` | `--a2ui-color-fg-input` |
| `--a2ui-color-error` | `--a2ui-color-danger-bg` / `--a2ui-color-danger-border` |
| `--a2ui-color-error-hover` | `--a2ui-color-danger-bg-hover` |
| `--a2ui-color-on-error` | `--a2ui-color-danger-fg` |
| `--a2ui-color-error-bg` | `--a2ui-color-danger-surface` |
| `--a2ui-color-error-text` | `--a2ui-color-danger-text` |
| `--a2ui-color-warning` | `--a2ui-color-warning-border` |
| `--a2ui-color-warning-bg` | `--a2ui-color-warning-surface` |
| `--a2ui-color-warning-text` | `--a2ui-color-warning-text` |
| `--a2ui-color-info` | `--a2ui-color-info-border` |
| `--a2ui-color-info-bg` | `--a2ui-color-info-surface` |
| `--a2ui-color-info-text` | `--a2ui-color-info-text` |
| `--a2ui-text-caption-color` | `--a2ui-color-fg-muted` |
| `--a2ui-grid-base` / `--a2ui-spacing-*` | `--a2ui-space-{xs,s,m,l,xl}` |
| `--a2ui-font-family` | `--a2ui-font-family-base` |
| `--a2ui-font-family-monospace` | `--a2ui-font-family-mono` |
| `--a2ui-font-size` / `--a2ui-font-size-*` | `--a2ui-font-size-{xs,s,m,l,xl,2xl}` |
| `--a2ui-line-height-headings` | `--a2ui-font-line-height-heading` |
| `--a2ui-line-height-body` | `--a2ui-font-line-height-body` |
| `--a2ui-button-font-weight` | `--a2ui-font-weight-button` |
| `--a2ui-card-padding` | `--a2ui-control-card-padding` |
| `--a2ui-button-padding` | `--a2ui-control-button-padding-y var(--a2ui-control-button-padding-x)` |
| `--a2ui-textfield-padding` | `--a2ui-control-input-padding-y var(--a2ui-control-input-padding-x)` |
| `--a2ui-modal-padding` | `--a2ui-control-modal-padding` |
| `--a2ui-divider-spacing` | `--a2ui-control-divider-spacing` |
| `--a2ui-control-min-height` | `--a2ui-control-min-height` |
| `--a2ui-focus-ring` | `var(--a2ui-stroke-width-focus) solid var(--a2ui-color-stroke-focus)` |
| `--a2ui-focus-offset` | `--a2ui-focus-offset` |
| `--a2ui-card-box-shadow` | `0 2px 4px var(--a2ui-color-shadow-card)` |
| `--a2ui-modal-box-shadow` | `0 10px 25px var(--a2ui-color-shadow-modal)` |
| `--a2ui-modal-backdrop-bg` | `--a2ui-color-overlay-backdrop` |

### Avalonia Resource Keys

| `0.4.0` Key | `0.5.0` Key |
|------------|------------|
| `A2UiColorBackgroundBrush` | `A2UiColorBgCanvasBrush` |
| `A2UiColorOnBackgroundBrush` | `A2UiColorFgDefaultBrush` |
| `A2UiColorSurfaceBrush` | `A2UiColorBgSurfaceBrush` |
| *(new)* | `A2UiColorBgSurfaceNestedBrush` |
| `A2UiColorOnSurfaceBrush` | `A2UiColorFgDefaultBrush` |
| `A2UiColorPrimaryBrush` | `A2UiColorBrandBgBrush` |
| `A2UiColorPrimaryHoverBrush` | `A2UiColorBrandBgHoverBrush` |
| `A2UiColorOnPrimaryBrush` | `A2UiColorBrandFgBrush` |
| `A2UiColorAccentTextBrush` | `A2UiColorBrandTextBrush` |
| `A2UiColorSecondaryBrush` | `A2UiColorBgSubtleBrush` |
| `A2UiColorSecondaryHoverBrush` | `A2UiColorBgSubtleHoverBrush` |
| `A2UiColorOnSecondaryBrush` | `A2UiColorFgDefaultBrush` |
| `A2UiColorBorderBrush` | `A2UiColorStrokeDefaultBrush` |
| `A2UiCardBorderBrush` | `A2UiColorStrokeCardBrush` |
| *(new)* | `A2UiColorStrokeCardNestedBrush` |
| `A2UiColorInputBrush` | `A2UiColorBgInputBrush` |
| `A2UiColorOnInputBrush` | `A2UiColorFgInputBrush` |
| `A2UiTextFieldBorderBrush` | `A2UiColorStrokeInputBrush` |
| `A2UiTextFieldBorderFocusBrush` | `A2UiColorStrokeFocusBrush` |
| `A2UiColorErrorBrush` | `A2UiColorDangerBgBrush` / `A2UiColorDangerBorderBrush` |
| `A2UiColorErrorHoverBrush` | `A2UiColorDangerBgHoverBrush` |
| `A2UiColorOnErrorBrush` | `A2UiColorDangerFgBrush` |
| `A2UiColorWarningBrush` | `A2UiColorWarningTextBrush` / `A2UiColorWarningBorderBrush` |
| `A2UiColorInfoBrush` | `A2UiColorInfoTextBrush` / `A2UiColorInfoBorderBrush` |
| `A2UiTextCaptionBrush` | `A2UiColorFgMutedBrush` |
| `A2UiMonospaceFontFamily` | `A2UiFontFamilyMono` *(C# lookup in `AvaloniaMarkdownHelper.cs` + XML doc in `A2UiAvaloniaOptions.cs`)* |
| `A2UiFontSize{Xs,S,M,L,Xl,2Xl}` | `A2UiFontSize{Xs,S,M,L,Xl,2Xl}` *(values updated to Fluent 2)* |
| `A2UiBorderRadius` | `A2UiRadiusControl` |
| `A2UiBorderThickness` | `A2UiStrokeWidth` |
| `A2UiCardCornerRadius` | `A2UiRadiusCard` |
| `A2UiCardBorderThickness` | `A2UiStrokeWidthCard` |
| *(new)* | `A2UiStrokeWidthCardNested` |
| `A2UiCardPadding` | `A2UiControlCardPadding` |
| `A2UiButtonCornerRadius` | `A2UiRadiusButton` |
| `A2UiButtonPadding` | `A2UiControlButtonPadding` (`Thickness`, composed from `control.button.padding-x` & `padding-y`) |
| `A2UiButtonFontWeight` | `A2UiFontWeightButton` |
| `A2UiTextFieldCornerRadius` | `A2UiRadiusInput` |
| `A2UiTextFieldPadding` | `A2UiControlInputPadding` (`Thickness`, composed from `control.input.padding-x` & `padding-y`) |
| `A2UiModalCornerRadius` | `A2UiRadiusModal` |
| `A2UiModalPadding` | `A2UiControlModalPadding` |
