---

description: "Task list for Human-Facing Documentation Overhaul"
---

# Tasks: Human-Facing Documentation Overhaul

**Input**: Design documents from `/specs/010-human-facing-docs-overhaul/`

**Prerequisites**: `plan.md` (required), `spec.md` (required for user stories), `research.md`, `data-model.md`, `contracts/`, `quickstart.md`

**Tests**: Tests are included per `.specify/memory/constitution.md` Principle III and `spec.md` (`FR-003`, `FR-009`, `FR-013`–`FR-016`, `FR-018`): failing tests are written first for `PngFramingEngine`, `QuickstartSnippetTests`, and `GitHubPagesStaticSiteE2eTests`, and all 4 new Tier 0 documentation invariants execute offline in `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs`.

**Organization**: Tasks are grouped into standalone vertical slices (Setup + Foundational, each User Story, and Polish). Each slice ends with a verification gate, a fresh-context review gate, and an explicit-path auto-commit before the next slice begins.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies)
- **[Story]**: Which user story this task belongs to (e.g., `US1`, `US2`, `US3`, `US4`, `US5`)
- Include exact file paths in descriptions

## Path Conventions

- **Libraries & packaging**: `Directory.Build.props`, `src/Directory.Build.props`, `src/PackageReadme.md`
- **Tooling**: `tools/A2Ui.VisualDiff/`, `tools/assemble-pages.ps1`, `tools/assemble-pages.sh`
- **Static showcase**: `site/index.html`, `site/css/site.css`, `site/images/`
- **Tests**: `tests/A2Ui.Core.Tests/`, `tests/A2Ui.Blazor.Tests/`, `tests/A2Ui.Avalonia.Tests/`, `tests/A2Ui.Avalonia.VisualTests/`, `tests/A2Ui.Wasm.E2E.Tests/`
- **Docs & community**: `README.md`, `CONTRIBUTING.md`, `NOTICE`, `TELEMETRY.md`, `AGENTS.md`, `docs/*.md`, `samples/*/README.md`, `.github/ISSUE_TEMPLATE/`, `.github/PULL_REQUEST_TEMPLATE.md`

---

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Local ignore rule hygiene and baseline confirmation before making documentation or tooling edits.

- [X] T001 Add `/docs/ideas/` ignore rule in `.gitignore` consistent with `/docs/assessment/` and `/tasks/` (per `data-model.md` `ContributorAndReferenceArtifact.Path` and `ContributorAndReferenceArtifact.Key Validation / Constraints` for `.gitignore`)
- [X] T002 [P] Verify baseline build/test cleanliness and confirm zero modifications to read-only upstream trees (`specification/`, `catalogs/basic/v1/`, `conformance/`) and root `LICENSE`

---

## Phase 2: Foundational (Blocking Prerequisites — Visual Framing CLI)

**Purpose**: Deterministic SkiaSharp PNG framing CLI subcommand in `tools/A2Ui.VisualDiff` needed by User Story 2 screenshot generation.

**CRITICAL**: No User Story 2 screenshot framing can begin until this phase is complete.

