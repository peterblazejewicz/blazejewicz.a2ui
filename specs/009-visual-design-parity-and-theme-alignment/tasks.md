---

description: "Task list for Milestone 9: Visual Design Parity and Theme Alignment"
---

# Tasks: Visual Design Parity and Theme Alignment

**Input**: Design documents from `/specs/009-visual-design-parity-and-theme-alignment/`

**Prerequisites**: [plan.md](plan.md), [spec.md](spec.md), [research.md](research.md), [data-model.md](data-model.md), [contracts/](contracts/), [quickstart.md](quickstart.md)

**Tests**: Tests are MANDATORY for protocol, adapter, validation, security, renderer contract, and visual parity changes (`.specify/memory/constitution.md`, Principle III). Write failing tests FIRST before production implementation. Cross-renderer behavioral parity uses one shared declarative corpus (`tests/A2Ui.Renderer.ContractTests/Behaviors/basic-catalog-behaviors.json`) driving **Suite 1** (Layer 4, Node + Playwright: Upstream Angular ⇔ Blazor WASM) and **Suite 2** (Tier 1/2, pure `.NET`, Node-free: Blazor ⇔ Avalonia).

**Organization**: Tasks are grouped into standalone vertical slices (Setup + Foundational, each User Story P1–P5, and Polish). Each slice ends with a verification gate, a fresh-context review gate (`code-reviewer` running `code-review-and-quality`), and an explicit-path auto-commit before the next slice begins. Up to 3 parallel subagents may run concurrently on disjoint `[P]` tasks.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies on incomplete tasks)
- **[Story]**: Which user story this task belongs to (`US1`–`US5`; omitted on Setup, Foundational, and Polish phases)
- Every task includes exact file paths and explicit `data-model.md` citations for constrained fields

## Path Conventions

- **Tokens**: `tokens/fluent2.tokens.json`, `tokens/composer.tokens.json`, `tools/A2Ui.TokenGen/`
- **Libraries**: `src/A2Ui.Core/`, `src/A2Ui.Blazor/`, `src/A2Ui.Avalonia/`, `src/A2Ui.Composer.Avalonia/`
- **Samples**: `samples/A2Ui.Gallery.Shared/`
- **Tooling & CI**: `tools/verify-behavioral-parity.mjs`, `.github/workflows/composer-nightly.yml`
- **Tests**: `tests/A2Ui.Core.Tests/`, `tests/A2Ui.Renderer.ContractTests/`, `tests/A2Ui.Blazor.Tests/`, `tests/A2Ui.Blazor.E2E.Tests/`, `tests/A2Ui.Avalonia.Tests/`, `tests/A2Ui.Avalonia.VisualTests/`, `tests/A2Ui.Composer.Tests/`, `tests/A2Ui.Wasm.E2E.Tests/`
- **Docs & Release**: `Directory.Build.props`, `docs/theming.md`, `CHANGELOG.md`, `AGENTS.md`

---

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Core XML doc alignment, WASM E2E fixture readiness, and removal of the non-standard `"danger"` button variant and its 3 DTCG tokens (`color.danger.bg`, `color.danger.bg-hover`, `color.danger.fg`; keeping `color.danger.surface`/`text`/`border` for validation callouts and invalid borders).

- [X] T001 [P] Update stale `EnableDate` XML doc comment on line 18 of `src/A2Ui.Core/Components/DateTimeInputComponent.cs` from `(default true)` to `(default false)` per `data-model.md` §4 (`DateTimeInput.enableDate`)
- [X] T002 [P] Update `dt1` in `BuildAll18ComponentsRenderJson` (`tests/A2Ui.Wasm.E2E.Tests/Fixtures/ComposerE2ePayloads.cs:58`) to pass explicit `"enableDate": true` per `data-model.md` §4 (`DateTimeInput.enableDate`, `DateTimeInput.enableTime`)
- [X] T003 Remove `color.danger.bg`, `color.danger.bg-hover`, and `color.danger.fg` from `tokens/fluent2.tokens.json` and `tokens/composer.tokens.json`, regenerate the 4 token artifacts via `dotnet run --project tools/A2Ui.TokenGen`, remove `.a2ui-button[data-variant="danger"]` (`src/A2Ui.Blazor/wwwroot/css/a2ui-default.css`), `Button.danger` (`src/A2Ui.Avalonia/Themes/A2UiDefaultStyles.axaml`), and the `"danger"` branch (`src/A2Ui.Avalonia/Catalog/Entries/ButtonCatalogEntry.cs`), and update affected assertions/counts in `tests/A2Ui.Core.Tests/DesignTokenTests.cs` (`71`/`67`/`41`), `tests/A2Ui.Core.Tests/DesignTokenContrastTests.cs` (`76` WCAG pairs), `tests/A2Ui.Core.Tests/UnusedTokenInvariantTests.cs` (`67`/`57+10`, `71`/`69+2`), `tests/A2Ui.Blazor.Tests/V04WasmReadinessTests.cs`, `tests/A2Ui.Avalonia.Tests/Themes/DualThemeCompatibilityTests.cs`, and `tests/A2Ui.Blazor.E2E.Tests/Suites/CspAndAccessibilityAxeE2eTests.cs` per `data-model.md` §2 & §8 (`TokenInvariant.Blazor`, `TokenInvariant.Avalonia`, `TokenInvariant.WcagContrastPairs`)

---

## Phase 2: Foundational (Expanded Visual Matrix & Shared Blind Behavioral Harness)

**Purpose**: Fix the `1×1` Kitchen Sink placeholder, expand `ThemeShowcaseMatrix` from 4 to 10 focused scenarios (`80` Avalonia + `40` Blazor = `120` PNGs; `button-variants` covering the 3 standard variants `default`, `primary`, `borderless`), and scaffold the shared declarative behavioral parity corpus + `FilterChoicesAsync` driver method used by Suite 1 (Layer 4) and Suite 2 (Tier 1/2).

**⚠️ CRITICAL**: No user story work begins until Setup + Foundational passes verification, review, and commit.

