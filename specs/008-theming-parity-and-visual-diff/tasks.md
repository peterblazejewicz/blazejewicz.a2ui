---

description: "Task list for Milestone 8: Theming Parity, Token-Driven Tests, and Cached Visual Diff"
---

# Tasks: Theming Parity, Token-Driven Tests, and Cached Visual Diff

**Input**: Design documents from `/specs/008-theming-parity-and-visual-diff/`

**Prerequisites**: [plan.md](plan.md), [spec.md](spec.md), [research.md](research.md), [data-model.md](data-model.md), [contracts/](contracts/), [quickstart.md](quickstart.md)

**Tests**: Tests are MANDATORY for token invariants, validation callout layout, `TokenGen --watch`, Blazor AxeCore/CSP coverage, and `A2Ui.VisualDiff` (`.specify/memory/constitution.md`, Principle III). Write failing tests FIRST before production implementation.

**Organization**: Tasks are grouped into standalone vertical slices (Setup + Foundational, each User Story P1–P5, and Polish). Each slice ends with a verification gate, a fresh-context review gate (`code-reviewer` + `cupid-reviewer`), and an explicit-path auto-commit before the next slice begins. Up to 3 parallel subagents may run concurrently on disjoint `[P]` tasks.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies on incomplete tasks)
- **[Story]**: Which user story this task belongs to (`US1`–`US5`; omitted on Setup, Foundational, and Polish phases)
- Every task includes exact file paths and explicit `data-model.md` citations for constrained fields

## Path Conventions

- **Libraries**: `src/A2Ui.Avalonia/`, `src/A2Ui.Blazor/`
- **Tools**: `tools/A2Ui.TokenGen/`, `tools/A2Ui.VisualDiff/`, `tools/verify.{ps1,sh}`, `tools/visual-diff.{ps1,sh}`
- **Tests**: `tests/A2Ui.Core.Tests/`, `tests/A2Ui.Avalonia.Tests/`, `tests/A2Ui.Avalonia.VisualTests/`, `tests/A2Ui.Blazor.E2E.Tests/`, `tests/A2Ui.TestHelpers/`
- **Samples**: `samples/A2Ui.Gallery.Shared/`

---

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Package management, gitignore rules, and solution wiring required across subsequent phases.

- [X] T001 Add CPM entries `Avalonia.Skia` (`12.2.2`), `SkiaSharp` (`3.119.4`), and `SkiaSharp.NativeAssets.Linux` (`3.119.4`) to `Directory.Packages.props` (matching transitive graph of `Avalonia.Skia 12.2.2`; zero inline versions in `.csproj` files)
- [X] T002 [P] Add `/.visual-cache/` ignore entry to `.gitignore` alongside `/_site/` and `/.composer-src/`
- [X] T003 [P] Add `<ProjectReference Include="../../tools/A2Ui.TokenGen/A2Ui.TokenGen.csproj" />` to `tests/A2Ui.TestHelpers/A2Ui.TestHelpers.csproj` and register `tools/A2Ui.TokenGen/A2Ui.TokenGen.csproj` under `<Folder Name="/tools/">` in `A2Ui.Wasm.slnx`

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Shared token-lookup helper and deterministic visual showcase payload matrix used by US1–US4.

**⚠️ CRITICAL**: No user story work begins until Setup + Foundational passes verification, review, and commit.

- [X] T004 Create `tests/A2Ui.TestHelpers/DesignTokenTestHelper.cs` loading `tokens/fluent2.tokens.json` and `tokens/composer.tokens.json` via public `TokenParser.ParseFile` and `TokenParser.Resolve` with independent primitive formatting (`GetHexRgb`, `GetHexArgb`, `GetCssRgb`, `GetCssValue`, `GetDimensionPx`, `GetFontWeight`; zero Avalonia dependency)
- [X] T005 [P] Create `samples/A2Ui.Gallery.Shared/VisualShowcase/ThemeShowcaseMatrix.cs` defining the 4 deterministic showcase scenarios (`kitchen-sink` reusing `GalleryKitchenSink.CreateBasicCatalogMessages()`, `nested-cards`, `button-variants`, `validation-callouts`) and canonical `<renderer>-<host>-<preset>-<mode>-<scenario>.png` naming (`1024×900` baseline) per `data-model.md` (`ThemeShowcaseMatrix.ScenarioId`)
- [X] T006 Add unit tests for `DesignTokenTestHelper` and `ThemeShowcaseMatrix` in `tests/A2Ui.Core.Tests/DesignTokenTestHelperTests.cs` (depends on `T004` and `T005`; verifying alias/mode resolution, independent formatting, and canonical scenario IDs per `data-model.md` `ThemeShowcaseMatrix.ScenarioId`)
- [X] T007 Verification gate (Setup + Foundational): `tools/verify.ps1` (or `bash tools/verify.sh`) and `dotnet format A2Ui.Wasm.slnx --verify-no-changes` pass with zero warnings
- [X] T008 Review gate (Setup + Foundational): fresh-context read-only review (`code-reviewer` running `code-review-and-quality` + `cupid-reviewer`) of the phase diff against `T001`–`T006`, `plan.md`, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or helper already exists in `src/`; fix blocking findings and re-run verification
- [X] T009 Auto-commit (Setup + Foundational): verify `git status --short` has no unrelated changes, stage only Phase 1–2 files by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: Foundation ready — user story implementation proceeds in priority order (P1 → P5).

