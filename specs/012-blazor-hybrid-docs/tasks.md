---

description: "Task list for Blazor Hybrid Documentation and Package Metadata Coverage"
---

# Tasks: Blazor Hybrid Documentation and Package Metadata Coverage

**Input**: Design documents from `/specs/012-blazor-hybrid-docs/`

**Prerequisites**: `plan.md` (required), `spec.md` (required for user stories), `research.md`, `data-model.md`, `contracts/`, `quickstart.md`

**Tests**: Tests are included per `.specify/memory/constitution.md` Principle III and `spec.md` (`FR-010`, `SC-003`): two deterministic `[Fact]` unit tests are added to `tests/A2Ui.Blazor.Tests/BlazorSecurityAndDiTests.cs` pinning custom `IUrlLauncher` DI override precedence (`ValidateScopes = true, ValidateOnBuild = true`) and v1.0 `"@call": "openUrl"` button click dispatch under `RendererInfo("WebView", isInteractive: true)`. Because `AddA2UiBlazor()` already uses `TryAddScoped<IUrlLauncher>` with zero `src/` runtime edits, `T022` is a regression/pinning test for existing DI precedence and `openUrl` dispatch rather than a failing-first behavior change. Existing `ArchitectureInvariantTests`, `QuickstartSnippetTests`, and `GitHubPagesStaticSiteE2eTests` (`Layer=PagesStaticSite`) guard documentation hygiene, snippet parity, NuGet CommonMark safety, CSP, and static-site invariants.

**Organization**: Tasks are grouped into standalone vertical slices (Setup, each User Story in priority order, and Polish). Each User Story slice ends with a verification gate, a fresh-context review gate, and an explicit-path auto-commit before the next slice begins. No Phase 2 Foundational block is needed because zero shared runtime/core changes are introduced.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies on incomplete tasks)
- **[Story]**: Which user story this task belongs to (`US1`, `US2`, `US3`, `US4`)
- Include exact repository-relative file paths in every task description

## Path Conventions

- **Blazor library metadata & XML docs**: `src/A2Ui.Blazor/A2Ui.Blazor.csproj`, `src/A2Ui.Blazor/DependencyInjection/A2UiBlazorServiceCollectionExtensions.cs`, `src/A2Ui.Blazor/Services/BlazorUrlLauncher.cs`
- **Documentation & site**: `README.md`, `src/PackageReadme.md`, `docs/getting-started.md`, `docs/architecture.md`, `site/index.html`, `AGENTS.md`
- **Tests**: `tests/A2Ui.Blazor.Tests/BlazorSecurityAndDiTests.cs` (plus existing `tests/A2Ui.Core.Tests/`, `tests/A2Ui.Blazor.Tests/`, `tests/A2Ui.Avalonia.Tests/`, and `tests/A2Ui.Wasm.E2E.Tests/`)

---

## Phase 1: Setup (Baseline Check)

**Purpose**: Confirm clean working state and untouched upstream references before making metadata, doc, site, or test edits.

- [ ] T001 Verify baseline state with `git status --short` and confirm zero modifications to read-only upstream directories (`specification/`, `catalogs/basic/v1/`, `conformance/`)
- [ ] T002 [P] Confirm `.specify/feature.json` points to `specs/012-blazor-hybrid-docs` and verify `specs/012-blazor-hybrid-docs/contracts/package-metadata-and-di.md` and `specs/012-blazor-hybrid-docs/contracts/docs-and-static-site.md` exist

---

## Phase 2: User Story 1 - Discover Blazor Hybrid Support in Package Metadata, README, and Package README (Priority: P1 - MVP)

**Goal**: Surface Blazor Hybrid (`MAUI`, `WPF`, `WinForms`) support and aligned Web + Desktop/Mobile positioning in `Blazejewicz.A2Ui.Blazor` package metadata, XML documentation comments, root `README.md`, and `src/PackageReadme.md` without changing any runtime behavior, breaking `README.md <= 140` lines, or violating NuGet CommonMark / snippet parity invariants.

