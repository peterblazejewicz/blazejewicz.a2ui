# Implementation Plan: Visual Design Parity and Theme Alignment

**Branch**: `feat/milestone-009` | **Date**: 2026-12-29 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `/specs/009-visual-design-parity-and-theme-alignment/spec.md`

## Summary

Bring `Blazejewicz.A2Ui.Blazor` and `Blazejewicz.A2Ui.Avalonia` to structural and visual parity with each other and with upstream A2UI Composer Angular/React Basic Catalog layouts under both Fluent 2 and Composer presets (Light & Dark), while preserving the three already-committed pre-`009` surgical hotfixes (`0d2ff61` `BLZ-1` dark-mode SVG icon fill, `15ada2d` `AVR-6` `A2UiComposerHost` resize ratchet, `8e6a4a6` `AVR-2` inline base64 summary + `AudioPlayer.description`). The plan reconciles all Blazor CSS class-name mismatches and layout defects inside `@layer a2ui.base`, scopes Avalonia `FluentTheme`/`Fluent2Theme` `12.2.2` template-part overrides strictly inside `a2ui|A2UiSurface` (fixing `Button.accent`, foreground inheritance, `:disabled` dimming, `CalendarDatePicker`/`TimePicker` template leakage, `Separator` visibility, `TabControl`, and weighted `Grid` spacing), aligns `DateTimeInput` (`enableDate`/`enableTime` defaulting to `false`/`false` per `catalog.json`, split side-by-side inputs when both enabled) and orthogonal `ChoicePicker` controls (`RadioButton` / plain `CheckBox` / chips + filter `TextBox`), adds Avalonia block-level Markdown, `Image.variant` sizing/circular avatar clip, and compact styled `Video`/`AudioPlayer` cards with `IA2UiImageLoader`-backed `posterUrl` thumbnails, expands `ThemeShowcaseMatrix` from 4 to 10 scenarios (`120` PNG captures), updates `docs/theming.md`/`CHANGELOG.md`, and advances `lock-step:a2ui` from `0.7.0` to `0.8.0` (preview Composer packages staying independent at `0.2.0-preview.1`), backed by a two-suite transitive blind behavioral parity proof (`Upstream Angular ≡ Blazor` in Layer 4 via `tools/verify-behavioral-parity.mjs` + `Blazor ≡ Avalonia` in Tier 1/2 via `BasicCatalogBehavioralParityContractSuite`, both reading `tests/A2Ui.Renderer.ContractTests/Behaviors/basic-catalog-behaviors.json`).

## Technical Context

**Language/Version**: C# 14 on `.NET 10` LTS (`net10.0`, `net10.0-browser` for `samples/A2Ui.Avalonia.Composer.Host`), built with `.NET SDK 11.0.101` (`global.json`, `rollForward: latestMinor`)

**Primary Dependencies**: Avalonia `12.2.2` (`Avalonia.Themes.Fluent` & `Avalonia.Themes.Fluent2` strictly in tests/samples only — zero `Avalonia.Themes.*` in `src/`), `SkiaSharp` `3.119.4`, ASP.NET Core / Blazor `10.0.16`, `Microsoft.Extensions.*` `10.0.14` (`DependencyInjection` `10.0.16`), `AGUI.Abstractions` `1.0.1`, `A2A.V0_3` `1.0.0-preview4` (CPM via `Directory.Packages.props`; zero new packages required)

**Storage**: N/A (in-memory surface/data model state; local gitignored `.visual-cache/` for before/after PNG diffs)

**Testing**: xUnit v3 (`3.2.2`) on Microsoft Testing Platform (MTP), `bunit` `2.15.2`, `Avalonia.Headless.XUnit` `12.2.2`, `Microsoft.Playwright` `1.66.1`, `Deque.AxeCore.Playwright` `4.14.0`, `YamlDotNet` `18.1.2`

**Target Platform**: Cross-platform desktop (`net10.0`), ASP.NET Core server/WASM (`net10.0`), and standalone browser WebAssembly (`net10.0` / `net10.0-browser`)

**Project Type**: Multi-package .NET SDK library suite (`A2Ui.slnx`: 28 projects; `A2Ui.Wasm.slnx`: 14 projects)

**Performance Goals**: Zero runtime regression in Tier 0/1 unit tests; repeat single-renderer `tools/visual-diff` runs stay `<= 15 seconds` against warm worktree cache (Milestone `008` baseline)