---

## Phase 3: User Story 1 — Avalonia Fluent 2 Token Parity, Line-Height Safety, and Unused-Token Guard (Priority: P1) 🎯 MVP

**Goal**: Wire all 13 genuinely missing Avalonia Fluent 2 / Composer tokens (including per-message `Border` validation callouts and internal `A2UiSpacing` helper), omit the 2 unitless CSS `font.lineHeight.*` tokens from Avalonia XAML emission (`70` Avalonia keys = `60` wired + `10` allowlisted), and enforce a Tier 0 unused-token invariant across both renderers.

**Independent Test**: Run `tools/A2Ui.TokenGen --check`, `A2Ui.Core.Tests` (`UnusedTokenInvariantTests`, `DesignTokenTests`), and `A2Ui.Avalonia.Tests` (`DefaultStylesTests`, `CheckHelperTests`, `V10ComponentUpdatesTests`, `DateTimeInputCatalogEntryTests`, `BasicControlsContractSuite`) to verify all 13 gaps are wired, `font.lineHeight.*` is omitted from Avalonia XAML, and any unallowlisted unused token fails immediately.

### Tests for User Story 1 (write FIRST — confirm FAIL before implementation)

- [ ] T010 [P] [US1] Create `tests/A2Ui.Core.Tests/UnusedTokenInvariantTests.cs` enforcing zero unallowlisted unused tokens and zero stale allowlist entries across `src/A2Ui.Avalonia/` (`70` emitted keys = `60` wired + `10` allowlisted) and `src/A2Ui.Blazor/` (`74` emitted keys = `72` wired + `2` allowlisted), citing `data-model.md` (`DesignTokenCatalog`, `RendererTokenAllowlist`)
- [ ] T011 [P] [US1] Add failing assertions in `tests/A2Ui.Core.Tests/DesignTokenTests.cs` verifying `A2UiFontLineHeightHeading` and `A2UiFontLineHeightBody` are omitted from `src/A2Ui.Avalonia/Themes/A2UiTokens.axaml` (`70` keys) and `src/A2Ui.Avalonia/Themes/A2UiComposerTokens.axaml` (`44` keys) while `--a2ui-font-line-height-heading` and `--a2ui-font-line-height-body` remain in `src/A2Ui.Blazor/wwwroot/css/a2ui-tokens.css` (`74` keys), citing `data-model.md` (`DesignTokenCatalog`)
- [ ] T012 [P] [US1] Add failing Avalonia styling tests in `tests/A2Ui.Avalonia.Tests/Catalog/DefaultStylesTests.cs` exercising all 13 newly wired Avalonia tokens (`A2UiControlDividerSpacing`, `A2UiSpaceM`, `A2UiRadiusControl`, `A2UiColorDangerBorderBrush`, `A2UiSpaceXs`, `A2UiSpaceS`, `A2UiSpaceL`, `A2UiControlMinHeight`, `A2UiColorDangerSurfaceBrush`, `A2UiColorWarningSurfaceBrush`, `A2UiColorWarningBorderBrush`, `A2UiColorInfoSurfaceBrush`, `A2UiColorInfoBorderBrush`) across Fluent 2, Composer, and `UseDefaultStyles = false`

### Implementation for User Story 1