**Independent Test**: Run `tools/verify.ps1` (or `bash tools/verify.sh`) confirming zero warnings (`GenerateDocumentationFile=true`, `Readme_DoesNotExceedMaximumLineCount`, `PackageReadme_IsNuGetCommonMarkSafe`, `LivingDocs_MatchBuildVersionsAndUpstreamUrls`, `QuickstartSnippetTests` green) and pack locally with `tools/pack.ps1 -Local` (or `bash tools/pack.sh --local`) confirming `.nuspec` `<description>` and `<tags>` include `Blazor Hybrid`, `blazor-hybrid`, `maui`, and `lock-step:a2ui`.

### Implementation for User Story 1

- [ ] T003 [P] [US1] Update `<Description>` to include Blazor Hybrid (`MAUI, WPF, WinForms`) and add `<PackageTags>$(PackageTags);blazor-hybrid;maui</PackageTags>` in `src/A2Ui.Blazor/A2Ui.Blazor.csproj` (preserving `<TargetFramework>`, `<LockStepTrain>`, `<IsAotCompatible>`, and `<SupportedPlatform>`) per `data-model.md` (`Synchronized Package & Site Copy.src/A2Ui.Blazor/A2Ui.Blazor.csproj`, `Renderer Host Matrix.Package ID`) and `contracts/package-metadata-and-di.md` §1
- [ ] T004 [P] [US1] Update XML `<summary>` on `AddA2UiBlazor` in `src/A2Ui.Blazor/DependencyInjection/A2UiBlazorServiceCollectionExtensions.cs` to mention Blazor Hybrid (`MAUI`, `WPF`, `WinForms`) and pre-registering a custom `IUrlLauncher` before `AddA2UiBlazor()` per `data-model.md` (`Synchronized Package & Site Copy.src/A2Ui.Blazor/DependencyInjection/A2UiBlazorServiceCollectionExtensions.cs`, `Custom URL Launcher Override.Default registration`) and `contracts/package-metadata-and-di.md` §2
- [ ] T005 [P] [US1] Update XML `<summary>` on `BlazorUrlLauncher` in `src/A2Ui.Blazor/Services/BlazorUrlLauncher.cs` to clarify browser `window.open` behavior and Hybrid custom `IUrlLauncher` override before `AddA2UiBlazor()` per `data-model.md` (`Synchronized Package & Site Copy.src/A2Ui.Blazor/Services/BlazorUrlLauncher.cs`, `Custom URL Launcher Override.Override mechanism`) and `contracts/package-metadata-and-di.md` §2
- [ ] T006 [P] [US1] Update the `## Installation` table labels and aligned framing (Web & Blazor Hybrid / Desktop & WebAssembly) in `README.md` (keeping `<= 140` lines, live versions, zero emojis, and verbatim Hello World blocks unchanged; link to `docs/getting-started.md` here and let `T012` narrow the fragment to `#24-blazor-hybrid-maui-wpf-winforms` once `T011` creates `§2.4`) per `data-model.md` (`Renderer Host Matrix.Web Target`, `Renderer Host Matrix.Desktop / Mobile Target`, `Synchronized Package & Site Copy.README.md`) and `contracts/docs-and-static-site.md` §1
- [ ] T007 [P] [US1] Update the `## Packages` table goal labels in `src/PackageReadme.md` (preserving version-agnostic `Status` column, NuGet CommonMark safety, and verbatim Hello World blocks unchanged) per `data-model.md` (`Renderer Host Matrix.Companion Composer Bridge`, `Synchronized Package & Site Copy.src/PackageReadme.md`) and `contracts/docs-and-static-site.md` §2
- [ ] T008 [US1] Verification gate (User Story 1): `pwsh -NoProfile -File tools/verify.ps1` (or `powershell -NoProfile -File tools/verify.ps1` / `bash tools/verify.sh`) passes with zero warnings and `tools/pack.ps1 -Local` (or `bash tools/pack.sh --local`) `.nuspec` inspection confirms `<description>` and `<tags>` (`blazor-hybrid`, `maui`, `lock-step:a2ui`) per `quickstart.md` §§1, 3
- [ ] T009 [US1] Review gate (User Story 1): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against `T003`–`T008`, `spec.md` US1/`FR-001`–`FR-004`, `contracts/package-metadata-and-di.md` §§1–2, `contracts/docs-and-static-site.md` §§1–2, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run `T008`; record non-blocking findings or one-line rejections in the implement report
- [ ] T010 [US1] Auto-commit (User Story 1): verify `git status --short` has no unrelated changes, stage only `src/A2Ui.Blazor/A2Ui.Blazor.csproj`, `src/A2Ui.Blazor/DependencyInjection/A2UiBlazorServiceCollectionExtensions.cs`, `src/A2Ui.Blazor/Services/BlazorUrlLauncher.cs`, `README.md`, and `src/PackageReadme.md` by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: User Story 1 (MVP) is independently verified, reviewed, and committed.