**Constraints**: Strict Blazor CSP (`style-src 'self'`, zero `MarkupString`, zero inline `style="..."`, zero `.razor.css`); `<IsAotCompatible>true</IsAotCompatible>` and `<SupportedPlatform Include="browser" />` on all 8 `src/` libraries; zero `#if BROWSER` divergence in shared rendering; zero `AgUi.Protocol` dependency in renderers; zero `Avalonia.Themes.*` in `src/`; `TreatWarningsAsErrors=true` in `Release`/`CI`; Layer 3 WASM Brotli budgets `< 2,240,049` B (Blazor) and `< 5,423,711` B (Avalonia); Pages Gzip budgets `<= 2,936,012` / `3,145,728` / `7,864,320` B; `UnusedTokenInvariantTests` counts (`67` Avalonia = `57` wired + `10` allowlisted, Composer `41`; `71` Blazor = `69` wired + `2` allowlisted) and `DesignTokenContrastTests` (`76` WCAG 2.2 AA pairs) after removing non-standard `color.danger.bg`/`bg-hover`/`fg`

**Scale/Scope**: 10 visual showcase scenarios (`80` Avalonia + `40` Blazor = `120` PNG captures), 18 Basic Catalog `v1` controls across both renderers, 5 `lock-step:a2ui` packages bumped `0.7.0` → `0.8.0` (3 preview Composer packages unchanged at `0.2.0-preview.1`)

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

### Pre-Phase 0 Gate

| Principle | Status | Verification |
| :--- | :---: | :--- |
| **I. Upstream Protocol Authority** | PASS | Zero edits under `specification/`, `catalogs/basic/v1/`, or `conformance/`. `DateTimeInput` defaults align *toward* `catalog.json` (`false`/`false`). Non-standard `"danger"` button variant and its 3 tokens are removed in `0.8.0` (strict `default`/`primary`/`borderless` + safe custom-variant passthrough); `tests/composer-pin.json` unchanged. |
| **II. Renderer-Agnostic Core, AOT & Browser Portability** | PASS | Zero new `AgUi.Protocol` deps, zero `#if BROWSER` in shared rendering, zero `Avalonia.Themes.*` in `src/`, all 8 `src/` libs keep `IsAotCompatible` + `SupportedPlatform Include="browser"`. |
| **III. Test-First & Cross-Renderer Verification** | PASS | Failing tests first per vertical slice across `A2Ui.Blazor.Tests`, `A2Ui.Avalonia.Tests`, `A2Ui.Avalonia.VisualTests`, `A2Ui.Renderer.ContractTests` (`BasicCatalogBehavioralParityContractSuite`, Node-free), `A2Ui.Blazor.E2E.Tests`, and `A2Ui.Wasm.E2E.Tests`. Layer 4 `tools/verify-behavioral-parity.mjs` keeps Node/Playwright strictly outside Tier 0/1/2. |
| **IV. Security, Strict CSP & Input Safety** | PASS | Zero `MarkupString`, zero inline `style=`, zero `.razor.css`; `MediaUrlPolicy` + `IA2UiImageLoader` govern `Video.posterUrl`; `MarkdownSubsetParser` link/image stripping preserved. |
| **V. Simplicity, YAGNI & Package Train Discipline** | PASS | Zero new packages or projects; reuses `IA2UiImageLoader`, `A2UiSpacing`, `CheckHelper`, and `tools/visual-diff`; `lock-step:a2ui` `0.8.0` vs. `A2Ui.Composer*` `0.2.0-preview.1` respected. |
| **VI. Observability & Public API Hygiene** | PASS | Zero new metric cardinality; `VideoCatalogEntry` ctor uses backward-compatible optional params with full XML docs under `GenerateDocumentationFile=true` and zero warnings in `Release`/`CI`. |

### Post-Phase 1 Gate