- [ ] T013 [US1] Update `tools/A2Ui.TokenGen/TokenEmitters.cs` (`EmitAvalonia`) to exclude `font.lineHeight.heading` and `font.lineHeight.body` via `s_avaloniaOmittedPaths` (keeping `TokenParser.ToAvaloniaKey` unchanged), and regenerate `src/A2Ui.Avalonia/Themes/A2UiTokens.axaml` (`70` keys) and `src/A2Ui.Avalonia/Themes/A2UiComposerTokens.axaml` (`44` keys) per `contracts/token-parity-and-tokengen-cli.md` and `data-model.md` (`DesignTokenCatalog`)
- [ ] T014 [P] [US1] Create internal `src/A2Ui.Avalonia/Themes/A2UiSpacing.cs` implementing `UniformPaddingProperty`, `VerticalMarginProperty`, and `HorizontalMarginProperty` (`StyledProperty<double>`, setting `Thickness` at `BindingPriority.Style` and clearing on `double.IsNaN`) per `contracts/token-parity-and-tokengen-cli.md`
- [ ] T015 [US1] Update `src/A2Ui.Avalonia/Catalog/Entries/CheckHelper.cs`, `src/A2Ui.Avalonia/Catalog/Entries/DisplayCatalogEntries.cs`, `src/A2Ui.Avalonia/Catalog/Entries/InputCatalogEntries.cs`, `src/A2Ui.Avalonia/Catalog/Entries/InteractiveCatalogEntries.cs`, `src/A2Ui.Avalonia/Catalog/Entries/LayoutCatalogEntries.cs`, and `src/A2Ui.Avalonia/A2UiRenderer.cs` to wrap failing validation messages in per-message `Border.ValidationError`/`ValidationWarning`/`ValidationInfo` callouts (keeping `TextBlock.Validation*` inside) and replace hardcoded local `Spacing`/`Margin` assignments with style classes (preserving `InteractiveCatalogEntries.cs:79` `Spacing = 6`) per `contracts/token-parity-and-tokengen-cli.md`
- [ ] T016 [US1] Wire all 13 Avalonia parity tokens in `src/A2Ui.Avalonia/Themes/A2UiDefaultStyles.axaml` and `src/A2Ui.Avalonia/Themes/A2UiComposerStyles.axaml` (replacing literal `Padding="16"` with `themes:A2UiSpacing.UniformPadding="{DynamicResource A2UiSpaceL}"` and `Button.ModalClose` `Padding="4"` with `A2UiSpaceXs`, styling `Border.Validation*` and `A2UiControlMinHeight`, and keeping zero `Avalonia.Themes.*` dependencies) per `contracts/token-parity-and-tokengen-cli.md`
- [ ] T017 [US1] Update the 5 affected `CheckHelper` visual-tree test/driver files (`tests/A2Ui.Avalonia.Tests/Contract/AvaloniaHeadlessTestDriver.cs`, `tests/A2Ui.Avalonia.Tests/Catalog/CheckHelperTests.cs`, `tests/A2Ui.Avalonia.Tests/Catalog/V10ComponentUpdatesTests.cs`, `tests/A2Ui.Avalonia.Tests/UpstreamRefinementsAndAdapterConformanceTests.cs`, `tests/A2Ui.Avalonia.Tests/Catalog/DateTimeInputCatalogEntryTests.cs`) to unwrap `Border` → `TextBlock` validation callouts
- [ ] T018 [US1] Verification gate (User Story 1): `tools/verify.ps1` (or `bash tools/verify.sh`) passes with zero warnings
- [ ] T019 [US1] Review gate (User Story 1): fresh-context read-only review (`code-reviewer` + `cupid-reviewer`) of the phase diff against `T010`–`T017`, `contracts/token-parity-and-tokengen-cli.md`, and `.specify/memory/constitution.md`; check mutation sensitivity and helper reuse; fix blocking findings and re-run verification
- [ ] T020 [US1] Auto-commit (User Story 1): verify `git status --short` has no unrelated changes, stage only US1 files by explicit path, commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: User Story 1 (MVP) is complete, verified, reviewed, and committed.

---

## Phase 4: User Story 2 — Token-Driven Test Assertions and Optional TokenGen Watch Mode (Priority: P2)

**Goal**: Eliminate hardcoded Fluent 2 / Composer hex, RGB, and pixel literals across 4 test suites (deriving values from `DesignTokenTestHelper`), preserve the 80-pair WCAG 2.2 AA contrast suite and synthetic override/formatter tests, and add opt-in `--watch` mode to `tools/A2Ui.TokenGen`.

**Independent Test**: Temporarily modify a WCAG-compliant token in `tokens/fluent2.tokens.json`, regenerate with `tools/A2Ui.TokenGen`, verify all 4 refactored suites pass with 0 literal edits (then revert), and confirm `RunWatch` tests handle valid edits, malformed JSON, and cancellation cleanly with 0 `.tmp` files.

### Tests for User Story 2 (write FIRST — confirm FAIL before implementation)

- [ ] T021 [P] [US2] Add failing unit tests in `tests/A2Ui.Core.Tests/DesignTokenTests.cs` for `tools/A2Ui.TokenGen --watch` (`RunWatch` initial emit, valid edit atomic regeneration, malformed JSON stderr logging preserving previous valid artifacts and 0 `.tmp` files, clean cancellation exit `0`, `--check --watch` exit `1`) per `contracts/token-parity-and-tokengen-cli.md`