---

## Phase 3: User Story 2 - Self-Contained Blazor Hybrid Onboarding Guide with Custom URL Launching (Priority: P1)

**Goal**: Provide a concise, self-contained .NET MAUI Blazor Hybrid onboarding guide in `docs/getting-started.md` (`§2.4`) incorporating Microsoft Learn guidance (`HostPage` at `wwwroot/index.html`, `TryDispatchAsync`, and `ServiceLifetime.Scoped` under development scope validation), a copy-paste `MauiUrlLauncher : IUrlLauncher` snippet free of `CsWinRT1032` and `CA2007`, a brief WPF/WinForms parity note, `§4` `AddA2UiAgUi` lifetime clarification (leaving `src/A2Ui.AgUi/` untouched), and a direct link from `README.md`.

**Independent Test**: Run `tools/verify.ps1` (or `bash tools/verify.sh`) confirming `OwnedMarkdownDocs_HaveValidRelativeLinks`, `LivingDocs_MatchBuildVersionsAndUpstreamUrls`, `QuickstartSnippetTests`, and `Readme_DoesNotExceedMaximumLineCount` pass with zero warnings, and inspect `docs/getting-started.md` `§2.4` and `§4` against `contracts/docs-and-static-site.md` §3.

### Implementation for User Story 2

- [ ] T011 [US2] Update the `§1` package-selection table, add `### 2.4 Blazor Hybrid (MAUI, WPF, WinForms)` (including `MauiProgram.cs`, `wwwroot/index.html`, `MauiUrlLauncher : IUrlLauncher` using `(string[])["http", "https", "mailto", "tel"]`, instance `new MediaUrlPolicy(...).IsAllowed(...)`, and `.ConfigureAwait(false)`, `blazorWebView.TryDispatchAsync(sp => ...)`, one-line reminder linking to `§4`, WPF/WinForms note, Composer distinction, and verified vs. unverified host matrix), and clarify `§4` `AddA2UiAgUi` `ServiceLifetime.Scoped` wording in `docs/getting-started.md` (leaving `src/A2Ui.AgUi/` untouched and existing quick-start/AG-UI snippets intact) per `data-model.md` (`Blazor Hybrid Onboarding Recipe.Single package`, `Blazor Hybrid Onboarding Recipe.HostPage location`, `Blazor Hybrid Onboarding Recipe.Stylesheet & theme`, `Blazor Hybrid Onboarding Recipe.DI registration`, `Blazor Hybrid Onboarding Recipe.Native UI → Blazor bridge`, `Blazor Hybrid Onboarding Recipe.Runtime model note`, `Blazor Hybrid Onboarding Recipe.AG-UI reminder`, `Blazor Hybrid Onboarding Recipe.WPF / WinForms parity note`, `Blazor Hybrid Onboarding Recipe.Verification transparency`, `Custom URL Launcher Override.Interface`, `Custom URL Launcher Override.Override mechanism`, `Custom URL Launcher Override.Safety guards`, `Synchronized Package & Site Copy.docs/getting-started.md`) and `contracts/docs-and-static-site.md` §3
- [ ] T012 [US2] Add or update the link in `README.md` pointing to `docs/getting-started.md#24-blazor-hybrid-maui-wpf-winforms` (keeping `README.md <= 140` lines and zero emojis) per `data-model.md` (`Synchronized Package & Site Copy.README.md`) and `contracts/docs-and-static-site.md` §1
- [ ] T013 [US2] Verification gate (User Story 2): `pwsh -NoProfile -File tools/verify.ps1` (or `bash tools/verify.sh`) passes with zero warnings (`OwnedMarkdownDocs_HaveValidRelativeLinks`, `LivingDocs_MatchBuildVersionsAndUpstreamUrls`, `QuickstartSnippetTests`, `Readme_DoesNotExceedMaximumLineCount` green)
- [ ] T014 [US2] Review gate (User Story 2): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against `T011`–`T013`, `spec.md` US2/`FR-005`–`FR-006`, `contracts/docs-and-static-site.md` §3, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run `T013`; record non-blocking findings or one-line rejections in the implement report
- [ ] T015 [US2] Auto-commit (User Story 2): verify `git status --short` has no unrelated changes, stage only `docs/getting-started.md` and `README.md` by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: User Stories 1 and 2 are independently verified, reviewed, and committed.