- [X] T004 [P] Replace the `1×1` PNG `InlinePngDataUrl` in `samples/A2Ui.Gallery.Shared/KitchenSink/GalleryKitchenSink.cs` with a valid fixed-aspect multi-pixel PNG placeholder per `data-model.md` §7 (`ThemeShowcaseMatrix.ScenarioId` `kitchen-sink`)
- [X] T005 Expand `samples/A2Ui.Gallery.Shared/VisualShowcase/ThemeShowcaseMatrix.cs` from 4 to 10 focused scenarios (`kitchen-sink`, `nested-cards`, `button-variants` with standard `default`/`primary`/`borderless` only, `validation-callouts`, `forms`, `icons-dark`, `media-variants`, `markdown`, `tabs-layout-dividers`, `disabled-controls`; `1024×900` viewport; pass explicit `enableDate`/`enableTime` booleans on `DateTimeInput` nodes and use `MediaUrlPolicy`-safe URLs in `media-variants` so `T009` and later slices stay deterministic) per `data-model.md` §7 (`ThemeShowcaseMatrix.ScenarioId`)
- [X] T006 Update `ThemeShowcaseMatrix_CreateScenarios_*` in `tests/A2Ui.Core.Tests/DesignTokenTestHelperTests.cs` to assert all 10 canonical scenario IDs, 3 standard button variants (`default`, `primary`, `borderless`), and valid v1.0 payloads, and update the scenario count XML doc in `tests/A2Ui.Blazor.E2E.Tests/Suites/ThemeShowcaseCaptureE2eTests.cs` per `data-model.md` §7 (`ThemeShowcaseMatrix.ScenarioId`)
- [X] T007 [P] Add `FilterChoicesAsync` to `IRenderedSurfaceHandle` in `tests/A2Ui.Renderer.ContractTests/Contracts/IA2UiRendererTestDriver.cs` and implement it in `tests/A2Ui.Avalonia.Tests/Contract/AvaloniaHeadlessTestDriver.cs`, `tests/A2Ui.Blazor.Tests/Contract/BlazorBunitTestDriver.cs`, and `tests/A2Ui.Blazor.E2E.Tests/Drivers/PlaywrightRendererTestDriver.cs` per `contracts/behavioral-parity-suites.md`
- [X] T008 Create the shared declarative JSON corpus `tests/A2Ui.Renderer.ContractTests/Behaviors/basic-catalog-behaviors.json` (initial baseline scenarios covering all 18 Basic Catalog `v1` components with `upstreamCompatible` flags; `false` strictly for `@checks`) and `tests/A2Ui.Renderer.ContractTests/Suites/BasicCatalogBehavioralParityContractSuite.cs` (wired into `tests/A2Ui.Avalonia.Tests/Contract/AvaloniaContractTests.cs` and `tests/A2Ui.Blazor.Tests/Contract/BlazorContractTests.cs`; copy JSON to output in `tests/A2Ui.Renderer.ContractTests/A2Ui.Renderer.ContractTests.csproj`) per `contracts/behavioral-parity-suites.md` and `data-model.md` §9 (`BasicCatalogBehaviorScenario.ScenarioId`, `BasicCatalogBehaviorScenario.Component`, `BasicCatalogBehaviorScenario.UpstreamCompatible`, `BasicCatalogBehaviorScenario.Messages`, `BasicCatalogBehaviorScenario.Steps`, `BasicCatalogBehaviorScenario.Expectations`)
- [X] T009 Verification gate (Setup + Foundational): `tools/verify.ps1 -E2E -Visual -Wasm` (or `bash tools/verify.sh --e2e --visual --wasm`) passes with zero warnings (`80` Avalonia Skia showcase cells green, `0` skipped, baseline Suite 2 green, token/contrast counts `71`/`67`/`41`/`76`, Tier 2 Blazor E2E green for `T003`/`T005`/`T006`, and `A2Ui.Wasm.slnx` fixture `T002` built & verified)
- [X] T010 Review gate (Setup + Foundational): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against `T001`–`T008`, `plan.md`, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run verification
- [X] T011 Auto-commit (Setup + Foundational): verify `git status --short` has no unrelated changes, stage only Phase 1–2 files by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: Foundation ready — standard `default`/`primary`/`borderless` tokens, 10-scenario matrix, and two-suite behavioral parity harness are in place for P1 → P5.

---

## Phase 3: User Story 1 — Blazor CSS Reconciliation and Control Composition Parity (Priority: P1) 🎯 MVP

**Goal**: Resolve all Blazor CSS class-name mismatches and control composition defects (`BLZ-2`–`BLZ-9`, `Slider` readout/track, `DateTimeInput` `false`/`false` defaults + side-by-side inputs, `A2UiImage` `mediumFeature` default) inside `@layer a2ui.base` while preserving `BLZ-1` (`0d2ff61`), strict CSP, and `UnusedTokenInvariantTests` (`71`/`69+2`), verifying consumer custom-token + custom-variant (`"secondary"`) passthrough, and adding Suite 1 (`tools/verify-behavioral-parity.mjs`) proving `Upstream Angular ⇔ Blazor WASM` 1:1 behavioral parity in Layer 4.

**Independent Test**: Run `tests/A2Ui.Blazor.Tests/`, `tests/A2Ui.Blazor.E2E.Tests/` (`0` CSP, `0` WCAG 2.2 AA `AxeCore`, `0` `#000000` dark-mode SVG icons, custom `"secondary"` button styling test), and Suite 1 (`tools/verify-behavioral-parity.mjs` against `.composer-src` + Blazor WASM + Avalonia WASM).

### Tests for User Story 1 (write FIRST — confirm FAIL before implementation)

- [X] T012 [P] [US1] Add failing bUnit tests in `tests/A2Ui.Blazor.Tests/` verifying `A2UiDateTimeInput` 4-state matrix (`(false, false)` renders no `<input>`, `(true, false)` date, `(false, true)` time, `(true, true)` `.a2ui-datetime-pair` with equal-width `<input type="date">` + `<input type="time">` and ISO 8601 round-trip per `data-model.md` §4 `DateTimeInput.enableDate`/`enableTime`), `A2UiAudioPlayer` `<figcaption>` above `<audio controls>`, `A2UiButton` (`.a2ui-button-wrapper`, `data-variant="secondary"` passthrough) and `A2UiCheckBox` (`.a2ui-checkbox-wrapper`) vertical validation wrappers, `A2UiImage` omitted/unrecognized `variant` defaulting to `data-variant="mediumFeature"` per `data-model.md` §6 (`Image.variant`), and `A2UiSlider` `.a2ui-slider-header` + live `<output class="a2ui-slider-value">` per `contracts/blazor-css-and-controls.md` and `data-model.md` §1 & §3
- [X] T013 [P] [US1] Add failing stylesheet and real-browser E2E assertions in `tests/A2Ui.Blazor.Tests/V04WasmReadinessTests.cs` and `tests/A2Ui.Blazor.E2E.Tests/Suites/CspAndAccessibilityAxeE2eTests.cs` verifying computed styles, bounding boxes, `0` CSP violations, `0` WCAG 2.2 AA `AxeCore` violations, `0` `#000000` dark-mode SVG icons across Fluent 2 & Composer (Light & Dark) for `.a2ui-textfield`, `.a2ui-datetime-*`, `.a2ui-choice-option`/`.a2ui-choice-picker-chip-list`/`.a2ui-choice-picker-filter`, `.a2ui-audio-player` `margin: 0`, vertical validation callouts below `Button`/`CheckBox`, top-right `.a2ui-modal-close`, `.a2ui-button .a2ui-text` button weight, `.a2ui-video` `max-height`, full `1px` `.a2ui-validation-error` border with `--a2ui-radius-control`, `.a2ui-slider` readout & track, plus a consumer custom-token stylesheet test styling `.a2ui-button[data-variant="secondary"]` with zero C# changes per `data-model.md` §1

### Implementation for User Story 1