### Implementation for User Story 2

- [ ] T022 [US2] Implement `--watch`, shared `WriteArtifacts`, and `internal static int RunWatch(...)` (`FileSystemWatcher` on `tokens/` handling `Changed`/`Created`/`Renamed`, ~150 ms debounce, 3×30 ms `IOException` retry, `Console.CancelKeyPress`) in `tools/A2Ui.TokenGen/Program.cs` per `contracts/token-parity-and-tokengen-cli.md` (zero MSBuild `BeforeTargets`)
- [ ] T023 [US2] Refactor hardcoded Fluent 2 / Composer literals in `tests/A2Ui.Core.Tests/DesignTokenTests.cs` to derive from `DesignTokenTestHelper` (after `T021`–`T022`; preserving synthetic rem/padding unit tests, `s_retiredV04TokenKeys`, and 80-pair `DesignTokenContrastTests`)
- [ ] T024 [P] [US2] Refactor hardcoded Fluent 2 / Composer literals in `tests/A2Ui.Avalonia.Tests/Catalog/DefaultStylesTests.cs` and `tests/A2Ui.Avalonia.Tests/Themes/DualThemeCompatibilityTests.cs` to derive from `DesignTokenTestHelper` (preserving synthetic overrides `#123456`, `#654321`, `12`, `14` and structural chrome assertions)
- [ ] T025 [P] [US2] Refactor hardcoded Fluent 2 / Composer computed color and px assertions in `tests/A2Ui.Blazor.E2E.Tests/Suites/CspAndAccessibilityAxeE2eTests.cs` to derive from `DesignTokenTestHelper` (preserving synthetic `rgb(18, 52, 86)` / `14px` override test)
- [ ] T026 [US2] Verification gate (User Story 2): run a temporary WCAG-valid token edit smoke check proving 0 test literal edits (revert cleanly), then confirm `tools/verify.ps1 -E2E` (or `bash tools/verify.sh --e2e`) passes with zero warnings
- [ ] T027 [US2] Review gate (User Story 2): fresh-context read-only review (`code-reviewer` + `cupid-reviewer`) of the phase diff against `T021`–`T025`, `contracts/token-parity-and-tokengen-cli.md`, and `.specify/memory/constitution.md`; check mutation sensitivity and helper reuse; fix blocking findings and re-run verification
- [ ] T028 [US2] Auto-commit (User Story 2): verify `git status --short` has no unrelated changes, stage only US2 files by explicit path, commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: User Stories 1 and 2 are both independently verified, reviewed, and committed.

---

## Phase 5: User Story 3 — Isolated Headless Avalonia Skia Rendering and Expanded Blazor AxeCore Coverage (Priority: P3)

**Goal**: Isolate real headless Avalonia Skia rendering (`UseSkia()`, `UseHeadlessDrawing = false`, `WithInterFont()`) in `tests/A2Ui.Avalonia.VisualTests/` (`0` skipped Skia tests), keep `tests/A2Ui.Avalonia.Tests/` fast with `UseHeadlessDrawing = true`, exclude `Category=Visual` from Tier 0/1 while adding a path-filtered `tier2-avalonia-visual` CI job, and expand Blazor `AxeCore` scans to `a2ui-composer.css` (Light & Dark) and interactive states.

**Independent Test**: Run `tools/verify.ps1 -Visual` (0 skipped Skia tests, non-null non-blank frames), `tools/verify.ps1` (excludes `Category=E2E` and `Category=Visual`), and `tools/verify.ps1 -E2E` (0 WCAG 2.2 AA and 0 CSP violations on Composer Light/Dark + interactive states).