| Principle | Status | Notes |
| :--- | :---: | :--- |
| **I. Upstream Protocol Authority** | PASS | Contracts verify `DateTimeInput` `false`/`false` defaults, `Image.variant` `mediumFeature` default, removal of non-standard `"danger"` button tokens, and safe custom-variant passthrough. |
| **II. Renderer-Agnostic Core, AOT & Browser Portability** | PASS | Template-part overrides live strictly in `A2UiDefaultStyles.axaml` under `a2ui|A2UiSurface` with `{DynamicResource}` and zero theme package references. |
| **III. Test-First & Cross-Renderer Verification** | PASS | All 3 test drivers (`BlazorBunitTestDriver`, `PlaywrightRendererTestDriver`, `AvaloniaHeadlessTestDriver`) and 18+ existing test files audited in `research.md` R8. |
| **IV. Security, Strict CSP & Input Safety** | PASS | CSS reconciliation stays inside `@layer a2ui.base`; dual `DateTimeInput` uses `role="group"` + `aria-label` for WCAG 2.2 AA. |
| **V. Simplicity, YAGNI & Package Train Discipline** | PASS | No new `VisualAuditRunner` project added; `InlineUIContainer` fallback documented; `VideoCatalogEntry` reuses existing `IA2UiImageLoader`. |
| **VI. Observability & Public API Hygiene** | PASS | Optional `VideoCatalogEntry` logger reuses existing `MediaLog` pattern; XML docs updated on `DateTimeInputComponent.EnableDate` and `DateTimeInputCatalogEntry`. |

## Project Structure

### Documentation (this feature)

```text
specs/009-visual-design-parity-and-theme-alignment/
├── spec.md                                   # Feature spec (9 clarifications resolved)
├── plan.md                                   # This file
├── research.md                               # Phase 0 decisions R1–R10
├── data-model.md                             # Phase 1 mapping tables & matrices
├── quickstart.md                             # Phase 1 runnable validation guide
├── checklists/
│   └── requirements.md                       # Spec quality checklist (16/16 passing)
├── contracts/
│   ├── blazor-css-and-controls.md            # Blazor CSS/DOM & driver contracts
│   ├── avalonia-theming-and-controls.md      # Avalonia XAML/control & driver contracts
│   └── behavioral-parity-suites.md           # Shared JSON corpus & two-suite blind parity contract
└── tasks.md                                  # Phase 2 output (/speckit-tasks — not created here)
```

### Source Code (repository root — files modified or verified in Milestone `009`)