- [X] T014 [P] [US1] Reconcile `src/A2Ui.Blazor/wwwroot/css/a2ui-default.css` inside `@layer a2ui.base` for `BLZ-2`–`BLZ-9` and `Slider` (preserving `svg.a2ui-icon { fill: currentColor; }`, `.a2ui-textfield`, `.a2ui-modal-close`, zero inline `style="..."`, zero `.razor.css`) per `contracts/blazor-css-and-controls.md` and `data-model.md` §1 (`BlazorCss.a2ui-textfield`, `BlazorCss.a2ui-datetime-*`, `BlazorCss.a2ui-choice-*`, `BlazorCss.a2ui-audio-player`, `BlazorCss.a2ui-modal-close`, `BlazorCss.a2ui-button`, `BlazorCss.a2ui-video.maxHeight`, `BlazorCss.a2ui-validation-error.border`, `BlazorCss.a2ui-slider`) & §8 (`TokenInvariant.Blazor`)
- [X] T015 [P] [US1] Update `src/A2Ui.Blazor/Components/Catalog/A2UiDateTimeInput.razor` to default `EnableDate`/`EnableTime` to `false`/`false` and render `.a2ui-datetime-pair` (`role="group"`, `aria-labelledby`, equal-width `<input type="date" aria-label="Date">` + `<input type="time" aria-label="Time">`) when both are enabled, preserving ISO 8601 binding per `data-model.md` §4 (`DateTimeInput.enableDate`, `DateTimeInput.enableTime`) and `contracts/blazor-css-and-controls.md`
- [X] T016 [P] [US1] Update `src/A2Ui.Blazor/Components/Catalog/A2UiAudioPlayer.razor`, `src/A2Ui.Blazor/Components/Catalog/A2UiButton.razor`, `src/A2Ui.Blazor/Components/Catalog/A2UiCheckBox.razor`, `src/A2Ui.Blazor/Components/Catalog/A2UiImage.razor` (default omitted/unrecognized `variant` to `"mediumFeature"`), and `src/A2Ui.Blazor/Components/Catalog/A2UiSlider.razor` (`<figcaption>` above `<audio controls>`, `.a2ui-button-wrapper`, `.a2ui-checkbox-wrapper`, `.a2ui-slider-header` + `<output class="a2ui-slider-value">`) per `contracts/blazor-css-and-controls.md` and `data-model.md` §1 (`BlazorCss.a2ui-audio-player`, `BlazorCss.a2ui-button-wrapper`, `BlazorCss.a2ui-checkbox-wrapper`, `BlazorCss.a2ui-slider-header`), §3 (`FormField.Label`, `FormField.ValidationCallout`), and §6 (`Image.variant`)
- [X] T017 [P] [US1] Update `BuildSnapshot`/`SetDateTimeAsync` in `tests/A2Ui.Blazor.Tests/Contract/BlazorBunitTestDriver.cs` and `InspectTreeAsync`/`SetDateTimeAsync` in `tests/A2Ui.Blazor.E2E.Tests/Drivers/PlaywrightRendererTestDriver.cs` to combine/split dual date+time inputs so upstream `conformance/e2e/restaurant_list_booking.yaml` passes per `contracts/blazor-css-and-controls.md`
- [X] T018 [P] [US1] Create `tools/verify-behavioral-parity.mjs` (Layer 4 blind ARIA/DOM + `USER_ACTION` runner executing all `"upstreamCompatible": true` scenarios from `tests/A2Ui.Renderer.ContractTests/Behaviors/basic-catalog-behaviors.json` against Upstream Angular `ng-basic-catalog` and Blazor WASM Composer Host, plus `RENDER_SUCCESS`/`SURFACE_RESIZE` on Avalonia WASM) and wire it into `.github/workflows/composer-nightly.yml` per `contracts/behavioral-parity-suites.md` and `data-model.md` §9 (`BasicCatalogBehaviorScenario.UpstreamCompatible`, `BasicCatalogBehaviorScenario.Steps`, `BasicCatalogBehaviorScenario.Expectations`)
- [X] T019 [US1] Verification gate (User Story 1): `node --check tools/verify-behavioral-parity.mjs` (syntax check; live Suite 1 execution runs in `T056`) and `tools/verify.ps1 -E2E` (or `bash tools/verify.sh --e2e`) pass with zero warnings, `0` CSP violations, and `0` WCAG 2.2 AA `AxeCore` violations
- [X] T020 [US1] Review gate (User Story 1): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against `T012`–`T018`, `contracts/blazor-css-and-controls.md`, `contracts/behavioral-parity-suites.md`, and `.specify/memory/constitution.md`; check mutation sensitivity and helper reuse; fix blocking findings and re-run verification
- [X] T021 [US1] Auto-commit (User Story 1): verify `git status --short` has no unrelated changes, stage only US1 files by explicit path, commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: User Story 1 (MVP) is complete, verified, reviewed, and committed.

---

## Phase 4: User Story 2 — Avalonia Dual Host-Theme Token Fidelity (`FluentTheme` & `Fluent2Theme`), Buttons, Dividers, Tabs, and Layout Spacing (Priority: P2)

**Goal**: Scope all Avalonia native control overrides under `a2ui|A2UiSurface` with `{DynamicResource}` so the 3 standard button variants (`default`, `primary`, `borderless`), `:disabled`, `TextBlock.Body`, `Separator`, `TabControl`/`TabItem`, `CheckBox`, `Slider`, `RadioButton`, custom/host `ListBoxItem` & `ComboBox`, `CalendarDatePicker`/`TimePicker` template resets, weighted `Grid` spacing, and `A2UiSurface` canvas/padding match DTCG tokens on both `FluentTheme` and `Fluent2Theme` without mutating host controls outside `A2UiSurface`; add safe ASCII-identifier custom-variant class passthrough in `ButtonCatalogEntry.ApplyVariant` (verified with consumer custom tokens + `"secondary"` style); and preserve `AVR-6` (`15ada2d`).

**Independent Test**: Run `tests/A2Ui.Avalonia.Tests/` (`DefaultStylesTests` + host-isolation + custom-variant passthrough), `tests/A2Ui.Avalonia.VisualTests/` (real-Skia pixel RGB checks across both host themes × both presets × Light/Dark, including custom `"secondary"` button), and `tests/A2Ui.Composer.Tests/` (`A2UiComposerHost` resize ratchet regression).

### Tests for User Story 2 (write FIRST — confirm FAIL before implementation)

- [X] T022 [P] [US2] Add failing headless, host-isolation, and custom-variant passthrough tests in `tests/A2Ui.Avalonia.Tests/Catalog/DefaultStylesTests.cs` and `tests/A2Ui.Avalonia.Tests/Catalog/ButtonCatalogEntryTests.cs` (also updating `A2UiSurface_Constructor_LoadsDefaultStyles_*` and `DividerAndSpacingTokens_*` for `A2UiSurface` canvas/padding) verifying `A2UiSurface` background & `A2UiSpaceL` padding, visible `Separator` height/width (`ClearValue`), weighted `Grid` `A2UiSpaceM` spacing, safe custom-variant passthrough (`"secondary"` → class `"secondary"`, unsafe strings with spaces/symbols rejected), consumer custom brush resources + `<Style Selector="a2ui|A2UiSurface Button.secondary">` styling with zero C# changes, and zero theme mutation on host controls outside `A2UiSurface` per `data-model.md` §2
- [X] T023 [P] [US2] Add failing real-Skia pixel assertions in `tests/A2Ui.Avalonia.VisualTests/` verifying standard `Button.accent`/`borderless`/`default` fill and foreground contrast (`#FFFFFF` on `#0F6CBD`/`#115EA3`/`#3F51B5`, `A2UiColorBrandTextBrush` on `borderless`), consumer custom-variant `"secondary"` fill/foreground, `Button:disabled` dimming, visible horizontal and vertical `Separator` pixels distinct from card background, Composer Dark `#3F51B5` on `CheckBox`/`Slider`/`TabItem`, and `TabControl` rule/padding across both `FluentTheme` and `Fluent2Theme` in Light & Dark per `data-model.md` §2