- [ ] T029 [US3] Create `tests/A2Ui.Avalonia.VisualTests/A2Ui.Avalonia.VisualTests.csproj` (`net10.0`, `IsPackable=false`, `IsTestProject=true`, MTP runner settings, CPM references to `Avalonia.Skia`, `Avalonia.Fonts.Inter`, `Avalonia.Themes.Fluent`, `Avalonia.Themes.Fluent2`, `Avalonia.Headless.XUnit`, `xunit.v3`, project references to `A2Ui.Avalonia`, `A2Ui.Gallery.Shared`, `A2Ui.TestHelpers`), create `tests/A2Ui.Avalonia.VisualTests/VisualTestApp.cs` (`.UseSkia()`, `UseHeadlessDrawing = false`, `.WithInterFont()`), and register it under `<Folder Name="/tests/">` in `A2Ui.slnx`
- [ ] T030 [US3] Move `tests/A2Ui.Avalonia.Tests/E2E/AvaloniaSkiaFrameSmokeTests.cs` to `tests/A2Ui.Avalonia.VisualTests/AvaloniaSkiaFrameSmokeTests.cs`, update its namespace from `Blazejewicz.A2Ui.Avalonia.Tests.E2E` to `Blazejewicz.A2Ui.Avalonia.VisualTests` (avoiding `IDE0130`), retag `[Trait("Category", "NightlySkia")]` → `[Trait("Category", "Visual")]`, and assert non-null, non-blank pixel data with 0 skipped tests while retaining `UseHeadlessDrawing = true` in `tests/A2Ui.Avalonia.Tests/TestApp.cs`
- [ ] T031 [P] [US3] Update `tools/verify.ps1`, `tools/verify.sh`, and `.github/workflows/ci.yml` to exclude both `Category=E2E` and `Category=Visual` from Tier 0/1 runs (`--filter-not-trait Category=E2E --filter-not-trait Category=Visual --ignore-exit-code 8`), add `-Visual` / `--visual` to `tools/verify.{ps1,sh}`, and add the path-filtered `tier2-avalonia-visual` job in `.github/workflows/ci.yml` (push to `main` and PRs touching `src/`, `tokens/`, `tests/`, `samples/A2Ui.Gallery.Shared/`, `tools/A2Ui.TokenGen/`, `tools/A2Ui.VisualDiff/`, `Directory.Build.*`, `Directory.Packages.props`, `global.json`, `A2Ui.slnx`, or `.github/workflows/ci.yml`)
- [ ] T032 [P] [US3] Expand `tests/A2Ui.Blazor.E2E.Tests/Suites/CspAndAccessibilityAxeE2eTests.cs` with `AxeWcag22Aa_ComposerOverlay_NestedCardsButtonsAndValidation_HasNoViolationsAsync` (Light/Dark `a2ui-composer.css`) and `AxeWcag22Aa_InteractiveStates_TabsModalChipsAndValidation_HasNoViolationsAsync` (Fluent 2 + Composer × Light/Dark across active tabs, toggled chips, validation callouts, and open `<dialog>` modal, asserting 0 CSP violations before `RunWcag22AaScanAsync`)
- [ ] T033 [US3] Verification gate (User Story 3): `tools/verify.ps1 -E2E -Visual` (or `bash tools/verify.sh --e2e --visual`) passes with zero warnings and zero skipped Skia tests
- [ ] T034 [US3] Review gate (User Story 3): fresh-context read-only review (`code-reviewer` + `cupid-reviewer`) of the phase diff against `T029`–`T032`, `plan.md`, and `.specify/memory/constitution.md`; check mutation sensitivity and helper reuse; fix blocking findings and re-run verification
- [ ] T035 [US3] Auto-commit (User Story 3): verify `git status --short` has no unrelated changes, stage only US3 files by explicit path, commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: User Stories 1, 2, and 3 are all independently verified, reviewed, and committed.

---

## Phase 6: User Story 4 — Fast Cached Same-OS Before/After Visual Diff Workflow (Priority: P4)

**Goal**: Deliver pure `.NET` `tools/A2Ui.VisualDiff/` (zero npm deps), opt-in `Layer=VisualCapture` screenshot hooks for both renderers (32 Avalonia + 16 Blazor PNGs), warm-worktree cached wrapper scripts (`tools/visual-diff.{ps1,sh}`), and manual `workflow_dispatch` CI workflow (`.github/workflows/visual-diff.yml`).

**Independent Test**: Run `tools/visual-diff.ps1 -Base HEAD -Renderer all -FailOnDiff` (0.00% diff, exit 0), timed warm single-renderer filtered diff (`<= 15 s`), temporary single-token tweak (`> 0%` diff on both renderers, reverted afterward), zero-match `--filter` (exit 2), and confirm 0 PNGs in `git status`.