---

## Phase 4: User Story 3 - Consistent Web-and-Desktop Positioning on Static Showcase Website, Architecture Reference, and `AGENTS.md` (Priority: P2)

**Goal**: Align `docs/architecture.md` (concise 2x2 Renderer Host Matrix), `site/index.html` (Blazor card copy and Quick-Start installation headings only, zero layout/CSS edits, CSP unchanged), and `AGENTS.md` `§3` (`A2Ui.Blazor/` summary line) with Blazor Hybrid + Avalonia WebAssembly positioning.

**Independent Test**: Run `tools/verify.ps1` (or `bash tools/verify.sh`) confirming CSP, freshness, relative-link, and no-emoji invariants pass, then assemble `_site/` (`tools/assemble-pages.ps1 -Output _site -BuildComposer`) and run `Layer=PagesStaticSite` in `tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj` with `$env:A2UI_PAGES_SITE_DIR`.

### Implementation for User Story 3

- [ ] T016 [P] [US3] Add a concise 2x2 Renderer Host Matrix table linking to `getting-started.md#24-blazor-hybrid-maui-wpf-winforms` in `docs/architecture.md` (clarifying Blazor Hybrid executes natively via `BlazorWebView`, not WebAssembly) per `data-model.md` (`Renderer Host Matrix.Package ID`, `Renderer Host Matrix.Web Target`, `Renderer Host Matrix.Desktop / Mobile Target`, `Renderer Host Matrix.Companion Composer Bridge`, `Synchronized Package & Site Copy.docs/architecture.md`) and `contracts/docs-and-static-site.md` §4
- [ ] T017 [P] [US3] Update Blazor card copy and Quick-Start installation headings in `site/index.html` (zero layout/CSS edits; preserve exact meta CSP, zero `<script>`/`<style>`/`[style]`, all 4 showcase PNGs, all required hrefs, and all 11 E2E body tokens including `"Core included transitively"`) per `data-model.md` (`Synchronized Package & Site Copy.site/index.html`) and `contracts/docs-and-static-site.md` §5
- [ ] T018 [P] [US3] Update the `A2Ui.Blazor/` summary line in `AGENTS.md` §3 to include Blazor Hybrid (`MAUI`, `WPF`, `WinForms`) consistently with `src/A2Ui.Blazor/A2Ui.Blazor.csproj` (leaving project counts, inventories, and rules unchanged) per `data-model.md` (`Synchronized Package & Site Copy.AGENTS.md`) and `contracts/docs-and-static-site.md` §6
- [ ] T019 [US3] Verification gate (User Story 3): `pwsh -NoProfile -File tools/verify.ps1` (or `bash tools/verify.sh`) passes with zero warnings AND static-site assembly (`pwsh -NoProfile -File tools/assemble-pages.ps1 -Output _site -BuildComposer`) + `$env:A2UI_PAGES_SITE_DIR = (Resolve-Path _site).Path` + `dotnet test tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj --configuration Release -- --filter-trait Category=E2E --filter-trait Layer=PagesStaticSite` passes per `quickstart.md` §4
- [ ] T020 [US3] Review gate (User Story 3): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against `T016`–`T019`, `spec.md` US3/`FR-007`–`FR-009`, `contracts/docs-and-static-site.md` §§4–6, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run `T019`; record non-blocking findings or one-line rejections in the implement report
- [ ] T021 [US3] Auto-commit (User Story 3): verify `git status --short` has no unrelated changes, stage only `docs/architecture.md`, `site/index.html`, and `AGENTS.md` by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: User Stories 1, 2, and 3 are independently verified, reviewed, and committed.