### Implementation for User Story 2

- [X] T024 [P] [US2] Update `DividerCatalogEntry.ApplyAxis` in `src/A2Ui.Avalonia/Catalog/Entries/DisplayCatalogEntries.cs` to replace local `separator.Height = double.NaN` with `ClearValue(Layoutable.HeightProperty)` / `ClearValue(Layoutable.WidthProperty)` per `contracts/avalonia-theming-and-controls.md` and `data-model.md` §2 (`AvaloniaTheme.Separator`)
- [X] T025 [P] [US2] Update `BuildWeightedGrid` and `PopulateWeightedGrid` in `src/A2Ui.Avalonia/Catalog/Entries/LayoutCatalogEntries.cs` to add `"A2UiWeightedRow"` / `"A2UiWeightedColumn"` classes per `contracts/avalonia-theming-and-controls.md` and `data-model.md` §2 (`AvaloniaTheme.WeightedGrid.Spacing`)
- [X] T026 [P] [US2] Update `ButtonCatalogEntry.ApplyVariant` in `src/A2Ui.Avalonia/Catalog/Entries/ButtonCatalogEntry.cs` for safe ASCII-identifier custom-variant class passthrough (`"default"`/empty → none; `"primary"` → `"accent"`; `^[A-Za-z][A-Za-z0-9_-]*$` → `btn.Classes.Add(variant)`, rejecting invalid strings) per `contracts/avalonia-theming-and-controls.md` and `data-model.md` §2 (`AvaloniaTheme.Button`)
- [X] T027 [US2] Update `src/A2Ui.Avalonia/Themes/A2UiDefaultStyles.axaml` (verifying harmony with `src/A2Ui.Avalonia/Themes/A2UiComposerStyles.axaml`) with `a2ui|A2UiSurface` canvas/padding, `Button.accent`/`.borderless`/`:disabled` + `/template/ ContentPresenter#PART_ContentPresenter` + `TextBlock.Body` foreground rules, `Separator.DividerHorizontal`/`DividerVertical` (`Height="1"`/`Width="1"`, `A2UiColorStrokeDefaultBrush`), `TabControl`/`TabItem` (`Border#PART_SelectedPipe` + `Rectangle#PART_SelectedPipe`), `a2ui|A2UiSurface`-scoped `CheckBox`/`Slider`/`RadioButton`/`ListBoxItem`/`ComboBox`, `CalendarDatePicker`/`TimePicker` template-part resets + DTCG input tokens, `TextBox` `PlaceholderForeground` & `.invalid` border, and weighted `Grid` `A2UiSpaceM` spacing (zero `Avalonia.Themes.*`) per `contracts/avalonia-theming-and-controls.md` and `data-model.md` §2 (`AvaloniaTheme.A2UiSurface`, `AvaloniaTheme.Button`, `AvaloniaTheme.TextBlock.Body`, `AvaloniaTheme.Separator`, `AvaloniaTheme.CheckBox`, `AvaloniaTheme.Slider`, `AvaloniaTheme.RadioButton`, `AvaloniaTheme.TabControl`, `AvaloniaTheme.ListBoxItem`, `AvaloniaTheme.ComboBox`, `AvaloniaTheme.TextBox.PlaceholderForeground`, `AvaloniaTheme.CalendarDatePicker`, `AvaloniaTheme.TimePicker`, `AvaloniaTheme.WeightedGrid.Spacing`) & §8 (`TokenInvariant.Avalonia`)
- [X] T028 [US2] Verification gate (User Story 2): `tests/A2Ui.Composer.Tests/` (`A2UiComposerHost` `15ada2d` resize ratchet regression) and `tools/verify.ps1 -Visual` (or `bash tools/verify.sh --visual`) pass with zero warnings and `0` skipped Skia tests
- [X] T029 [US2] Review gate (User Story 2): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against `T022`–`T027`, `contracts/avalonia-theming-and-controls.md`, and `.specify/memory/constitution.md`; check mutation sensitivity and helper reuse; fix blocking findings and re-run verification
- [X] T030 [US2] Auto-commit (User Story 2): verify `git status --short` has no unrelated changes, stage only US2 files by explicit path, commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: User Stories 1 and 2 are both independently verified, reviewed, and committed.

---

## Phase 5: User Story 3 — Unified Form-Field Anatomy and Control-Kind Parity on Avalonia (Priority: P3)

**Goal**: Implement persistent stacked `Label` anatomy (when declared; required on `TextField`), muted dark-mode `TextBox` placeholders, `invalid` error borders, `DateTimeInput` `false`/`false` defaults & 2-column `*, *` `Grid`, orthogonal 8-state `ChoicePicker` (filter `TextBox` + `RadioButton` / plain `CheckBox` / chip `WrapPanel`, zero `ComboBox`/`AutoCompleteBox`/`ListBox`), `Slider` live right-aligned numeric readout, and visible below-button validation callouts in Avalonia, pinned blindly in Suite 2 (`Blazor ⇔ Avalonia`).

**Independent Test**: Run `tests/A2Ui.Avalonia.Tests/`, Suite 2 (`BasicCatalogBehavioralParityContractSuite` + `BasicControlsContractSuite` across both Avalonia and Blazor), and `tests/A2Ui.Avalonia.VisualTests/`.

### Tests for User Story 3 (write FIRST — confirm FAIL before implementation)