- [ ] T036 [US4] Create `tools/A2Ui.VisualDiff/A2Ui.VisualDiff.csproj` (`net10.0`, `OutputType=Exe`, `IsPackable=false`, CPM references to `SkiaSharp` and `SkiaSharp.NativeAssets.Linux`, `<InternalsVisibleTo Include="A2Ui.Avalonia.VisualTests" />`), register it under `<Folder Name="/tools/">` in `A2Ui.slnx`, and add its `<ProjectReference>` to `tests/A2Ui.Avalonia.VisualTests/A2Ui.Avalonia.VisualTests.csproj`
- [ ] T037 [US4] Add failing unit tests in `tests/A2Ui.Avalonia.VisualTests/VisualDiffTests.cs` (`[Trait("Category", "Visual")]`) testing `PngDiffEngine`, `HtmlReportWriter`, and `Program.Main` exit codes (`0`, `1` on `--fail-on-diff`, `2` on usage / 0 matched scenarios), citing `data-model.md` (`VisualDiffEntry.ScenarioId`, `VisualDiffEntry.Renderer`, `VisualDiffEntry.BeforeWidth`, `VisualDiffEntry.BeforeHeight`, `VisualDiffEntry.AfterWidth`, `VisualDiffEntry.AfterHeight`, `VisualDiffEntry.DimensionMismatch`, `VisualDiffEntry.TotalPixels`, `VisualDiffEntry.ChangedPixels`, `VisualDiffEntry.ChangedPercent`, `VisualDiffEntry.BeforeDataUri`, `VisualDiffEntry.AfterDataUri`, `VisualDiffEntry.HeatmapDataUri`)
- [ ] T038 [US4] Implement `tools/A2Ui.VisualDiff/PngDiffEngine.cs`, `tools/A2Ui.VisualDiff/HtmlReportWriter.cs`, and `tools/A2Ui.VisualDiff/Program.cs` per `contracts/visual-diff-cli-and-matrix.md` and `data-model.md` (`VisualDiffEntry.ScenarioId`, `VisualDiffEntry.Renderer`, `VisualDiffEntry.BeforeWidth`, `VisualDiffEntry.BeforeHeight`, `VisualDiffEntry.AfterWidth`, `VisualDiffEntry.AfterHeight`, `VisualDiffEntry.DimensionMismatch`, `VisualDiffEntry.TotalPixels`, `VisualDiffEntry.ChangedPixels`, `VisualDiffEntry.ChangedPercent`, `VisualDiffEntry.BeforeDataUri`, `VisualDiffEntry.AfterDataUri`, `VisualDiffEntry.HeatmapDataUri`)
- [ ] T039 [P] [US4] Add `tests/A2Ui.Avalonia.VisualTests/ThemeShowcaseCaptureTests.cs` (`[Trait("Category", "Visual")]`, `[Trait("Layer", "VisualCapture")]`) rendering all 32 Avalonia Theme Showcase Matrix scenarios (asserting non-null, non-blank frames; writing PNGs only when `A2UI_VISUAL_CAPTURE_DIR` is set and respecting `A2UI_VISUAL_FILTER`) per `contracts/visual-diff-cli-and-matrix.md` and `data-model.md` (`ThemeShowcaseMatrix.ScenarioId`)
- [ ] T040 [P] [US4] Add `tests/A2Ui.Blazor.E2E.Tests/Suites/ThemeShowcaseCaptureE2eTests.cs` (`[Trait("Category", "Visual")]`, `[Trait("Layer", "VisualCapture")]`, no `Category=E2E`) capturing all 16 Blazor Theme Showcase Matrix scenarios via 1-navigation 4-cell capture on `/test-harness/{sessionId}` (`DeviceScaleFactor=1`, `ReducedMotion.Reduce`, `Animations.Disabled`, `document.fonts.ready`, `example.com` route interception, `.a2ui-surface` screenshot, writing only when `A2UI_VISUAL_CAPTURE_DIR` is set and respecting `A2UI_VISUAL_FILTER`) per `contracts/visual-diff-cli-and-matrix.md` and `data-model.md` (`ThemeShowcaseMatrix.ScenarioId`)
- [ ] T041 [P] [US4] Implement `tools/visual-diff.ps1` and `tools/visual-diff.sh` with `.visual-cache/<baseSha7>/<renderer>/` caching + `.complete` markers, single warm reusable `.visual-cache/worktree/` (`--disable-build-servers` / `-p:UseSharedCompilation=false`), preflight check failing fast with an actionable message if `--base <ref>` predates `tests/A2Ui.Avalonia.VisualTests/` or `ThemeShowcaseCaptureE2eTests.cs`, auto-scoped `--renderer`, `--filter`, `--fail-on-diff`, `--refresh-base`, and `--out` per `contracts/visual-diff-cli-and-matrix.md` and `data-model.md` §4 (`Local cache layout`)
- [ ] T042 [P] [US4] Add manual opt-in `.github/workflows/visual-diff.yml` (`on: workflow_dispatch` with `base_ref`, `renderer`, `filter` inputs, installing Playwright Chromium, running `tools/visual-diff.sh`, uploading `.visual-cache/report/index.html` artifact) per `contracts/visual-diff-cli-and-matrix.md`
- [ ] T043 [US4] Run `tools/visual-diff.ps1` self-checks (clean tree `-FailOnDiff` = `0.00%`, warm single-renderer filtered diff `<= 15 s`, temporary single-token tweak `> 0%` on both renderers then reverted, zero-match `--filter` exit `2`, 0 PNGs in `git status`) and run verification gate `tools/verify.ps1 -E2E -Visual` with zero warnings
- [ ] T044 [US4] Review gate (User Story 4): fresh-context read-only review (`code-reviewer` + `cupid-reviewer`) of the phase diff against `T036`–`T042`, `contracts/visual-diff-cli-and-matrix.md`, and `.specify/memory/constitution.md`; check mutation sensitivity and helper reuse; fix blocking findings and re-run verification
- [ ] T045 [US4] Auto-commit (User Story 4): verify `git status --short` has no unrelated changes, stage only US4 files by explicit path, commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: User Stories 1–4 are all independently verified, reviewed, and committed.

