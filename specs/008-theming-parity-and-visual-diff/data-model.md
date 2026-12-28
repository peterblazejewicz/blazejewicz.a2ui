# Data Model: Theming Parity, Token-Driven Tests, and Cached Visual Diff

**Feature**: `008-theming-parity-and-visual-diff` | **Date**: 2026-12-28 | **Spec**: [spec.md](spec.md)

---

## 1. Design Token Catalog & Parity Map

Source-of-truth W3C DTCG `2025.10` documents under `tokens/`:

| Source Document | Role | Token Count | Notes |
|---|---|---|---|
| `tokens/fluent2.tokens.json` | Base | 74 (35 mode-aware colors, 39 mode-invariant) | Canonical Fluent 2 theme |
| `tokens/composer.tokens.json` | Overlay | Sparse override subset | Overrides selected Fluent 2 paths for Composer parity |

Emitted artifact inventory after Milestone 8:

| Artifact Path | Emitted Keys | Wired Keys | Allowlisted Unused | Omitted (CSS-Only) |
|---|---|---|---|---|
| `src/A2Ui.Blazor/wwwroot/css/a2ui-tokens.css` | 74 | 72 | 2 | 0 |
| `src/A2Ui.Blazor/wwwroot/css/a2ui-composer.css` | Sparse overlay | — | — | 0 |
| `src/A2Ui.Avalonia/Themes/A2UiTokens.axaml` | 70 | 60 | 10 | 2 (`font.lineHeight.heading`, `font.lineHeight.body`) |
| `src/A2Ui.Avalonia/Themes/A2UiComposerTokens.axaml` | 44 | — | — | 2 (`font.lineHeight.heading`, `font.lineHeight.body`) |

**Validation / invariant rules**:
- `ResolvedToken.AvaloniaKey` remains non-null in `TokenModel` (`DesignTokenTests.cs:167` preserved); omission happens strictly during `TokenEmitters.EmitAvalonia`.
- Arithmetic closure: `72` baseline Avalonia keys − `2` omitted CSS-only line-height keys = `70` emitted Avalonia keys (`47` baseline wired + `13` newly wired = `60` wired + `10` allowlisted).

---

## 2. Renderer Token Allowlist

Explicit, documented allowlist enforced by the Tier 0 unused-token invariant test:

### Avalonia (`A2UiTokens.axaml`, 10 emitted keys)

| Key | Category | Reason |
|---|---|---|
| `A2UiColorShadowCardBrush` | Type / architecture trap | Emitted as `SolidColorBrush`; Avalonia elevation requires `BoxShadows`. |
| `A2UiColorShadowModalBrush` | Type / architecture trap | Emitted as `SolidColorBrush`; Avalonia elevation requires `BoxShadows`. |
| `A2UiColorOverlayBackdropBrush` | Type / architecture trap | Avalonia `Modal` renders via `Popup`, not a full-viewport backdrop overlay. |
| `A2UiFontFamilyBase` | Host-delegated | Must not clobber host typography (including bundled `Inter` on Avalonia WASM). |
| `A2UiStrokeWidthFocus` | Host-delegated | Delegated to native Avalonia host theme `FocusAdorner`. |
| `A2UiFocusOffset` | Host-delegated | Delegated to native Avalonia host theme `FocusAdorner`. |
| `A2UiSpaceXl` | Palette / scale reserve | Reserved spacing scale step (`24px`). |
| `A2UiColorFgSecondaryBrush` | Palette reserve | Secondary foreground token reserved for custom catalogs/hosts. |
| `A2UiFontWeightMedium` | Weight reserve | Intermediate weight referenced by alias (`Composer` `font.weight.button`). |
| `A2UiFontWeightRegular` | Weight reserve | Baseline weight inherited from host theme. |

### Blazor CSS (`a2ui-tokens.css`, 2 keys)

| Property | Category | Reason |
|---|---|---|
| `--a2ui-color-fg-secondary` | Palette reserve | Declared/overridden in Composer overlay; reserved for custom catalogs/hosts. |
| `--a2ui-space-xl` | Palette / scale reserve | Reserved spacing scale step (`24px`). |

### Omitted from Avalonia XAML (2 CSS-only paths)

| DTCG Path | Blazor CSS Property | Reason |
|---|---|---|
| `font.lineHeight.heading` | `--a2ui-font-line-height-heading` | Unitless CSS multiplier (`1.25`); Avalonia `TextBlock.LineHeight` uses DIPs and defaults to `NaN` (`Auto`) matching `Avalonia.Themes.Fluent2`. |
| `font.lineHeight.body` | `--a2ui-font-line-height-body` | Unitless CSS multiplier (`1.5`); Avalonia `TextBlock.LineHeight` uses DIPs and defaults to `NaN` (`Auto`) matching `Avalonia.Themes.Fluent2`. |

**Invariant**: Every emitted token in `a2ui-tokens.css` and `A2UiTokens.axaml` MUST either appear in at least one non-token file under its renderer's `src/` tree OR appear in that renderer's explicit allowlist. Stale allowlist entries (keys that are now wired or no longer emitted) MUST also fail the test.

---

## 3. Theme Showcase Matrix (`ThemeShowcaseMatrix`)

Shared deterministic payload registry in `samples/A2Ui.Gallery.Shared/VisualShowcase/ThemeShowcaseMatrix.cs`:

| Scenario ID | Payload Source | Controls Covered |
|---|---|---|
| `kitchen-sink` | `GalleryKitchenSink.CreateBasicCatalogMessages()` | All 18 Basic Catalog `v1` components (static data; `example.com` video intercepted in Playwright) |
| `nested-cards` | `ThemeShowcaseMatrix.NestedCardsMessages` | 3-level nested `Card` alternation (`surface` → `surface-nested` → `surface`) with `Text` |
| `button-variants` | `ThemeShowcaseMatrix.ButtonVariantsMessages` | `default`, `primary`, `borderless`, and `danger` `Button` variants in a `Row` |
| `validation-callouts` | `ThemeShowcaseMatrix.ValidationCalloutsMessages` | `TextField`s with `error`, `warning`, and `info` `@checks` callouts |

**Matrix dimensions**:
- **Avalonia** (`tests/A2Ui.Avalonia.VisualTests/`): `4` scenarios × `2` host themes (`fluent`, `fluent2`) × `2` presets (`fluent2`, `composer`) × `2` modes (`light`, `dark`) = **32 PNGs**
- **Blazor** (`tests/A2Ui.Blazor.E2E.Tests/`): `4` scenarios × `1` host (`web`) × `2` presets (`fluent2`, `composer`) × `2` modes (`light`, `dark`) = **16 PNGs**
- **Total**: **48 PNGs** (`1024×900` viewport/window baseline, `DeviceScaleFactor = 1`, `ReducedMotion.Reduce`).

**File naming invariant**:
`<renderer>-<host>-<preset>-<mode>-<scenario>.png`
(e.g., `avalonia-fluent2-composer-dark-validation-callouts.png`, `blazor-web-fluent2-light-kitchen-sink.png`).

---

## 4. Visual Diff Cache & Report Model

### Local cache layout (gitignored `/.visual-cache/`)

```text
.visual-cache/
├── worktree/                        # Single warm reusable detached git worktree at base commit
├── <baseSha7>/
│   ├── avalonia/
│   │   ├── avalonia-fluent-*.png
│   │   └── .complete                # Written only after all expected scenarios finish cleanly
│   └── blazor/
│       ├── blazor-web-*.png
│       └── .complete
├── current/                         # Working-tree "after" captures (overwritten each run)
│   ├── avalonia/
│   └── blazor/
└── report/
    └── index.html                   # Self-contained HTML report (base64-embedded PNGs)
```

### `VisualDiffEntry` (`tools/A2Ui.VisualDiff`)

| Field | Type | Description |
|---|---|---|
| `ScenarioId` | `string` | File stem without `.png` (`<renderer>-<host>-<preset>-<mode>-<scenario>`). |
| `Renderer` | `string` | `avalonia` or `blazor`. |
| `BeforeWidth` / `BeforeHeight` | `int` | Base PNG dimensions in pixels (`0` if missing). |
| `AfterWidth` / `AfterHeight` | `int` | Working-tree PNG dimensions in pixels (`0` if missing). |
| `DimensionMismatch` | `bool` | `true` when `Before` and `After` dimensions differ. |
| `TotalPixels` | `long` | `max(BeforeWidth, AfterWidth) * max(BeforeHeight, AfterHeight)`. |
| `ChangedPixels` | `long` | Count of pixels where any RGBA channel differs (or out-of-bounds due to size mismatch / missing image). |
| `ChangedPercent` | `double` | `TotalPixels == 0 ? 0.0 : (ChangedPixels * 100.0) / TotalPixels` formatted to `F2`. |
| `BeforeDataUri` | `string` | Base64 PNG data URI (empty if missing). |
| `AfterDataUri` | `string` | Base64 PNG data URI (empty if missing). |
| `HeatmapDataUri` | `string` | Base64 PNG data URI (dimmed grayscale baseline + magenta/red changed pixels). |

**State / validation rules**:
- `tools/A2Ui.VisualDiff` returns exit `2` if zero scenario IDs match `--filter` across `--before` and `--after`.
- `tools/A2Ui.VisualDiff` returns exit `0` when the report is written cleanly (even if `ChangedPixels > 0`), or exit `1` when `--fail-on-diff` is supplied and any entry has `ChangedPixels > 0`.
- Zero PNG files are ever committed to git (`/.visual-cache/` is in `.gitignore`).

---

## 5. Lock-Step Release Train (`0.7.0`)

| Train | Packages | `<LockStepTrain>` | `0.6.0` Baseline | `0.7.0` Target |
|---|---|---|---|---|
| `lock-step:a2ui` | `Blazejewicz.AgUi.Protocol`, `Blazejewicz.A2Ui.Core`, `Blazejewicz.A2Ui.AgUi`, `Blazejewicz.A2Ui.Avalonia`, `Blazejewicz.A2Ui.Blazor` | `a2ui` | `0.6.0` (`Directory.Build.props:10`) | `0.7.0` (`Directory.Build.props:10`) |
| Independent preview | `Blazejewicz.A2Ui.Composer`, `Blazejewicz.A2Ui.Composer.Blazor`, `Blazejewicz.A2Ui.Composer.Avalonia` | *(none)* | `0.2.0-preview.1` (per-`.csproj`) | `0.2.0-preview.1` *(unchanged)* |

**Verification**: `tools/pack.ps1` / `tools/pack.sh` and `tools/assemble-pages.ps1` / `tools/assemble-pages.sh` read `<VersionPrefix>` dynamically from `Directory.Build.props`. Human-facing docs (`README.md:11-13`, `docs/getting-started.md:11-13`, `CHANGELOG.md`) are updated to `0.7.0`.