- [X] T031 [P] [US3] Add/update failing unit tests in `tests/A2Ui.Avalonia.Tests/Catalog/TextFieldCatalogEntryTests.cs`, `tests/A2Ui.Avalonia.Tests/Catalog/DateTimeInputCatalogEntryTests.cs`, `tests/A2Ui.Avalonia.Tests/Catalog/ChoicePickerCatalogEntryTests.cs`, `tests/A2Ui.Avalonia.Tests/Catalog/ButtonCatalogEntryTests.cs`, `tests/A2Ui.Avalonia.Tests/Integration/Basic/CheckValidationTests.cs`, and `tests/A2Ui.Avalonia.Tests/Catalog/NewCatalogEntryTests.cs` for persistent stacked `Label`, placeholder-only `PlaceholderText`, `.invalid` class on error severity, `DateTimeInput` 4-state `false`/`false` defaults & 2-column `*, *` `Grid`, orthogonal 8-state `ChoicePicker` (filter `TextBox` + `RadioButton` / plain `CheckBox` / chip `WrapPanel`, zero `ComboBox`/`AutoCompleteBox`/`ListBox`), `Slider` live right-aligned numeric readout, and visible below-button validation callout per `data-model.md` §3–§5 (`Unified Form-Field Anatomy`, `DateTimeInput.enableDate`/`enableTime`, `ChoicePicker.variant`/`displayStyle`/`filterable`)
- [X] T032 [P] [US3] Expand `tests/A2Ui.Renderer.ContractTests/Behaviors/basic-catalog-behaviors.json`, `tests/A2Ui.Renderer.ContractTests/Suites/BasicCatalogBehavioralParityContractSuite.cs`, and `tests/A2Ui.Renderer.ContractTests/Suites/BasicControlsContractSuite.cs` to pin persistent `label` after typing, `placeholder` separation, all 4 `DateTimeInput` flag states, all 8 orthogonal `ChoicePicker` modes with `FilterChoicesAsync`, `Slider` live readout, and visible below-button `@checks` blindly across both Blazor and Avalonia per `contracts/behavioral-parity-suites.md` and `data-model.md` §3–§5 & §9 (`BasicCatalogBehaviorScenario.ScenarioId`, `BasicCatalogBehaviorScenario.UpstreamCompatible`, `BasicCatalogBehaviorScenario.Steps`, `BasicCatalogBehaviorScenario.Expectations`)

### Implementation for User Story 3

- [X] T033 [US3] Update `src/A2Ui.Avalonia/Catalog/Entries/CheckHelper.cs` to support label-aware vertical field wrappers (preserving `FindInner<T>` and label/input during `UpdateChecks`) and toggle the `"invalid"` class on target input controls for `"error"` severity per `contracts/avalonia-theming-and-controls.md` and `data-model.md` §3 (`FormField.Label`, `FormField.Control`, `FormField.ValidationCallout`)
- [X] T034 [P] [US3] Update `src/A2Ui.Avalonia/Catalog/Entries/ButtonCatalogEntry.cs` to apply `CheckHelper.ApplyChecks`/`UpdateChecks` below the button while preserving `IsEnabled = allPass` and `ModalCatalogEntry.HasButton` traversal per `contracts/avalonia-theming-and-controls.md` and `data-model.md` §3 (`FormField.Label`, `FormField.Control`, `FormField.ValidationCallout`)
- [X] T035 [US3] Update `src/A2Ui.Avalonia/Catalog/Entries/InputCatalogEntries.cs` (`TextFieldCatalogEntry` stacked label + placeholder-only `PlaceholderText`; `DateTimeInputCatalogEntry` `false`/`false` defaults, stale XML doc on `:136`, stacked label, 2-column `*, *` `Grid`; `ChoicePickerCatalogEntry` orthogonal 8-state matrix with filter `TextBox` + `RadioButton` / plain `CheckBox` / chip `WrapPanel`, removing `ComboBox`/`AutoCompleteBox`/`ListBox` paths; `SliderCatalogEntry` header `Grid` with left `Label` + right-aligned live numeric readout) per `contracts/avalonia-theming-and-controls.md` and `data-model.md` §3 (`FormField.Label`, `FormField.Control`, `FormField.ValidationCallout`), §4 (`DateTimeInput.enableDate`, `DateTimeInput.enableTime`), and §5 (`ChoicePicker.variant`, `ChoicePicker.displayStyle`, `ChoicePicker.filterable`)
- [X] T036 [US3] Update `tests/A2Ui.Avalonia.Tests/Contract/AvaloniaHeadlessTestDriver.cs` (`SelectChoicesAsync`, `ExtractState`, `InferComponentType`, `UnwrapInputContainer`, `BuildAttributes`, below-button error extraction) and update the audited Avalonia tests from `research.md` R8 (`DualThemeCompatibilityTests.cs`, `GalleryParityTests.cs`, `InputWriteBackTests.cs`, `V10ComponentUpdatesTests.cs`, `BasicExampleTests.cs`, `ComplexLayoutTests.cs`, `LoginFormTests.cs`, `A2UiSurfaceTests.cs`, `UpstreamRefinementsAndAdapterConformanceTests.cs`, `V04WasmReadinessTests.cs`, `V10AvaloniaPhaseTests.cs`)
- [X] T037 [P] [US3] Add real-Skia visual assertions in `tests/A2Ui.Avalonia.VisualTests/` verifying unclipped `CalendarDatePicker` icon, muted dark-mode `TextBox` placeholder, `.invalid` error border, and stacked form labels across `FluentTheme` and `Fluent2Theme`
- [X] T038 [US3] Verification gate (User Story 3): `tools/verify.ps1 -E2E -Visual` (or `bash tools/verify.sh --e2e --visual`) passes with zero warnings
- [X] T039 [US3] Review gate (User Story 3): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against `T031`–`T037`, `contracts/avalonia-theming-and-controls.md`, `contracts/behavioral-parity-suites.md`, and `.specify/memory/constitution.md`; check mutation sensitivity and helper reuse; fix blocking findings and re-run verification
- [X] T040 [US3] Auto-commit (User Story 3): verify `git status --short` has no unrelated changes, stage only US3 files by explicit path, commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: User Stories 1, 2, and 3 are independently verified, reviewed, and committed.

---

## Phase 6: User Story 4 — Avalonia Block-Level Markdown, `Image.variant` Sizing, and Styled Safe Media (Priority: P4)

**Goal**: Restore multi-block Markdown formatting (headings, paragraph spacing, bullet list rows, inline code pills; preserving `MarkdownSubsetParser` link/image stripping), port Basic Catalog `Image.variant` sizing & circular `avatar` clip, preserve `8e6a4a6` base64-overflow protection & `AudioPlayer.description`, and render compact styled `Video`/`AudioPlayer` cards with async decoded safe `posterUrl` thumbnails via `IA2UiImageLoader`, pinned blindly in Suite 2 (`Blazor ⇔ Avalonia`).

**Independent Test**: Run `tests/A2Ui.Avalonia.Tests/`, Suite 2 media/Markdown behavioral scenarios across both Blazor and Avalonia, and `tests/A2Ui.Avalonia.VisualTests/`.

### Tests for User Story 4 (write FIRST — confirm FAIL before implementation)

- [X] T041 [P] [US4] Add failing unit tests in `tests/A2Ui.Avalonia.Tests/` covering multi-block Markdown (`Heading1`–`Heading5`, paragraph spacing, bullet list rows, inline code pill, preserved `MarkdownSubsetParser` link/image stripping), all 6 `Image.variant` dimensions + circular `avatar` `EllipseGeometry` clip + omitted default `mediumFeature` per `data-model.md` §6 (`Image.variant`), and compact styled `Video`/`AudioPlayer` cards (preserved `8e6a4a6` base64 summary & `AudioPlayer.description`, async decoded safe `posterUrl` thumbnail via `IA2UiImageLoader`, clean fallback when `posterUrl` is absent/blocked/invalid) per `contracts/avalonia-theming-and-controls.md`
- [X] T042 [P] [US4] Expand `tests/A2Ui.Renderer.ContractTests/Behaviors/basic-catalog-behaviors.json` and `tests/A2Ui.Renderer.ContractTests/Suites/BasicCatalogBehavioralParityContractSuite.cs` to pin multi-block Markdown structure (links/images stripped), `Image.variant` default `mediumFeature` + 6 variants, `AudioPlayer.description`, and inline `data:` base64 non-leakage blindly across both Blazor and Avalonia per `contracts/behavioral-parity-suites.md` and `data-model.md` §6 (`Image.variant`) & §9 (`BasicCatalogBehaviorScenario.Component`, `BasicCatalogBehaviorScenario.Expectations`)
- [X] T043 [P] [US4] Add real-Skia visual assertions in `tests/A2Ui.Avalonia.VisualTests/` verifying `media-variants` (`avatar` `40×40`, `Video` `< 500px` height, `music-player` playback controls visible) and `markdown` multi-line block layout across `FluentTheme` and `Fluent2Theme`