---

## Phase 7: User Story 5 — `0.7.0` Lock-Step Release Readiness and Theming Documentation (Priority: P5)

**Goal**: Advance `<VersionPrefix>` from `0.6.0` to `0.7.0` for the 5 `lock-step:a2ui` packages (keeping the 3 preview Composer packages at `0.2.0-preview.1`) and synchronize `docs/theming.md`, `README.md`, `docs/getting-started.md`, `AGENTS.md`, and `CHANGELOG.md`.

**Independent Test**: Run `tools/pack.ps1 -Local` (confirming `0.7.0-local.*` lock-step `.nuspec` pins and `0.2.0-preview.1` Composer independence) and `tools/verify.ps1 -E2E -Wasm -Visual`, and inspect all updated docs for accuracy.

- [ ] T046 [US5] Advance `<VersionPrefix>` in `Directory.Build.props` from `0.6.0` to `0.7.0` while verifying `src/A2Ui.Composer*/A2Ui.Composer*.csproj` remain independent at `0.2.0-preview.1` without `<LockStepTrain>`, citing `data-model.md` (`LockStepReleaseTrain`)
- [ ] T047 [P] [US5] Update `docs/theming.md` (13 newly wired Avalonia tokens, CSS-only `font.lineHeight.*` omission → 70 Avalonia keys / 10 allowlisted + 2 Blazor palette-only keys, `A2Ui.TokenGen --watch`, `A2Ui.Avalonia.VisualTests`, `tools/visual-diff`), `README.md` (`0.6.0` → `0.7.0` package table), and `docs/getting-started.md` (`0.6.0` → `0.7.0` package table)
- [ ] T048 [P] [US5] Update `AGENTS.md` (`A2Ui.Avalonia.VisualTests/`, `tools/A2Ui.VisualDiff/`, `tools/visual-diff.{ps1,sh}`, `--filter-not-trait Category=Visual` + `-Visual`/`--visual` commands) and finalize `## [0.7.0] - 2026-12-28` in `CHANGELOG.md`
- [ ] T049 [US5] Verification gate (User Story 5): `tools/pack.ps1 -Local` (confirming `0.7.0-local.*` lock-step `.nuspec` pins) and `tools/verify.ps1 -E2E -Wasm -Visual` pass with zero warnings
- [ ] T050 [US5] Review gate (User Story 5): fresh-context read-only review (`code-reviewer` + `cupid-reviewer`) of the phase diff against `T046`–`T048`, `plan.md`, and `.specify/memory/constitution.md`; fix blocking findings and re-run verification
- [ ] T051 [US5] Auto-commit (User Story 5): verify `git status --short` has no unrelated changes, stage only US5 files by explicit path, commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: All 5 user stories are complete, verified, reviewed, and committed.

---

## Phase 8: Polish & Cross-Cutting Concerns

**Purpose**: Full quickstart validation, repository hygiene sweep, and final post-implementation `cupid` review over `main...HEAD`.