```text
Directory.Build.props                                          # Bump lock-step:a2ui VersionPrefix 0.7.0 -> 0.8.0
CHANGELOG.md                                                   # Record 0.8.0
docs/theming.md                                                # Document fonts/caption/emoji, scoped theme keys, danger removal & custom-variant passthrough

tokens/
├── fluent2.tokens.json                                        # Remove color.danger.bg/bg-hover/fg (74 -> 71)
└── composer.tokens.json                                       # Remove color.danger.bg/bg-hover/fg (44 -> 41)

src/
├── A2Ui.Core/
│   └── Components/DateTimeInputComponent.cs                   # Update stale XML doc (default false)
├── A2Ui.Blazor/
│   ├── wwwroot/css/a2ui-default.css                           # Reconcile BLZ-2..BLZ-9 + Slider (preserve BLZ-1 svg.a2ui-icon)
│   └── Components/Catalog/
│       ├── A2UiTextField.razor                                # Keep a2ui-textfield class
│       ├── A2UiDateTimeInput.razor                            # false/false defaults + side-by-side date+time inputs
│       ├── A2UiChoicePicker.razor                             # Verify classes align with CSS
│       ├── A2UiAudioPlayer.razor                              # Move figcaption above audio controls
│       ├── A2UiButton.razor                                   # Wrap button + validation callout vertically
│       ├── A2UiCheckBox.razor                                 # Wrap checkbox + validation callout vertically
│       ├── A2UiModal.razor                                    # Top-right close alignment (keep a2ui-modal-close)
│       ├── A2UiImage.razor                                    # Default omitted/unrecognized variant to mediumFeature per catalog.json
│       └── A2UiSlider.razor                                   # Header row + live right-aligned numeric <output>
├── A2Ui.Avalonia/
│   ├── Themes/
│   │   ├── A2UiDefaultStyles.axaml                            # A2UiSurface, Button/PART_ContentPresenter, TextBlock.Body, Separator, Tabs, scoped native controls, CalendarDatePicker/TimePicker resets, TextBox placeholder/invalid, Heading1-5/InlineCode, Weighted Grid spacing
│   │   └── A2UiComposerStyles.axaml                           # Verify harmony with A2UiDefaultStyles
│   └── Catalog/
│       ├── CatalogRegistry.cs                                 # Pass imageLoader & loggerFactory to VideoCatalogEntry
│       └── Entries/
│           ├── ButtonCatalogEntry.cs                          # CheckHelper below-button callout (keep IsEnabled)
│           ├── CheckHelper.cs                                 # Label-aware wrapper + invalid class toggling
│           ├── DisplayCatalogEntries.cs                       # Divider ClearValue; Video/Audio styled cards + posterUrl
│           ├── InputCatalogEntries.cs                         # Stacked labels, false/false DateTimeInput + 2-col Grid, orthogonal ChoicePicker, Slider header readout
│           ├── LayoutCatalogEntries.cs                        # A2UiWeightedRow / A2UiWeightedColumn classes
│           ├── MediaCatalogEntries.cs                         # Image.variant sizing + circular avatar EllipseGeometry clip
│           ├── AvaloniaMarkdownHelper.cs                      # Multi-block StackPanel + headings/bullets/inline code pill
│           └── TextCatalogEntry.cs                            # Support multi-block Markdown container
└── A2Ui.Composer.Avalonia/
    └── Controls/A2UiComposerHost.cs                           # Preserve committed 15ada2d fix (regression verified)

samples/
└── A2Ui.Gallery.Shared/
    ├── KitchenSink/GalleryKitchenSink.cs                      # Replace 1x1 PNG with multi-pixel placeholder PNG
    └── VisualShowcase/ThemeShowcaseMatrix.cs                  # Expand 4 -> 10 focused scenarios

tools/
└── verify-behavioral-parity.mjs                               # Layer 4 blind ARIA/USER_ACTION runner (Upstream Angular vs Blazor WASM)

.github/workflows/
└── composer-nightly.yml                                       # Wire Suite 1 behavioral parity step

tests/
├── A2Ui.Core.Tests/
│   ├── DesignTokenTests.cs                                    # Update counts (71/67/41)
│   ├── DesignTokenContrastTests.cs                            # Update counts (76 WCAG pairs)
│   ├── DesignTokenTestHelperTests.cs                          # Update hardcoded 4-scenario ID check -> 10 & 3 button variants
│   ├── ArchitectureInvariantTests.cs                          # Gate check (read-only)
│   └── UnusedTokenInvariantTests.cs                           # Gate check (67/57+10, 71/69+2)
├── A2Ui.Renderer.ContractTests/
│   ├── Behaviors/basic-catalog-behaviors.json                 # Shared declarative corpus (Suite 1 + Suite 2)
│   ├── Contracts/IA2UiRendererTestDriver.cs                   # Add FilterChoicesAsync
│   └── Suites/
│       ├── BasicControlsContractSuite.cs                      # Existing 15-case suite
│       └── BasicCatalogBehavioralParityContractSuite.cs       # Suite 2 blind runner (Blazor vs Avalonia, Node-free)
├── A2Ui.Blazor.Tests/
│   └── Contract/BlazorBunitTestDriver.cs                      # Combine/split dual date+time inputs
├── A2Ui.Blazor.E2E.Tests/
│   ├── Drivers/PlaywrightRendererTestDriver.cs                # Combine/split dual date+time inputs
│   └── Suites/
│       ├── CspAndAccessibilityAxeE2eTests.cs                  # Expanded US1 style/layout/AxeCore checks
│       └── ThemeShowcaseCaptureE2eTests.cs                    # Auto-scales 16 -> 40 PNGs (update XML doc)
├── A2Ui.Avalonia.Tests/                                       # Update audited tests (see research.md R8)
├── A2Ui.Avalonia.VisualTests/
│   └── ThemeShowcaseCaptureTests.cs                           # Auto-scales 32 -> 80 PNGs + pixel assertions
├── A2Ui.Composer.Tests/                                       # Regression check for 15ada2d
└── A2Ui.Wasm.E2E.Tests/
    └── Fixtures/ComposerE2ePayloads.cs                        # Add explicit enableDate:true on dt1
```

**Structure Decision**: Reuse the existing multi-package layout (`A2Ui.slnx` and `A2Ui.Wasm.slnx`) with zero new projects and zero new NuGet packages.

## Implementation Phases Overview