### Implementation for User Story 4

- [X] T044 [P] [US4] Update `src/A2Ui.Avalonia/Catalog/Entries/AvaloniaMarkdownHelper.cs`, `src/A2Ui.Avalonia/Catalog/Entries/TextCatalogEntry.cs`, and `src/A2Ui.Avalonia/Themes/A2UiDefaultStyles.axaml` (`Heading1`–`Heading5`, `Border.InlineCode`) to render multi-block Markdown as stacked block controls while preserving single-block fast path and `MarkdownSubsetParser` link/image stripping per `contracts/avalonia-theming-and-controls.md`
- [X] T045 [P] [US4] Update `ImageCatalogEntry` in `src/A2Ui.Avalonia/Catalog/Entries/MediaCatalogEntries.cs` to apply Basic Catalog `Image.variant` dimensions and circular `avatar` `EllipseGeometry` clip (`icon`, `avatar`, `smallFeature`, `mediumFeature` default, `largeFeature`, `header`) per `data-model.md` §6 (`Image.variant`) and `contracts/avalonia-theming-and-controls.md`
- [X] T046 [P] [US4] Update `VideoCatalogEntry` and `AudioPlayerCatalogEntry` in `src/A2Ui.Avalonia/Catalog/Entries/DisplayCatalogEntries.cs` and `CreateDefault` in `src/A2Ui.Avalonia/Catalog/CatalogRegistry.cs` to render compact styled media cards (`< 500px` height) preserving `8e6a4a6` base64 safety & `AudioPlayer.description`, and wire optional `(options, imageLoader, logger)` into `VideoCatalogEntry` for async decoded safe `posterUrl` thumbnails via `IA2UiImageLoader` + `MediaUrlPolicy` per `contracts/avalonia-theming-and-controls.md`
- [X] T047 [US4] Verification gate (User Story 4): `tools/verify.ps1 -Visual` (or `bash tools/verify.sh --visual`) passes with zero warnings
- [X] T048 [US4] Review gate (User Story 4): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against `T041`–`T046`, `contracts/avalonia-theming-and-controls.md`, `contracts/behavioral-parity-suites.md`, and `.specify/memory/constitution.md`; check mutation sensitivity and helper reuse; fix blocking findings and re-run verification
- [X] T049 [US4] Auto-commit (User Story 4): verify `git status --short` has no unrelated changes, stage only US4 files by explicit path, commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: All core functional parity stories (`US1`–`US4`) are independently verified, reviewed, and committed.

---

## Phase 7: User Story 5 — Documentation and `0.8.0` Lock-Step Release Readiness (Priority: P5)

**Goal**: Advance `lock-step:a2ui` from `0.7.0` to `0.8.0` (keeping the 3 preview Composer packages independent at `0.2.0-preview.1`) and update `docs/theming.md`, `CHANGELOG.md`, and `AGENTS.md` (if live repository facts changed).

**Independent Test**: Run `tools/pack.ps1 -Local` (verifying `0.8.0` lock-step pins and `0.2.0-preview.1` Composer independence) and inspect `docs/theming.md` and `CHANGELOG.md` for accuracy.

- [X] T050 [P] [US5] Advance `<VersionPrefix>` from `0.7.0` to `0.8.0` in `Directory.Build.props` (5 `lock-step:a2ui` packages inherit `0.8.0` with exact `[version]` pins; 3 preview Composer packages `A2Ui.Composer`, `A2Ui.Composer.Blazor`, `A2Ui.Composer.Avalonia` remain independent at `0.2.0-preview.1`) per `data-model.md` §8 (`0.8.0 Package Train`)
- [X] T051 [P] [US5] Update `docs/theming.md` (10-scenario matrix = `120` PNGs, two-suite blind behavioral parity reference, reconciled Blazor CSS classes, Avalonia `A2UiSurface`-scoped `FluentTheme`/`Fluent2Theme` resource keys, `Inter` vs. `Segoe UI`/`system-ui` font stack, upright muted `Text.variant = "caption"`, no bundled emoji fonts in `Blazejewicz.A2Ui.Avalonia`, breaking `0.8.0` removal of non-standard `danger` button variant and `color.danger.bg`/`bg-hover`/`fg` tokens, consumer custom-token/custom-variant passthrough guide, and upstream `@checks` note), `CHANGELOG.md` (`0.8.0` entry with breaking removal note), and `AGENTS.md` (only if live repository facts changed)
- [X] T052 [US5] Verification gate (User Story 5): `tools/pack.ps1 -Local` (verifying `0.8.0` lock-step pins and `0.2.0-preview.1` Composer independence) and `tools/verify.ps1` (or `bash tools/verify.sh`) pass with zero warnings
- [X] T053 [US5] Review gate (User Story 5): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against `T050`–`T051`, `spec.md`, `plan.md`, and `.specify/memory/constitution.md`
- [X] T054 [US5] Auto-commit (User Story 5): verify `git status --short` has no unrelated changes, stage only US5 files by explicit path, commit with a descriptive vertical-slice message, never use `--no-verify`, never push

---

## Phase 8: Polish & Cross-Cutting Concerns

**Purpose**: Full end-to-end verification (Suite 2 + Suite 1), same-OS visual diff self-checks, WASM Brotli budget confirmation, untracked 4-way visual audit refresh, and final cleanup.