- [X] T003 Write failing unit tests first for `PngFramingEngine` and `Program.Main(["frame", ...])` (margin trimming, uniform padding, uniform-image fallback, `--max-width` downscaling, `--tolerance`, `--max-bytes` exit code `1`, invalid args exit code `2`) in `tests/A2Ui.Avalonia.VisualTests/VisualDiffTests.cs` per `contracts/visual-framing-cli.md`
- [X] T004 Widen `PngDiffEngine.DecodeNormalized` from `private static` to `internal static` in `tools/A2Ui.VisualDiff/PngDiffEngine.cs`
- [X] T005 Implement deterministic SkiaSharp framing engine in `tools/A2Ui.VisualDiff/PngFramingEngine.cs` implementing `data-model.md` (`PngFramingRequest.InputPath`, `PngFramingRequest.OutputPath`, `PngFramingRequest.Padding`, `PngFramingRequest.MaxWidth`, `PngFramingRequest.MaxBytes`, `PngFramingRequest.Tolerance`, `PngFramingResult.TrimX`, `PngFramingResult.TrimY`, `PngFramingResult.TrimWidth`, `PngFramingResult.TrimHeight`, `PngFramingResult.OutputWidth`, `PngFramingResult.OutputHeight`, `PngFramingResult.ByteSize`) per `contracts/visual-framing-cli.md`
- [X] T006 Add backward-compatible `frame` subcommand dispatch (`args[0] == "frame"`) and CLI option parsing/exit codes (`0`/`1`/`2`) in `tools/A2Ui.VisualDiff/Program.cs` per `data-model.md` (`PngFramingResult.Exit code`) and `contracts/visual-framing-cli.md`
- [X] T007 Verification gate (Setup + Foundational): `pwsh tools/verify.ps1 -Visual` (or `bash tools/verify.sh --visual`) passes with zero warnings and `VisualDiffTests` green
- [X] T008 Review gate (Setup + Foundational): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against `T001`–`T007`, `contracts/visual-framing-cli.md`, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/` or `tools/A2Ui.VisualDiff/`; fix blocking findings and re-run `T007`
- [X] T009 Auto-commit (Setup + Foundational): verify `git status --short` has no unrelated changes, stage only `.gitignore`, `tools/A2Ui.VisualDiff/PngDiffEngine.cs`, `tools/A2Ui.VisualDiff/PngFramingEngine.cs`, `tools/A2Ui.VisualDiff/Program.cs`, and `tests/A2Ui.Avalonia.VisualTests/VisualDiffTests.cs` by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: Setup and deterministic PNG framing CLI are verified, reviewed, and committed.

---

## Phase 3: User Story 1 - Consumer Front Door, NuGet Package README Separation, and Onboarding Tutorial (Priority: P1 — MVP)

**Goal**: Separate the concise GitHub root `README.md` (`<= 140` lines) from a single version-agnostic, NuGet.org CommonMark-safe `src/PackageReadme.md` packed exclusively via `src/Directory.Build.props` (removing root `Directory.Build.props` packing), preserve all 4 `GalleryHostCodeSamples` snippets verbatim across all 3 consumer docs, and differentiate `docs/getting-started.md` into a complete onboarding tutorial.

**Independent Test**: Inspect rendered `README.md` (`<= 140` lines), pack all 8 `src/` NuGet packages to verify each `.nupkg` contains exactly one `README.md` matching `src/PackageReadme.md`, run `QuickstartSnippetTests` in `A2Ui.Blazor.Tests` and `A2Ui.Avalonia.Tests`, and verify all prerequisites and steps in `docs/getting-started.md`.

### Tests for User Story 1

- [X] T010 [P] [US1] Extend `BlazorQuickstartSnippets_MatchReadmeAndGettingStartedExactly` to also assert `src/PackageReadme.md` in `tests/A2Ui.Blazor.Tests/QuickstartSnippetTests.cs` per `contracts/doc-invariants.md` §5 (must fail before `T014`)
- [X] T011 [P] [US1] Extend `AvaloniaQuickstartSnippets_MatchReadmeAndGettingStartedExactly` to also assert `src/PackageReadme.md` in `tests/A2Ui.Avalonia.Tests/QuickstartSnippetTests.cs` per `contracts/doc-invariants.md` §5 (must fail before `T014`)

### Implementation for User Story 1

- [X] T012 [US1] Remove `<PackageReadmeFile>README.md</PackageReadmeFile>` and the root `README.md` `<None Pack="true" ... />` item from `Directory.Build.props` per `contracts/packaging-readme.md` §1
- [X] T013 [US1] Wire `<PackageReadmeFile>README.md</PackageReadmeFile>` and `<None Include="$(MSBuildThisFileDirectory)PackageReadme.md" Pack="true" PackagePath="README.md" Visible="false" />` in `src/Directory.Build.props` per `contracts/packaging-readme.md` §2
- [X] T014 [US1] Create concise, version-agnostic, NuGet.org CommonMark-safe `src/PackageReadme.md` with all 4 verbatim `GalleryHostCodeSamples` fenced blocks per `data-model.md` (`NuGetPackageReadme.Source Path`, `NuGetPackageReadme.Archive Path in .nupkg`, `NuGetPackageReadme.Constraints`) and `contracts/packaging-readme.md`
- [X] T015 [P] [US1] Rewrite root `README.md` as a concise (`<= 140` lines), zero-emoji consumer front door with badges, `site/images/...` showcase links, live demo links, Highlights, Overview/Author/Credits, `0.8.0`/`0.2.0-preview.1` Installation, 4 verbatim `GalleryHostCodeSamples` blocks + Example Output, Doc index, Feedback/Contributing, and License per `data-model.md` (`ConsumerFrontDoorDoc.Path`, `ConsumerFrontDoorDoc.Constraints`)
- [X] T016 [P] [US1] Differentiate `docs/getting-started.md` into a complete onboarding tutorial preserving all 4 verbatim `GalleryHostCodeSamples` blocks and adding Blazor CSS `<link>`, interactive `@rendermode`, Avalonia host theme (`<Fluent2Theme />`/`<FluentTheme />`), `DataContext`, `UserAction`/`DataModel`, `tools/pack.{ps1,sh}` local-feed output, and AG-UI streaming per `data-model.md` (`ContributorAndReferenceArtifact.Path` and `ContributorAndReferenceArtifact.Key Validation / Constraints` for `docs/getting-started.md`)
- [X] T017 [US1] Verification gate (User Story 1): `pwsh tools/verify.ps1` (or `bash tools/verify.sh`) passes with zero warnings, `README.md <= 140` lines, and packing all 8 `src/` packages (`pwsh tools/pack.ps1 -Local` + Composer `dotnet pack`) produces exactly one `README.md` matching `src/PackageReadme.md` per `.nupkg`
- [X] T018 [US1] Review gate (User Story 1): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against `T010`–`T017`, `spec.md` US1/`FR-001`–`FR-004`, `contracts/packaging-readme.md`, and `.specify/memory/constitution.md`; check test sensitivity and reuse; fix blocking findings and re-run `T017`
- [X] T019 [US1] Auto-commit (User Story 1): verify `git status --short` has no unrelated changes, stage only `Directory.Build.props`, `src/Directory.Build.props`, `src/PackageReadme.md`, `README.md`, `docs/getting-started.md`, `tests/A2Ui.Blazor.Tests/QuickstartSnippetTests.cs`, and `tests/A2Ui.Avalonia.Tests/QuickstartSnippetTests.cs` by explicit path, commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: User Story 1 (MVP) is independently functional, verified, reviewed, and committed.

---

## Phase 4: User Story 2 - Curated Framed Showcase Screenshots and Same-Origin Static Pages (Priority: P2)

**Goal**: Capture and deterministically frame the 4 curated `forms` showcase PNGs (`<= 150 KiB` each) into `site/images/`, copy them in both `tools/assemble-pages.ps1` and `tools/assemble-pages.sh`, embed them same-origin in `site/index.html` while keeping strict meta CSP and all existing `GitHubPagesStaticSiteE2eTests` checks intact, and add `img[src]` HTTP 200 / `naturalWidth > 0` assertions.

**Independent Test**: Run `tools/assemble-pages.{ps1,sh}`, confirm all 4 PNGs exist in `_site/images/` at `<= 150 KiB` each, and run `GitHubPagesStaticSiteE2eTests` (`Layer=PagesStaticSite`) verifying HTTP 200, `naturalWidth > 0`, zero external HTTP requests, and zero CSP violations.

### Tests for User Story 2

- [X] T020 [US2] Extend `VerifyLandingPageAsync` in `tests/A2Ui.Wasm.E2E.Tests/Suites/GitHubPagesStaticSiteE2eTests.cs` to assert `>= 4` same-origin `./images/...` `img[src]` elements return HTTP 200 and `complete === true && naturalWidth > 0` per `contracts/doc-invariants.md` §6 (must fail before `T021`–`T024`)

### Implementation for User Story 2

- [X] T021 [US2] Capture raw `forms` showcase screenshots (`ThemeShowcaseCaptureTests` and `ThemeShowcaseCaptureE2eTests` via `A2UI_VISUAL_CAPTURE_DIR`) and run `tools/A2Ui.VisualDiff` `frame` subcommand to commit the 4 framed PNGs into `site/images/blazor-fluent2-light-forms.png`, `site/images/avalonia-fluent2-light-forms.png`, `site/images/blazor-composer-dark-forms.png`, and `site/images/avalonia-composer-dark-forms.png` per `data-model.md` (`CuratedShowcaseImage.Output Filename`, `CuratedShowcaseImage.Source ThemeShowcaseMatrix Key`, `CuratedShowcaseImage.Size Limit`) and `contracts/visual-framing-cli.md`
- [X] T022 [P] [US2] Update `tools/assemble-pages.ps1` to create `<outputDir>/images/`, copy `site/images/*`, and fail fast if `site/images/` is missing per `contracts/packaging-readme.md` §3
- [X] T023 [P] [US2] Update `tools/assemble-pages.sh` to create `<outputDir>/images/`, copy `site/images/*`, and fail fast if `site/images/` is missing with exact parity to `tools/assemble-pages.ps1` per `contracts/packaging-readme.md` §3
- [X] T024 [US2] Embed the 4 same-origin `./images/*.png` previews and Feedback/Author/Credits links in `site/index.html` and add responsive preview styles in `site/css/site.css` while preserving exact meta CSP (`default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:`) and all existing `GitHubPagesStaticSiteE2eTests` assertions
- [X] T025 [US2] Verification gate (User Story 2): `pwsh tools/verify.ps1 -Wasm` (or `bash tools/verify.sh --wasm`) and `GitHubPagesStaticSiteE2eTests` (`Layer=PagesStaticSite`) pass with zero warnings, HTTP 200 and `naturalWidth > 0` for all 4 images, zero external requests, and zero CSP violations
- [X] T026 [US2] Review gate (User Story 2): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against `T020`–`T025`, `spec.md` US2/`FR-008`–`FR-009`, `contracts/visual-framing-cli.md`, `contracts/packaging-readme.md`, and `.specify/memory/constitution.md`; fix blocking findings and re-run `T025`
- [X] T027 [US2] Auto-commit (User Story 2): verify `git status --short` has no unrelated changes, stage only `site/images/blazor-fluent2-light-forms.png`, `site/images/avalonia-fluent2-light-forms.png`, `site/images/blazor-composer-dark-forms.png`, `site/images/avalonia-composer-dark-forms.png`, `tools/assemble-pages.ps1`, `tools/assemble-pages.sh`, `site/index.html`, `site/css/site.css`, and `tests/A2Ui.Wasm.E2E.Tests/Suites/GitHubPagesStaticSiteE2eTests.cs` by explicit path, commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: User Stories 1 and 2 are both independently functional, verified, reviewed, and committed.

---

## Phase 5: User Story 3 - Dedicated Contributor Guide, Architecture Reference, Attribution, and Community Templates (Priority: P3)

**Goal**: Provide dedicated contributor setup and verification documentation (`CONTRIBUTING.md`, registered in `A2Ui.slnx` `/Solution Items/`), `docs/architecture.md`, Apache-2.0 §4(d) root `NOTICE` (keeping `LICENSE` verbatim), and minimal zero-emoji `.github/` issue and PR templates.

**Independent Test**: Verify `CONTRIBUTING.md`, `A2Ui.slnx` `/Solution Items/`, `docs/architecture.md`, `NOTICE`, verbatim `LICENSE`, and all `.github/` template files exist, contain zero decorative emojis, and pass `tools/verify.{ps1,sh}`.

### Implementation for User Story 3

- [X] T028 [P] [US3] Create root `CONTRIBUTING.md` (explicit SDK `11.0.101`, shell, and optional workload prerequisites; `tools/verify.{ps1,sh}` first; 6-line directory map deferring live inventories to `A2Ui.slnx`/`A2Ui.Wasm.slnx`; 9-row paired `tools/` script index + separate `.githooks/pre-commit` optional git hook note; contributor QA/visual-diff content relocated from `docs/theming.md` §1a; deterministic screenshot regeneration recipe) per `data-model.md` (`ContributorAndReferenceArtifact.Path` and `ContributorAndReferenceArtifact.Key Validation / Constraints` for `CONTRIBUTING.md`)
- [X] T029 [US3] Register `CONTRIBUTING.md` under `/Solution Items/` in `A2Ui.slnx`
- [X] T030 [P] [US3] Create `docs/architecture.md` with Mermaid protocol-to-renderer pipeline, threading/lifecycle guarantees, 18 Basic Catalog `v1` components table, and 14 default + 12 opt-in extended functions tables per `data-model.md` (`ContributorAndReferenceArtifact.Path` and `ContributorAndReferenceArtifact.Key Validation / Constraints` for `docs/architecture.md`)
- [X] T031 [P] [US3] Create root `NOTICE` (Apache-2.0 §4(d), copyright `2026 Piotr Błażejewicz`, upstream A2UI credits) while keeping root `LICENSE` verbatim per `data-model.md` (`ContributorAndReferenceArtifact.Path` and `ContributorAndReferenceArtifact.Key Validation / Constraints` for `NOTICE`)
- [X] T032 [P] [US3] Create minimal zero-emoji `.github/ISSUE_TEMPLATE/bug_report.md`, `.github/ISSUE_TEMPLATE/feature_request.md`, and `.github/ISSUE_TEMPLATE/config.yml` per `data-model.md` (`ContributorAndReferenceArtifact.Path` and `ContributorAndReferenceArtifact.Key Validation / Constraints` for `.github/ISSUE_TEMPLATE/*`)
- [X] T033 [P] [US3] Create minimal zero-emoji `.github/PULL_REQUEST_TEMPLATE.md` per `data-model.md` (`ContributorAndReferenceArtifact.Path` and `ContributorAndReferenceArtifact.Key Validation / Constraints` for `.github/PULL_REQUEST_TEMPLATE.md`)
- [X] T034 [US3] Verification gate (User Story 3): `pwsh tools/verify.ps1` (or `bash tools/verify.sh`) passes with zero warnings and `git diff -- LICENSE` is empty
- [X] T035 [US3] Review gate (User Story 3): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against `T028`–`T034`, `spec.md` US3/`FR-005`–`FR-007`, and `.specify/memory/constitution.md`; fix blocking findings and re-run `T034`
- [X] T036 [US3] Auto-commit (User Story 3): verify `git status --short` has no unrelated changes, stage only `CONTRIBUTING.md`, `A2Ui.slnx`, `docs/architecture.md`, `NOTICE`, `.github/ISSUE_TEMPLATE/bug_report.md`, `.github/ISSUE_TEMPLATE/feature_request.md`, `.github/ISSUE_TEMPLATE/config.yml`, and `.github/PULL_REQUEST_TEMPLATE.md` by explicit path, commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: User Stories 1, 2, and 3 are independently functional, verified, reviewed, and committed.

---

## Phase 6: User Story 4 - Existing Guides, Telemetry Reference, and Sample READMEs Refresh (Priority: P4)

**Goal**: Refresh `docs/theming.md`, `docs/custom-catalogs.md`, `docs/composer-dx.md`, `TELEMETRY.md`, and 3 existing sample READMEs for `0.8.0` accuracy and consumer framing, and add concise 5–8 line pointer READMEs to the 3 remaining sample directories.

**Independent Test**: Inspect all 10 updated/created documents and run `tools/verify.{ps1,sh}` confirming `DesignTokenTests` passes with zero retired `0.4.0` token keys and zero warnings.

### Implementation for User Story 4

- [X] T037 [P] [US4] Refresh `docs/theming.md` (remove contributor QA internals moved to `CONTRIBUTING.md`, retain `Intentional Cross-Renderer Differences`, add `../site/images/...` curated comparison screenshots, clarify explicit shell prefixes, preserve `DesignTokenTests`) per `data-model.md` (`ContributorAndReferenceArtifact.Path` and `ContributorAndReferenceArtifact.Key Validation / Constraints` for `docs/theming.md`)
- [X] T038 [P] [US4] Refresh `docs/custom-catalogs.md` (§6 reframed for external consumers first) per `data-model.md` (`ContributorAndReferenceArtifact.Path` and `ContributorAndReferenceArtifact.Key Validation / Constraints` for `docs/custom-catalogs.md`)
- [X] T039 [P] [US4] Refresh `docs/composer-dx.md` (add top 3-path routing note: Try live, Run locally in this repo, Embed your own host; normalize shell prefixes) per `data-model.md` (`ContributorAndReferenceArtifact.Path` and `ContributorAndReferenceArtifact.Key Validation / Constraints` for `docs/composer-dx.md`)
- [X] T040 [P] [US4] Refresh `TELEMETRY.md` (add copy-paste OpenTelemetry consumer quickstart referencing `A2UiTelemetry`, `AgUiTelemetry`, `A2UiAgUiTelemetry`, `A2UiAvaloniaTelemetry`, and `A2UiBlazorTelemetry`; separate library loggers from sample-app loggers; fix `GalleryDataLoaderLog` EventId `1` `SpecsDirectoryEmpty` drift) per `data-model.md` (`ContributorAndReferenceArtifact.Path` and `ContributorAndReferenceArtifact.Key Validation / Constraints` for `TELEMETRY.md`)
- [X] T041 [P] [US4] Refresh `samples/A2Ui.Avalonia.Gallery/README.md` for `0.8.0` features (`GalleryCorpusLoader`, filename title, JSON arrays, `<Fluent2Theme />`/`<FluentTheme />`, Fluent 2/Composer preset, Custom Catalog toggle, Kitchen Sink, search, 4 inspector tabs) per `data-model.md` (`ContributorAndReferenceArtifact.Path` and `ContributorAndReferenceArtifact.Key Validation / Constraints` for `samples/A2Ui.Avalonia.Gallery/README.md`)
- [X] T042 [P] [US4] Refresh `samples/A2Ui.Blazor.Gallery/README.md` for `0.8.0` features (`--export-examples`, standalone `/playground/`, workbench tabs/toggles) per `data-model.md` (`ContributorAndReferenceArtifact.Path` and `ContributorAndReferenceArtifact.Key Validation / Constraints` for `samples/A2Ui.Blazor.Gallery/README.md`)
- [X] T043 [P] [US4] Refresh `samples/A2Ui.Avalonia.Shell/README.md` to link upstream `https://github.com/a2ui-project/a2ui` and state Python + `uv` prerequisites per `data-model.md` (`ContributorAndReferenceArtifact.Path` and `ContributorAndReferenceArtifact.Key Validation / Constraints` for `samples/A2Ui.Avalonia.Shell/README.md`)
- [X] T044 [P] [US4] Create concise 5–8 line pointer READMEs in `samples/A2Ui.CustomCatalog.Sample/README.md`, `samples/A2Ui.Blazor.Composer.Host/README.md`, and `samples/A2Ui.Avalonia.Composer.Host/README.md` per `data-model.md` (`ContributorAndReferenceArtifact.Path` and `ContributorAndReferenceArtifact.Key Validation / Constraints`)
- [X] T045 [US4] Verification gate (User Story 4): `pwsh tools/verify.ps1` (or `bash tools/verify.sh`) passes with zero warnings including `DesignTokenTests`
- [X] T046 [US4] Review gate (User Story 4): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against `T037`–`T045`, `spec.md` US4/`FR-010`–`FR-012`, and `.specify/memory/constitution.md`; fix blocking findings and re-run `T045`
- [X] T047 [US4] Auto-commit (User Story 4): verify `git status --short` has no unrelated changes, stage only `docs/theming.md`, `docs/custom-catalogs.md`, `docs/composer-dx.md`, `TELEMETRY.md`, `samples/A2Ui.Avalonia.Gallery/README.md`, `samples/A2Ui.Blazor.Gallery/README.md`, `samples/A2Ui.Avalonia.Shell/README.md`, `samples/A2Ui.CustomCatalog.Sample/README.md`, `samples/A2Ui.Blazor.Composer.Host/README.md`, and `samples/A2Ui.Avalonia.Composer.Host/README.md` by explicit path, commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: User Stories 1–4 are independently functional, verified, reviewed, and committed.

---

## Phase 7: User Story 5 - Automated Tier 0 Documentation Hygiene and Freshness Guardrails (Priority: P5)

**Goal**: Implement the 4 deterministic offline Tier 0 documentation invariants in `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs`, resolve any violations surfaced across owned docs, and confirm zero regressions across all existing quality gates (`FR-018`, `SC-008`).

**Independent Test**: Run `A2Ui.Core.Tests` (`ArchitectureInvariantTests`) offline with zero network calls and confirm all 4 new invariants plus existing architecture, token, and quickstart invariants pass cleanly.

### Implementation for User Story 5

- [X] T048 [US5] Implement `OwnedDocsAndComments_DoNotContainDecorativeEmojis` (`System.Text.Rune` scan using hex constants, reusing `ExtractComments`, covering owned docs including `.github/ISSUE_TEMPLATE/**`, `.github/PULL_REQUEST_TEMPLATE.md`, `NOTICE`, `site/index.html`, full `CHANGELOG.md` baseline verified 0 emojis, and comments in `src/`, `tests/`, `samples/`, `tools/`) plus classifier edge-case assertions in `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs` per `contracts/doc-invariants.md` §1 and `data-model.md` (`DocumentationInvariantRule`)
- [X] T049 [US5] Implement `LivingDocs_MatchBuildVersionsAndUpstreamUrls` (live `<VersionPrefix>` from `Directory.Build.props` and Composer version from `src/A2Ui.Composer/A2Ui.Composer.csproj` against canonical package tables in `README.md` and `docs/getting-started.md`, plus `github.com/google/A2UI` ban across owned living docs) in `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs` per `contracts/doc-invariants.md` §2 and `data-model.md` (`DocumentationInvariantRule`)
- [X] T050 [US5] Implement `OwnedMarkdownDocs_HaveValidRelativeLinks` (fenced-block and inline-code stripping that preserves links whose display text contains backticks, URI scheme/`#anchor` skipping, `File.Exists || Directory.Exists` check) plus parser edge-case assertions in `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs` per `contracts/doc-invariants.md` §3 and `data-model.md` (`DocumentationInvariantRule`)
- [X] T051 [US5] Implement `PackageReadme_IsNuGetCommonMarkSafe` (MSBuild-coupled checks on `Directory.Build.props` absence and `src/Directory.Build.props` `<PackageReadmeFile>` + `<None Pack="true">` source resolution; zero Mermaid, zero raw HTML outside code, zero relative links/images, trusted `raw.githubusercontent.com` image prefix) in `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs` per `contracts/doc-invariants.md` §4 and `data-model.md` (`DocumentationInvariantRule`)
- [X] T052 [US5] Fix any link, version, emoji, or NuGet README violations surfaced across owned docs by `T048`–`T051`
- [X] T053 [US5] Verification gate (User Story 5): `pwsh tools/verify.ps1` (or `bash tools/verify.sh`) passes with zero warnings, proving all 4 new invariants plus existing `ArchitectureInvariantTests`, `DesignTokenTests`, and `QuickstartSnippetTests` pass offline (`US5.5`, `FR-018`)
- [X] T054 [US5] Review gate (User Story 5): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against `T048`–`T053`, `spec.md` US5/`FR-013`–`FR-018`, `contracts/doc-invariants.md`, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/` or `ArchitectureInvariantTests.cs`; fix blocking findings and re-run `T053`
- [X] T055 [US5] Auto-commit (User Story 5): verify `git status --short` has no unrelated changes, stage only `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs` (and any doc fixes from `T052`) by explicit path, commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: All 5 user stories are independently functional, verified, reviewed, and committed.

---

## Phase 8: Polish & Cross-Cutting Concerns

**Purpose**: Final `AGENTS.md` §3 sync, upstream immutability check, full `quickstart.md` validation, and complete multi-tier verification gate.

- [X] T056 Synchronize `AGENTS.md` §3 with newly created files (`CONTRIBUTING.md`, `docs/architecture.md`, `NOTICE`, `src/PackageReadme.md`, `site/images/`, `.github/` templates) and update `FunctionRegistryBuilder.RegisterExtendedHelpers()` to `FunctionRegistryExtensions.RegisterExtendedHelpers(FunctionRegistryBuilder)` per `data-model.md` (`ContributorAndReferenceArtifact.Path` and `ContributorAndReferenceArtifact.Key Validation / Constraints` for `AGENTS.md`) and `plan.md`
- [X] T057 Verify zero edits to read-only upstream trees (`specification/`, `catalogs/basic/v1/`, `conformance/`) and root `LICENSE` via `git diff -- specification/ catalogs/basic/v1/ conformance/ LICENSE`
- [X] T058 Execute all end-to-end validation scenarios in `specs/010-human-facing-docs-overhaul/quickstart.md` (including `tools/pack.ps1 -Local` + Composer `dotnet pack` `.nupkg` archive inspection and `tools/assemble-pages.{ps1,sh}` `_site/images/` check)
- [X] T059 Verification gate (Polish): `pwsh tools/verify.ps1 -E2E -Visual -Wasm` (or `bash tools/verify.sh --e2e --visual --wasm`) and `Layer=PagesStaticSite` pass with zero warnings across all tiers (`FR-018`, `SC-008`)
- [X] T060 Review gate (Polish): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against `T056`–`T059`, `spec.md`, `plan.md`, and `.specify/memory/constitution.md`; fix blocking findings and re-run `T059`
- [X] T061 Auto-commit (Polish): verify `git status --short` has no unrelated changes, stage only `AGENTS.md` (and any polish fixes from `T058`–`T060`) by explicit path, commit with a descriptive vertical-slice message, never use `--no-verify`, never push

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: No dependencies — starts immediately.
- **Foundational (Phase 2)**: Depends on Setup completion — blocks User Story 2 screenshot framing (`T021`).
- **User Story 1 (Phase 3 — P1 MVP)**: Depends on Setup; writes `README.md`, `src/PackageReadme.md`, and `docs/getting-started.md`. Note: `README.md` (`T015`) includes forward relative links to `site/images/*.png`, `CONTRIBUTING.md`, and `docs/architecture.md`, which resolve once Phases 4 and 5 complete and are enforced by `T050` in Phase 7.
- **User Story 2 (Phase 4 — P2)**: Depends on Foundational (`tools/A2Ui.VisualDiff` `frame` subcommand); commits the 4 curated PNGs referenced by `README.md` (`US1`) and `docs/theming.md` (`US4`).
- **User Story 3 (Phase 5 — P3)**: Independent of US1/US2 implementation; creates `CONTRIBUTING.md`, `docs/architecture.md`, `NOTICE`, and `.github/` templates.
- **User Story 4 (Phase 6 — P4)**: Best run after US2 and US3 so `docs/theming.md` links to existing `../site/images/*.png` and `CONTRIBUTING.md`.
- **User Story 5 (Phase 7 — P5)**: Runs after US1–US4 so all 4 Tier 0 invariants scan the final set of owned docs and catch any remaining drift (`T052`).
- **Polish (Phase 8)**: Depends on all user stories (Phases 3–7) being complete.

### Within Each Phase

- Failing tests (`T003`, `T010`–`T011`, `T020`) are written before implementation.
- Verification gate → Review gate → Auto-commit before moving to the next phase.

### Parallel Opportunities

- **Phase 3 (US1)**: `T010` and `T011` in parallel; `T015` and `T016` in parallel after `T014` (or alongside `T012`–`T014`).
- **Phase 4 (US2)**: `T022` and `T023` in parallel.
- **Phase 5 (US3)**: `T028`, `T030`, `T031`, `T032`, and `T033` all touch distinct files and can run in parallel.
- **Phase 6 (US4)**: `T037`, `T038`, `T039`, `T040`, `T041`, `T042`, `T043`, and `T044` all touch distinct files and can run in parallel.

---

## Implementation Strategy

### MVP First (Phases 1–3: Setup + Foundational + US1)

1. Complete Phase 1 (Setup) + Phase 2 (Foundational visual framing CLI) → verify, review, commit.
2. Complete Phase 3 (User Story 1: `README.md`, `src/PackageReadme.md`, `docs/getting-started.md`, `QuickstartSnippetTests`) → verify `.nupkg` contents, review, commit.
3. **Checkpoint**: Validate consumer front door and NuGet CommonMark README separation immediately (note: forward relative links from `README.md` to `site/images/*.png`, `CONTRIBUTING.md`, and `docs/architecture.md` resolve upon completion of Phases 4 and 5 and are checked by `T050`).

### Incremental Delivery

1. Phases 1–2 → clean `.gitignore` + tested `A2Ui.VisualDiff frame` CLI.
2. Phase 3 (US1) → MVP consumer docs & NuGet README separation.
3. Phase 4 (US2) → 4 curated framed PNGs + same-origin Pages integration & E2E checks.
4. Phase 5 (US3) → `CONTRIBUTING.md`, `docs/architecture.md`, `NOTICE`, `.github/` templates.
5. Phase 6 (US4) → refreshed guides, `TELEMETRY.md`, and 6 sample READMEs.
6. Phase 7 (US5) → 4 offline Tier 0 documentation invariants locking in hygiene.
7. Phase 8 (Polish) → `AGENTS.md` §3 sync, upstream immutability check, full `-E2E -Visual -Wasm` gate.

---

## Notes

- `[P]` tasks touch different files with no ordering dependency.
- `[Story]` labels map each task to its user story (`US1`–`US5`) for traceability.
- Reuse existing helpers (`PngDiffEngine.DecodeNormalized`, `ArchitectureInvariantTests.ExtractComments`, `FindRepoRoot`) instead of duplicating logic.
- Do NOT write SpecKit planning IDs or file names (`FR-nnn`, `SC-nnn`, `US<n>`, `T001`, `research.md`, `plan.md`, `tasks.md`) in C#, Razor, or JS comments.
- One auto-commit per completed standalone vertical slice, staged by explicit path; never push, never use `--no-verify`.
- Do NOT modify read-only upstream files under `specification/`, `catalogs/basic/v1/`, or `conformance/`, and keep root `LICENSE` verbatim.