---

## Phase 5: User Story 4 - Lean Repository Guardrails and URL-Launcher Override Verification (Priority: P2)

**Goal**: Pin custom `IUrlLauncher` DI override precedence (`ValidateScopes = true, ValidateOnBuild = true`) and v1.0 `"@call": "openUrl"` button click dispatch under `RendererInfo("WebView", isInteractive: true)` in `tests/A2Ui.Blazor.Tests/BlazorSecurityAndDiTests.cs` while keeping the repository free of MAUI/WPF/WinForms projects, new `.slnx` files, or CI workload additions.

**Independent Test**: Run targeted `--filter-query` tests for `BlazorSecurityAndDiTests` and `ArchitectureInvariantTests`, run `tools/verify.ps1` (or `bash tools/verify.sh`), and inspect `git diff --stat` confirming zero edits to lean-repo boundaries.

### Tests for User Story 4

- [ ] T022 [US4] Add `[Fact]` unit tests `AddA2UiBlazor_CustomIUrlLauncherRegisteredBefore_TakesPrecedenceOverDefault` (validating DI with `ValidateScopes = true, ValidateOnBuild = true`) and `A2UiSurface_OpenUrlButton_DispatchesToCustomIUrlLauncherInWebViewHostAsync` (`RendererInfo("WebView", isInteractive: true)`, v1.0 `"@call": "openUrl"`, asserting invocation count `1`, URI `"https://github.com/a2ui-project/a2ui"`, and `hasUserActivation == true`) in `tests/A2Ui.Blazor.Tests/BlazorSecurityAndDiTests.cs` per `data-model.md` (`Custom URL Launcher Override.Interface`, `Custom URL Launcher Override.Default registration`, `Custom URL Launcher Override.Override mechanism`, `Custom URL Launcher Override.Safety guards`, `Custom URL Launcher Override.Verification`) and `contracts/package-metadata-and-di.md` §3

### Verification and Commit for User Story 4

- [ ] T023 [US4] Verification gate (User Story 4): `pwsh -NoProfile -File tools/verify.ps1` (or `bash tools/verify.sh`) passes with zero warnings, targeted `--filter-query` runs (`/*/Blazejewicz.A2Ui.Blazor.Tests/BlazorSecurityAndDiTests/*` and `/*/Blazejewicz.A2Ui.Core.Tests/ArchitectureInvariantTests/*`) pass per `quickstart.md` §2, and `git diff --stat` confirms zero modifications to `src/A2Ui.AgUi/`, `A2Ui.slnx`, `A2Ui.Wasm.slnx`, `Directory.Build.*`, `Directory.Packages.props`, `.github/workflows/ci.yml`, `site/css/site.css`, `samples/`, `specification/`, `catalogs/basic/v1/`, or `conformance/`
- [ ] T024 [US4] Review gate (User Story 4): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against `T022`–`T023`, `spec.md` US4/`FR-010`–`FR-012`, `contracts/package-metadata-and-di.md` §3, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run `T023`; record non-blocking findings or one-line rejections in the implement report
- [ ] T025 [US4] Auto-commit (User Story 4): verify `git status --short` has no unrelated changes, stage only `tests/A2Ui.Blazor.Tests/BlazorSecurityAndDiTests.cs` by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: All four user stories are independently verified, reviewed, and committed.

---

## Phase 6: Polish & Cross-Cutting Final Validation

**Purpose**: Final end-to-end validation confirming all contracts, `quickstart.md` checks, and lean-repo boundaries hold together. This phase is read-only validation (no commit required unless `T026` uncovers fixes, in which case run Verification -> Review -> explicit-path Commit); `specs/012-blazor-hybrid-docs/` remains separate/untracked unless explicitly committed by user request.