- [X] T055 Run full `quickstart.md` validation gate: `tools/verify.ps1 -E2E -Visual -Wasm` (or `bash tools/verify.sh --e2e --visual --wasm`) confirming zero warnings, Suite 2 (`BasicCatalogBehavioralParityContractSuite` 100% passing on both Blazor and Avalonia), `ArchitectureInvariantTests`, `DesignTokenContrastTests` (`76` WCAG pairs), `UnusedTokenInvariantTests` (`67`/`57+10`, `71`/`69+2`), Tier 2 Blazor E2E + `AxeCore` `0` violations, Tier 2 Avalonia Visual `80` cells / `0` skipped, and `A2Ui.Wasm.slnx` publish + Tier 3 WASM E2E within Layer 3 Brotli budgets (`< 2,240,049` B Blazor, `< 5,423,711` B Avalonia) and Pages Gzip budgets per `data-model.md` §8 (`BudgetGuard.BlazorBrotli`, `BudgetGuard.AvaloniaBrotli`, `BudgetGuard.PagesGzip`, `TokenInvariant.Blazor`, `TokenInvariant.Avalonia`, `TokenInvariant.WcagContrastPairs`)
- [X] T056 Run Suite 1 (`node tools/verify-behavioral-parity.mjs` against pinned `.composer-src` Upstream Angular + published Blazor WASM + Avalonia WASM per `contracts/behavioral-parity-suites.md` and `data-model.md` §9 `BasicCatalogBehaviorScenario.UpstreamCompatible`), run `tools/visual-diff.ps1 -Base HEAD -Renderer all -FailOnDiff` (`0.00%` unchanged tree across all `120` PNGs) + single-token tweak check (`> 0%` on both renderers, reverted cleanly), confirm `0` PNG binaries tracked in git and `0` edits under `specification/`, `catalogs/basic/v1/`, `conformance/`, or `tests/composer-pin.json`, and run an untracked local Playwright visual comparison into gitignored `.visual-cache/audit/` to inspect updated side-by-side parity
- [X] T057 Code cleanup without changing behavior; if any files changed, re-run `tools/verify.ps1 -E2E -Visual -Wasm`
- [X] T058 Review gate (Polish): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of any Phase 8 edits (plus mandatory post-implement `cupid:review` over `main...HEAD` during `/speckit-implement`)
- [X] T059 Auto-commit (Polish, if any files changed in Phase 8): verify `git status --short` has no unrelated changes, stage only Phase 8 files by explicit path, commit cleanly, never use `--no-verify`, never push

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: No dependencies — starts immediately.
- **Foundational (Phase 2)**: Depends on Setup (`T001`–`T003`) — BLOCKS all user stories.
- **User Story 1 (Phase 3, P1 — MVP)**: Depends on Foundational (`T004`–`T011`).
- **User Story 2 (Phase 4, P2)**: Depends on Foundational (`T004`–`T011`); runs sequentially after US1 for clean vertical-slice commits.
- **User Story 3 (Phase 5, P3)**: Depends on US2 (`T027` adds `TextBox.PlaceholderForeground`, `.invalid` border, and `CalendarDatePicker`/`TimePicker` template resets that US3 relies on).
- **User Story 4 (Phase 6, P4)**: Depends on US3 (builds on stable Avalonia styles/controls; `T044` also appends `Heading1`–`Heading5` / `Border.InlineCode` to `A2UiDefaultStyles.axaml`).
- **User Story 5 (Phase 7, P5)**: Depends on US1–US4 (documents and bumps all completed Milestone `009` work to `0.8.0`).
- **Polish (Phase 8)**: Depends on US5 (`T050`–`T054`).

### Within Each User Story

- Tests FIRST (confirm red before green) → implementation → Verification gate → Review gate (`code-reviewer`) → Auto-commit before moving to the next phase.

### Parallel Opportunities (up to 3 subagents per wave)

- **Setup**: `T001`, `T002`, and `T003` run in parallel (disjoint files).
- **Foundational**: `T004`, `T005`, and `T007` run in parallel (different files), then `T006` and `T008` in parallel (after `T005` and `T007` respectively).
- **US1**: Test wave `T012`, `T013` in parallel; implementation wave `T014`–`T018` across disjoint files (max 3 concurrent subagents per wave).
- **US2**: Test wave `T022`, `T023` in parallel; implementation wave `T024`, `T025`, `T026` in parallel, then `T027` (single editor on `A2UiDefaultStyles.axaml`).
- **US3**: Test wave `T031`, `T032` in parallel; `T033` and `T034` in parallel, then `T035`; `T036` and `T037` in parallel after `T035`.
- **US4**: Test wave `T041`, `T042`, `T043` in parallel; implementation wave `T044`, `T045`, `T046` in parallel (all disjoint files).
- **US5**: `T050` (`Directory.Build.props`) and `T051` (`docs/theming.md`, `CHANGELOG.md`, `AGENTS.md`) run in parallel.

---

## Implementation Strategy

### MVP First (User Story 1 Only)

1. Complete Phase 1: Setup (`danger` removal + token regen) + Phase 2: Foundational (verify, review, commit).
2. Complete Phase 3: User Story 1 — Blazor CSS & Control Composition Parity + custom `"secondary"` variant test + Suite 1 runner (verify, review, commit).
3. **STOP and VALIDATE**: Confirm all Blazor parity checks pass (`0` CSP violations, `0` WCAG 2.2 AA violations, `0` dark-mode black icons, Suite 1 passing against Upstream Angular).

### Incremental Delivery

1. Setup + Foundational → clean `71`/`67`/`41`/`76` token baseline + 10-scenario matrix (`120` PNGs) + shared behavioral harness.
2. US1 (P1) → Blazor CSS reconciliation + custom-variant test + Suite 1 (`Upstream Angular ⇔ Blazor WASM`) (MVP).
3. US2 (P2) → Avalonia `FluentTheme`/`Fluent2Theme` fidelity + safe custom-variant passthrough + custom `"secondary"` test.
4. US3 (P3) → Avalonia unified form anatomy & orthogonal `ChoicePicker` + Suite 2 form parity.
5. US4 (P4) → Avalonia block-level Markdown, `Image.variant`, & styled safe media + Suite 2 media/Markdown parity.
6. US5 (P5) → `0.8.0` lock-step bump & updated documentation (breaking `danger` removal + custom-variant guide).
7. Polish → Full `-E2E -Visual -Wasm` gate (Suite 2), Suite 1 (`verify-behavioral-parity.mjs`), `visual-diff` self-checks, untracked 4-way visual comparison, and final `cupid:review`.

---

## Notes

- `[P]` tasks touch different files with no ordering dependency (max 3 concurrent subagents per wave).
- Search `src/` before adding helpers, constants, or validation checks; reuse existing types/members (`IA2UiImageLoader`, `MediaUrlPolicy`, `A2UiSpacing`, `CheckHelper`).
- Do NOT write SpecKit planning IDs or filenames (`FR-nnn`, `SC-nnn`, `US<n>`, `T001`, `research.md`, `plan.md`, `tasks.md`) in C#, Razor, or JS comments.
- One auto-commit per completed standalone vertical slice, staged by explicit path; never push, never use `--no-verify`.
- Do NOT modify read-only upstream files under `specification/`, `catalogs/basic/v1/`, or `conformance/`, and do NOT upgrade `tests/composer-pin.json` inside Milestone `009`.

---

## Phase 9: Convergence