1. **Phase 1 — Setup**: Update stale `DateTimeInputComponent.cs` XML doc (`default false`), set explicit `"enableDate": true` on `dt1` in `ComposerE2ePayloads.cs`, and remove non-standard `color.danger.bg`/`bg-hover`/`fg` tokens across `tokens/*.tokens.json`, regenerated token files, styles, and token/contrast tests (`71`/`69+2`, `67`/`57+10`, `41`, `76` WCAG pairs).
2. **Phase 2 — Foundational (Expanded Visual Matrix & Shared Blind Behavioral Harness)**: Replace `1×1` PNG in `GalleryKitchenSink.cs`, expand `ThemeShowcaseMatrix.cs` to 10 scenarios (`120` PNGs), update `DesignTokenTestHelperTests.cs` + `ThemeShowcaseCaptureE2eTests.cs` XML doc, and scaffold `basic-catalog-behaviors.json`, `IRenderedSurfaceHandle.FilterChoicesAsync`, and `BasicCatalogBehavioralParityContractSuite` across all 3 drivers.
3. **Phase 3 — `US1`: Blazor CSS & Control Composition Fixes**: Reconcile `a2ui-default.css` and 9 Razor components (`BLZ-2`–`BLZ-9`, `Slider` readout/track, `DateTimeInput` `false`/`false` + side-by-side inputs, `A2UiImage.razor` `mediumFeature` default), update `BlazorBunitTestDriver` + `PlaywrightRendererTestDriver`, expand `CspAndAccessibilityAxeE2eTests` / bUnit tests, and add Layer 4 `tools/verify-behavioral-parity.mjs` + `.github/workflows/composer-nightly.yml` wiring (`Upstream Angular ⇔ Blazor WASM`).
4. **Phase 4 — `US2`: Avalonia Dual Host-Theme Fidelity (`FluentTheme` & `Fluent2Theme`)**: Update `A2UiDefaultStyles.axaml`, `DividerCatalogEntry`, and `LayoutCatalogEntries` (`A2UiSurface`, `Button.accent`/`PART_ContentPresenter`, `TextBlock.Body`, `Button:disabled`, `Separator`, `TabControl`/`TabItem`, scoped native controls, `CalendarDatePicker`/`TimePicker` template resets, weighted `Grid` spacing), plus visual pixel assertions and host-isolation test.
5. **Phase 5 — `US3`: Avalonia Form Anatomy & Control-Kind Parity**: Update `CheckHelper`, `ButtonCatalogEntry` below-button checks, `InputCatalogEntries` (`TextField` stacked label + placeholder foreground + `.invalid`, `DateTimeInput` `false`/`false` + 2-col `Grid`, orthogonal `ChoicePicker` with filter `TextBox`, `Slider` header readout), and audited Avalonia/contract tests.
6. **Phase 6 — `US4`: Avalonia Block-Level Markdown, `Image.variant`, & Styled Safe Media**: Update `AvaloniaMarkdownHelper`, `TextCatalogEntry`, `MediaCatalogEntries` (`Image.variant` + circular `avatar` clip), `DisplayCatalogEntries` (compact styled cards + `VideoCatalogEntry` `posterUrl` via `IA2UiImageLoader`), and `CatalogRegistry.CreateDefault`.
7. **Phase 7 — `US5`: Documentation & `0.8.0` Lock-Step Release Readiness**: Bump `Directory.Build.props` to `0.8.0` (preview Composer packages remaining at `0.2.0-preview.1`) and update `docs/theming.md`, `CHANGELOG.md`, and `AGENTS.md` (if live facts changed).
8. **Phase 8 — Polish & Cross-Cutting Concerns**: Run full `tools/verify.{ps1,sh} -E2E -Visual -Wasm` (executing Suite 2 blindly across Avalonia headless and Blazor bUnit), Suite 1 (`node tools/verify-behavioral-parity.mjs` against `.composer-src` Upstream Angular + published Blazor WASM + Avalonia WASM), `tools/visual-diff.{ps1,sh}` (`0.00%` unchanged / `> 0%` single-token tweak), untracked local 4-way visual audit refresh in `.visual-cache/audit/`, cleanup, and final `cupid:review`.

## Complexity Tracking

No constitution violations — zero new projects, zero new NuGet packages, zero `Avalonia.Themes.*` dependencies on shipped libraries, zero upstream edits, and zero package-train boundary exceptions.