- [ ] T052 Run all validation scenarios in `specs/008-theming-parity-and-visual-diff/quickstart.md` and verify 0 edits to read-only upstream files (`specification/`, `catalogs/basic/v1/`, `conformance/`), 0 SpecKit IDs in source comments, and 0 PNG binaries tracked by git
- [ ] T053 Verification gate (Polish): `tools/verify.ps1 -E2E -Wasm -Visual` passes with zero warnings
- [ ] T054 Final review gate (Polish): fresh-context read-only `code-reviewer` (`code-review-and-quality`) + mandatory `after_implement` `cupid-reviewer` over `main...HEAD`, verifying every finding (`confirmed`/`refuted` with `file:line`) and fixing any blocking issues (re-running verification if modified)
- [ ] T055 Auto-commit (Polish): verify `git status --short` has no unrelated changes, stage only Polish files (if any) by explicit path, commit with a descriptive message, never use `--no-verify`, never push

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: No dependencies — starts immediately.
- **Foundational (Phase 2)**: Depends on Setup (`T001`–`T003`) — BLOCKS all user stories.
- **User Story 1 (Phase 3, P1 — MVP)**: Depends on Foundational (`T004`–`T009`).
- **User Story 2 (Phase 4, P2)**: Depends on US1 (`T010`–`T020`, specifically `A2UiTokens.axaml` 70-key output and `A2UiComposerStyles.axaml` `A2UiSpaceL` wiring so `DefaultStylesTests.cs:129` derives cleanly).
- **User Story 3 (Phase 5, P3)**: Depends on US2 (`T025` modifies `CspAndAccessibilityAxeE2eTests.cs`, which `T032` extends).
- **User Story 4 (Phase 6, P4)**: Depends on US3 (`A2Ui.Avalonia.VisualTests` created in `T029` hosts `VisualDiffTests.cs` and `ThemeShowcaseCaptureTests.cs`).
- **User Story 5 (Phase 7, P5)**: Depends on US1–US4 (documents and ships all completed Milestone 8 features as `0.7.0`).
- **Polish (Phase 8)**: Depends on US5 (`T046`–`T051`).

### Within Each User Story

- Tests FIRST (confirm red before green) → implementation → Verification gate → Review gate (`code-reviewer` + `cupid-reviewer`) → Auto-commit before moving to the next phase.

### Parallel Opportunities (up to 3 subagents per wave)

- **Setup**: `T002` and `T003` run in parallel alongside or right after `T001`.
- **Foundational**: `T004` and `T005` run in parallel (different files), then `T006`.
- **US1**: Test tasks `T010`, `T011`, `T012` run in parallel (3 disjoint files); `T014` (`A2UiSpacing.cs`) runs in parallel with `T013` (`TokenEmitters.cs`).
- **US2**: `T021` (`DesignTokenTests.cs`), `T024` (`DefaultStylesTests.cs` + `DualThemeCompatibilityTests.cs`), and `T025` (`CspAndAccessibilityAxeE2eTests.cs`) run in parallel; `T023` runs sequentially after `T021`–`T022`.
- **US3**: `T031` (`verify.{ps1,sh}`, `ci.yml`) and `T032` (`CspAndAccessibilityAxeE2eTests.cs`) run in parallel with `T029`–`T030`.
- **US4**: `T039` (Avalonia capture), `T040` (Blazor capture), `T041` (`visual-diff.{ps1,sh}`), and `T042` (`visual-diff.yml`) run in parallel across disjoint files (up to 3 concurrent subagents).
- **US5**: `T047` (`docs/theming.md`, `README.md`, `docs/getting-started.md`) and `T048` (`AGENTS.md`, `CHANGELOG.md`) run in parallel after `T046`.

---

## Implementation Strategy

### MVP First (User Story 1 Only)

1. Complete Phase 1: Setup + Phase 2: Foundational (verify, review, commit).
2. Complete Phase 3: User Story 1 (verify, review, commit).
3. **STOP and VALIDATE**: Confirm all 13 Avalonia parity tokens are wired, `font.lineHeight.*` is omitted from Avalonia XAML (`70` keys), and `UnusedTokenInvariantTests` passes.

### Incremental Delivery

1. Setup + Foundational → clean baseline commit.
2. US1 (P1) → Avalonia token parity & unused-token guard (MVP).
3. US2 (P2) → Token-driven tests & `TokenGen --watch`.
4. US3 (P3) → Isolated Skia visual tests & expanded Blazor AxeCore.
5. US4 (P4) → Pure `.NET` cached same-OS visual diff workflow.
6. US5 (P5) → `0.7.0` lock-step bump & updated docs.
7. Polish → `quickstart.md` validation, full `-E2E -Wasm -Visual` gate, and final `cupid` review.

---

## Notes

- `[P]` tasks touch different files with no ordering dependency.
- Search `src/` before adding new helpers, constants, or validation checks; reuse existing types/members (`TokenParser`, `GalleryKitchenSink`, `BasicCatalogSchemaLoader`).
- Do NOT write SpecKit planning IDs or filenames (`FR-nnn`, `SC-nnn`, `US<n>`, `T001`, `research.md`, `plan.md`, `tasks.md`) in C#, Razor, or JS comments.
- One auto-commit per completed standalone vertical slice, staged by explicit path; never push, never use `--no-verify`.
- Do NOT modify read-only upstream files under `specification/`, `catalogs/basic/v1/`, or `conformance/`.