- [ ] T026 Run end-to-end validation scenarios from `specs/012-blazor-hybrid-docs/quickstart.md` (§§1–5: `tools/verify.{ps1,sh}`, local pack `.nuspec` metadata check, `Layer=PagesStaticSite` static-site E2E check, and `git diff --stat` lean-repo verification)
- [ ] T027 Confirm `git status --short` shows zero untracked or unintended changes (no `_site/` residue tracked, zero edits to `specification/`, `catalogs/basic/v1/`, `conformance/`, or `src/A2Ui.AgUi/`) and record final status in the implementation report

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: No dependencies - starts immediately
- **User Story 1 (Phase 2 - P1 MVP)**: Depends on Setup completion
- **User Story 2 (Phase 3 - P1)**: Depends on User Story 1 completion (updates `README.md` link after `T006` commits cleanly, avoiding same-file overlap)
- **User Story 3 (Phase 4 - P2)**: Depends on User Story 2 completion (links to `getting-started.md#24-blazor-hybrid-maui-wpf-winforms` created in `T011`)
- **User Story 4 (Phase 5 - P2)**: Depends on User Story 3 completion for sequential vertical-slice commits (the unit tests themselves touch only `tests/A2Ui.Blazor.Tests/BlazorSecurityAndDiTests.cs` and have no runtime dependency on docs)
- **Polish (Phase 6)**: Depends on Phases 1–5 completion

### Parallel Opportunities

- **Within Phase 2 (US1)**: `T003` (`A2Ui.Blazor.csproj`), `T004` (`A2UiBlazorServiceCollectionExtensions.cs`), `T005` (`BlazorUrlLauncher.cs`), `T006` (`README.md`), and `T007` (`src/PackageReadme.md`) touch five distinct files and can run in parallel.
- **Within Phase 4 (US3)**: `T016` (`docs/architecture.md`), `T017` (`site/index.html`), and `T018` (`AGENTS.md`) touch three distinct files and can run in parallel.

### Parallel Example: User Story 1

```text
Task T003 [P] [US1]: src/A2Ui.Blazor/A2Ui.Blazor.csproj
Task T004 [P] [US1]: src/A2Ui.Blazor/DependencyInjection/A2UiBlazorServiceCollectionExtensions.cs
Task T005 [P] [US1]: src/A2Ui.Blazor/Services/BlazorUrlLauncher.cs
Task T006 [P] [US1]: README.md
Task T007 [P] [US1]: src/PackageReadme.md
-> Then T008 (Verification gate) -> T009 (Review gate) -> T010 (Auto-commit)
```

### Parallel Example: User Story 3

```text
Task T016 [P] [US3]: docs/architecture.md
Task T017 [P] [US3]: site/index.html
Task T018 [P] [US3]: AGENTS.md
-> Then T019 (Verification + PagesStaticSite gate) -> T020 (Review gate) -> T021 (Auto-commit)
```

---

## Implementation Strategy

### MVP First (User Story 1 Only)

1. Complete Phase 1: Setup (`T001`–`T002`)
2. Complete Phase 2: User Story 1 (`T003`–`T010`: metadata, XML docs, `README.md`, `src/PackageReadme.md`, verify, review, commit)
3. **STOP and VALIDATE**: Confirm `.nuspec` tags/description and all doc invariants pass independently

### Incremental Delivery

1. Setup (`T001`–`T002`)
2. User Story 1 (`T003`–`T010`) -> verify, review, commit (MVP)
3. User Story 2 (`T011`–`T015`) -> verify, review, commit
4. User Story 3 (`T016`–`T021`) -> verify + `Layer=PagesStaticSite`, review, commit
5. User Story 4 (`T022`–`T025`) -> verify + targeted `--filter-query` + lean-repo diff check, review, commit
6. Polish (`T026`–`T027`) -> final `quickstart.md` validation

---

## Notes

- `[P]` tasks touch different files with no ordering dependency
- `[Story]` label maps each user story task to `US1`–`US4` for traceability
- Do NOT write SpecKit planning IDs or filenames (`FR-nnn`, `SC-nnn`, `US<n>`, `T001`, `research.md`, `plan.md`, `tasks.md`) in C#, Razor, or JS comments (including XML docs in `src/A2Ui.Blazor/`)
- Zero decorative emojis in owned human-facing documents and source/XML comments
- One auto-commit per completed vertical slice, staged by explicit path; never push, never use `--no-verify`
- Do NOT modify read-only upstream files under `specification/`, `catalogs/basic/v1/`, or `conformance/`, and do NOT modify `src/A2Ui.AgUi/`