- [X] T060 Fix `a2ui|A2UiSurface`-scoped `Slider` track and thumb styling in `src/A2Ui.Avalonia/Themes/A2UiDefaultStyles.axaml` so both `FluentTheme` and `Fluent2Theme` render active DTCG brand/accent brushes (e.g., Composer Dark `#3F51B5`) instead of host defaults, and add real-Skia pixel assertions for `Slider`, `CheckBox`, and `RadioButton` in `tests/A2Ui.Avalonia.VisualTests/DualHostThemePixelParityTests.cs` per FR-005, US2/AC3, SC-002 (contradicts)
- [X] T061 Fix `Separator.DividerVertical` vertical stretch and height styling in `src/A2Ui.Avalonia/Themes/A2UiDefaultStyles.axaml` (and `DividerCatalogEntry.ApplyAxis` in `src/A2Ui.Avalonia/Catalog/Entries/DisplayCatalogEntries.cs` if needed) so vertical dividers render visibly across both `FluentTheme` and `Fluent2Theme`, and add rendered-pixel assertions distinct from card background for both horizontal and vertical separators in `tests/A2Ui.Avalonia.VisualTests/DualHostThemePixelParityTests.cs` per FR-004, US2/AC2, SC-002 (contradicts)
- [X] T062 Set `HorizontalAlignment = HorizontalAlignment.Stretch` (matching full-width sibling input alignment) on `DateTimeInputCatalogEntry.CreateTimePicker` and clear stale `SelectedDate`/`SelectedTime` on null/empty model updates in `DateTimeInputCatalogEntry.Update` (`src/A2Ui.Avalonia/Catalog/Entries/InputCatalogEntries.cs`), with unit and real-Skia visual coverage in `tests/A2Ui.Avalonia.Tests/Catalog/DateTimeInputCatalogEntryTests.cs` and `tests/A2Ui.Avalonia.VisualTests/FormAnatomyVisualTests.cs` per FR-008, US3/AC2, data-model.md §3–§4 (partial)
- [X] T063 Expand `tests/A2Ui.Avalonia.Tests/Catalog/DefaultStylesTests.cs` (and `tests/A2Ui.Avalonia.Tests/Themes/DualThemeCompatibilityTests.cs` if needed) to assert `A2UiSurface`-scoped DTCG input tokens on `ComboBox`, accent tokens on `ListBoxItem`, and zero host-theme mutation on controls (`Button`, `TextBox`, `CheckBox`, `Slider`, `RadioButton`, `TabItem`, `ComboBox`, `ListBoxItem`) placed outside `A2UiSurface` under both `FluentTheme` and `Fluent2Theme` per FR-005, US2/AC3, SC-002 (partial)
- [X] T064 Expand `tests/A2Ui.Avalonia.VisualTests/MediaAndMarkdownVisualTests.cs` to assert real-Skia rendered bounds for all 6 `Image.variant` values (`icon`, `avatar`, `smallFeature`, `mediumFeature`, `largeFeature`, `header`) and verify playback controls remain visible within the viewport in a `music-player`-style layout across both `FluentTheme` and `Fluent2Theme` per US4/AC2, SC-004, T043 (partial)

---

## Phase 10: Visual Parity Hardening (v1.0 1:1:1 Audit)

- [X] T065 [P] Fix Avalonia narrow-column composite `DateTimeInput` overlap and height mismatch (`CalendarDatePicker` `MinWidth="0"`, `TimePicker` `MinWidth="96"` with `8,0` flyout padding, `VerticalAlignment="Stretch"` in `src/A2Ui.Avalonia/Themes/A2UiDefaultStyles.axaml` and `src/A2Ui.Avalonia/Catalog/Entries/InputCatalogEntries.cs`) with real-Skia narrow `320px` column and auto-sized row regression tests in `tests/A2Ui.Avalonia.VisualTests/FormAnatomyVisualTests.cs` per FR-008, US3/AC2 (contradicts)
- [X] T066 [P] Emit `18` DIP cap for `radius.pill` in `tools/A2Ui.TokenGen/TokenEmitters.cs` (keeping CSS `999px`), regenerate `src/A2Ui.Avalonia/Themes/A2UiTokens.axaml`, and add assertions in `tests/A2Ui.Core.Tests/DesignTokenTests.cs` and `tests/A2Ui.Avalonia.Tests/Catalog/DefaultStylesTests.cs` so Avalonia `ToggleButton.chip` renders stadium pills instead of pointed ellipses per FR-009, US3/AC3 (contradicts)
- [X] T067 [P] Set `StretchDirection.DownOnly` for feature `Image.variant` values (`smallFeature`, `mediumFeature`, `largeFeature`) in `src/A2Ui.Avalonia/Catalog/Entries/MediaCatalogEntries.cs` so small thumbnails (`50×50` in `track-list`) are never upscaled to `384×384`, with real-Skia regression test in `tests/A2Ui.Avalonia.VisualTests/MediaAndMarkdownVisualTests.cs` per FR-012, US4/AC2 (contradicts)
- [X] T068 [P] Resolve single-block Markdown headings (`#`–`#####`) to `Heading1`–`Heading5` when variant defaults to `Body` in `src/A2Ui.Avalonia/Catalog/Entries/AvaloniaMarkdownHelper.cs` and `src/A2Ui.Avalonia/Catalog/Entries/TextCatalogEntry.cs`, with unit tests in `tests/A2Ui.Avalonia.Tests/Catalog/MarkdownAndMediaParityTests.cs` per FR-011, US4/AC1 (partial)
- [X] T069 [P] Keep `Slider` and distributed `Row` children (`spaceBetween` `Grid` on Avalonia; `spaceBetween`/`spaceAround`/`spaceEvenly` on Blazor) stretched inside centered `Column` containers and format `Slider` numeric readouts cleanly (no 15-digit IEEE-754 floats) across Avalonia (`src/A2Ui.Avalonia/Catalog/Entries/LayoutCatalogEntries.cs`, `src/A2Ui.Avalonia/Themes/A2UiDefaultStyles.axaml`, `src/A2Ui.Avalonia/Catalog/Entries/InputCatalogEntries.cs`) and Blazor (`src/A2Ui.Blazor/wwwroot/css/a2ui-default.css`, `src/A2Ui.Blazor/Components/Catalog/A2UiSlider.razor`), with regression tests in `tests/A2Ui.Avalonia.VisualTests/MediaAndMarkdownVisualTests.cs`, `tests/A2Ui.Avalonia.Tests/Catalog/NewCatalogEntryTests.cs`, and `tests/A2Ui.Blazor.Tests/` per FR-001, FR-009, US1/AC6, US3/AC4 (contradicts)
- [X] T070 [P] Tighten `Modal` dialog sizing and top-right close button alignment in Blazor (`src/A2Ui.Blazor/wwwroot/css/a2ui-default.css`) and Avalonia (`src/A2Ui.Avalonia/Catalog/Entries/InteractiveCatalogEntries.cs`, `src/A2Ui.Avalonia/Themes/A2UiDefaultStyles.axaml`), stretch Avalonia `TabItem:selected` pipe (`HorizontalAlignment="Stretch"`), and emit follow-up `SURFACE_RESIZE` on async content height changes in `src/A2Ui.Composer.Avalonia/Controls/A2UiComposerHost.cs` with regression test in `tests/A2Ui.Composer.Tests/` per FR-001, FR-004, FR-007, US1/AC6, US2/AC4, US2/AC6 (partial)
- [X] T071 Verification gate (Phase 10): `pwsh tools/verify.ps1 -E2E -Visual -Wasm` passes with zero warnings, and refreshed 1:1:1 AFTER capture in `.visual-cache/v10-compare/after/` confirms all 7 defects resolved across Upstream Angular, Blazor WASM, and Avalonia WASM
- [X] T072 Review gate & commit (Phase 10): fresh-context `code-reviewer` review, explicit-path commit of Phase 10 changes, and post-change `cupid:review` verification
