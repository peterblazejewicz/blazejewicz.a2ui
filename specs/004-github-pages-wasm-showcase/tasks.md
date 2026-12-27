---

description: "Task list for 004-github-pages-wasm-showcase"
---

# Tasks: GitHub Pages Static WASM Showcase and Zero-Install Composer Evaluation

**Input**: Design documents from `/specs/004-github-pages-wasm-showcase/`

**Prerequisites**: `plan.md`, `spec.md`, `research.md`, `data-model.md`, `contracts/` (`static-site-layout-contract.md`, `static-security-and-pages-workflow-contract.md`), `quickstart.md`

**Tests**: Tests are MANDATORY for static HTML/CSP security invariants, origin isolation, plain-static-server smoke verification (`Layer=PagesStaticSite`), and trimmed WASM E2E verification (`.specify/memory/constitution.md`, Principle III). Write tests FIRST so they fail before implementation.

**Organization**: Tasks are grouped into standalone vertical slices (Setup + Foundational, each User Story, and Polish). Each slice ends with a verification gate, a fresh-context review gate, and an explicit-path auto-commit before the next slice begins.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies; structured for up to 3 concurrent subagents per wave)
- **[Story]**: Which user story this task belongs to (`US1`, `US2`, `US3`, `US4`)
- Exact file paths are included in every task description

## Path Conventions

- **Landing page**: `site/index.html`, `site/css/site.css`
- **Tooling / CI**: `tools/assemble-pages.sh`, `tools/assemble-pages.ps1`, `.github/workflows/pages.yml`, `.github/workflows/ci.yml`, `.gitignore`
- **Samples**: `samples/A2Ui.Blazor.Composer.Host/`, `samples/A2Ui.Avalonia.Composer.Host/`
- **Tests**: `tests/A2Ui.Core.Tests/`, `tests/A2Ui.Wasm.E2E.Tests/`
- **Docs**: `README.md`, `docs/composer-dx.md`

---

## Phase 1: Setup & Phase 2: Foundational (Shared Infrastructure)

**Purpose**: Confirm a clean baseline on `feat/milestone-004` and add `/_site/` ignore protection before any user story work begins

**⚠️ CRITICAL**: No user story work can begin until this phase is complete

- [X] T001 Verify clean baseline on `feat/milestone-004` (`git status --short`), run `tools/verify.ps1` (or `bash tools/verify.sh`), and confirm read-only `catalogs/basic/v1/catalog.json`, `Directory.Build.props` (`0.5.0`), and `src/A2Ui.Composer*/*.csproj` (`0.2.0-preview.1`) match `plan.md`
- [X] T002 Add `/_site/` ignore entry in `.gitignore` so assembled local static showcase bundles are never tracked
- [X] T003 Verification gate (Setup + Foundational): `tools/verify.ps1` (or `bash tools/verify.sh`) passes with zero warnings
- [X] T004 Review gate (Setup + Foundational): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against its tasks, cited spec/contract sections, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run the verification gate; record non-blocking findings or one-line rejections in the implement report
- [X] T005 Auto-commit (Setup + Foundational): verify `git status --short` has no unrelated changes, stage only this phase's file (`.gitignore`) by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: Baseline is verified clean and `/_site/` is ignored; User Story 1 can begin

---

## Phase 3: User Story 1 - Zero-Install 60-Second Evaluator Landing Page and 1-Click Composer Deep Links (Priority: P1) — MVP

**Goal**: Deliver the lightweight, zero-JS, strict-CSP static evaluator landing page (`site/index.html` + `site/css/site.css`) with configurable base-URL placeholders generating all 4 encoded `https://a2ui-project.github.io/composer/?renderer=...` deep links, relative intra-site links, canonical GitHub `blob/main/docs/...` links, quick-start snippets with the clarified `tools/pack.sh` vs. `dotnet pack` availability note, and the Avalonia `<canvas>` vs. Blazor DOM accessibility note

**Independent Test**: Run `ArchitectureInvariantTests` static HTML/CSP check against `site/index.html` verifying `<meta http-equiv="Content-Security-Policy">` (no `frame-ancestors`), zero inline `<script>`, and zero inline `style=`, and inspect `site/index.html` + `site/css/site.css` for all required links, placeholders, snippets, and accessibility note

- [X] T006 [US1] Write TDD Tier 0 static HTML/CSP invariant test in `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs` validating `site/index.html` per `contracts/static-security-and-pages-workflow-contract.md` §4 and `data-model.md` (`Static Host Security Boundary.Landing-page <meta> CSP`, `Static Showcase Bundle.index.html`) — confirm test fails before `site/index.html` exists
- [X] T007 [P] [US1] Author zero-JS, strict-CSP static landing page template in `site/index.html` with `{{SITE_BASE_URL}}` / `{{SITE_BASE_URL_ENCODED}}` placeholders, all 4 encoded Composer deep links, relative intra-site links (`./blazor-composer/`, `./avalonia-composer/`, `./catalogs/basic/v1/catalog.json`), canonical GitHub `blob/main/docs/...` links (`docs/theming.md`, `docs/composer-dx.md`), quick-start `dotnet add package` snippets (`0.5.0` / `0.2.0-preview.1`) with the clarified `tools/pack.sh` (`0.5.0-dev.*`/`0.5.0-local.*`, plain `0.5.0` for tagged releases) vs. `dotnet pack` note, and Avalonia `<canvas>` vs. Blazor DOM (WCAG 2.2 AA) accessibility note per `contracts/static-site-layout-contract.md` §2 and `data-model.md` (`Static Showcase Bundle.index.html`, `Evaluator Deep Link.composerBaseUrl`, `Evaluator Deep Link.siteBaseUrl`, `Evaluator Deep Link.rendererPath`, `Evaluator Deep Link.href`, `Static Host Security Boundary.Landing-page <meta> CSP`)
- [X] T008 [P] [US1] Author self-hosted responsive Fluent 2-aligned light/dark stylesheet (`@media (prefers-color-scheme: dark)`) in `site/css/site.css` with zero external fonts or CDNs per `contracts/static-site-layout-contract.md` §2 and `data-model.md` (`Static Showcase Bundle.css/site.css`)
- [X] T009 [US1] Verification gate (User Story 1): `tools/verify.ps1` (or `bash tools/verify.sh`) passes with zero warnings
- [X] T010 [US1] Review gate (User Story 1): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against its tasks, cited spec/contract sections, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run the verification gate; record non-blocking findings or one-line rejections in the implement report
- [X] T011 [US1] Auto-commit (User Story 1): verify `git status --short` has no unrelated changes, stage only this phase's files (`tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs`, `site/index.html`, `site/css/site.css`) by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: User Story 1 (MVP) is independently functional, verified, reviewed, and committed

---

## Phase 4: User Story 2 - GitHub Pages Static-Hosting Compatibility for Both Trimmed WASM Composer Hosts (Priority: P2)

**Goal**: Enforce strict document-level `<meta http-equiv="Content-Security-Policy">` (omitting `frame-ancestors`) on both standalone WASM Composer hosts while preserving local dev `wwwroot/composer-config.json` loopback origins, Layer 3 HTTP CSP compatibility, and existing compressed transfer budgets

**Independent Test**: Run `ArchitectureInvariantTests` (covering both host `index.html` files and source `wwwroot/composer-config.json`) plus `tools/verify.ps1 -Wasm` confirming zero CSP violations, zero console errors, zero `frame-ancestors` warnings, and both hosts within existing Layer 3 compressed transfer budgets

- [ ] T012 [US2] Extend TDD Tier 0 static HTML/CSP invariant test in `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs` to cover `samples/A2Ui.Blazor.Composer.Host/wwwroot/index.html`, `samples/A2Ui.Avalonia.Composer.Host/wwwroot/index.html`, and source `wwwroot/composer-config.json` loopback allowlists per `contracts/static-security-and-pages-workflow-contract.md` §1 & §4 and `data-model.md` (`Static Host Security Boundary.Host <meta> CSP`, `Static Host Security Boundary.Local dev origin allowlist`) — confirm test fails before host `index.html` updates
- [ ] T013 [P] [US2] Add `<meta http-equiv="Content-Security-Policy">` (exact policy omitting `frame-ancestors`) inside `<head>` in `samples/A2Ui.Blazor.Composer.Host/wwwroot/index.html` per `contracts/static-security-and-pages-workflow-contract.md` §1 and `data-model.md` (`Static Host Security Boundary.Host <meta> CSP`)
- [ ] T014 [P] [US2] Add `<meta http-equiv="Content-Security-Policy">` (exact policy omitting `frame-ancestors`) inside `<head>` in `samples/A2Ui.Avalonia.Composer.Host/wwwroot/index.html` per `contracts/static-security-and-pages-workflow-contract.md` §1 and `data-model.md` (`Static Host Security Boundary.Host <meta> CSP`)
- [ ] T015 [US2] Verification gate (User Story 2): `tools/verify.ps1 -Wasm` (or `bash tools/verify.sh --wasm`) passes with zero warnings
- [ ] T016 [US2] Review gate (User Story 2): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against its tasks, cited spec/contract sections, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run the verification gate; record non-blocking findings or one-line rejections in the implement report
- [ ] T017 [US2] Auto-commit (User Story 2): verify `git status --short` has no unrelated changes, stage only this phase's files (`tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs`, `samples/A2Ui.Blazor.Composer.Host/wwwroot/index.html`, `samples/A2Ui.Avalonia.Composer.Host/wwwroot/index.html`) by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: User Stories 1 and 2 are independently functional, verified, reviewed, and committed

---

## Phase 5: User Story 3 - Automated Static-Site Assembly, Pre-Deploy Smoke Verification, and GitHub Pages Workflow (Priority: P3)

**Goal**: Provide deterministic pure-shell `_site/` assembly (`tools/assemble-pages.sh` + `tools/assemble-pages.ps1`, zero Node.js dependency), plain-static-server Playwright smoke verification covering the full `FR-006` / `FR-009` flow with zero custom headers and zero `.br` rewriting (`Layer=PagesStaticSite`), `.github/workflows/pages.yml`, and `ci.yml` PR filter coverage

**Independent Test**: Assemble `_site/` with `tools/assemble-pages.*`, run `dotnet test tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj --configuration Release --no-build -- --filter-trait Layer=PagesStaticSite` against unmodified `_site/` under `/blazejewicz.a2ui/` confirming full `FR-006` flow, untrusted-origin rejection, `brotliResponses == 0`, zero CSP/page/console errors, and logged uncompressed cold-start byte counts, plus `ArchitectureInvariantTests.NodeToolingPin_MatchesNvmrcComposerPinAndWorkflows`

- [ ] T018 [P] [US3] Implement POSIX deterministic `_site/` assembler in `tools/assemble-pages.sh` (flags `--output`, `--base-url`, `--skip-publish`, URL validation, placeholder substitution, empty `.nojekyll`, both host publishes, verbatim `catalogs/basic/v1/catalog.json`, overwriting only `_site/*/composer-config.json` while preserving source `wwwroot/composer-config.json`, post-assembly self-checks) per `contracts/static-site-layout-contract.md` §1 & §3 and `data-model.md` (`Evaluator Deep Link.siteBaseUrl`, `Static Showcase Bundle..nojekyll`, `Static Showcase Bundle.blazor-composer/`, `Static Showcase Bundle.blazor-composer/composer-config.json`, `Static Showcase Bundle.avalonia-composer/`, `Static Showcase Bundle.avalonia-composer/composer-config.json`, `Static Showcase Bundle.catalogs/basic/v1/catalog.json`, `Static Host Security Boundary.Local dev origin allowlist`, `Static Host Security Boundary.Published origin allowlist`)
- [ ] T019 [P] [US3] Implement PowerShell deterministic `_site/` assembler in `tools/assemble-pages.ps1` (flags `-Output`, `-BaseUrl`, `-SkipPublish`, identical behavior preserving source `wwwroot/composer-config.json` and post-assembly self-checks) per `contracts/static-site-layout-contract.md` §1 & §3 and `data-model.md` (`Evaluator Deep Link.siteBaseUrl`, `Static Showcase Bundle..nojekyll`, `Static Showcase Bundle.blazor-composer/`, `Static Showcase Bundle.blazor-composer/composer-config.json`, `Static Showcase Bundle.avalonia-composer/`, `Static Showcase Bundle.avalonia-composer/composer-config.json`, `Static Showcase Bundle.catalogs/basic/v1/catalog.json`, `Static Host Security Boundary.Local dev origin allowlist`, `Static Host Security Boundary.Published origin allowlist`)
- [ ] T020 [P] [US3] Create `tests/A2Ui.Wasm.E2E.Tests/Fixtures/PlainStaticSiteServer.cs` serving assembled `_site/` under `/blazejewicz.a2ui/` via plain `UseFileServer` (zero custom HTTP headers, zero `.br` `Content-Encoding: br` header rewriting, explicit MIME mappings, separate harness and attacker loopback origins) per `contracts/static-security-and-pages-workflow-contract.md` §5 and `data-model.md` (`Static Delivery & Compression Profile.Delivery Mode`, `Static Delivery & Compression Profile.Brotli Responses on Plain Static`)
- [ ] T021 [US3] Implement `tests/A2Ui.Wasm.E2E.Tests/Suites/GitHubPagesStaticSiteE2eTests.cs` (`[Trait("Category", "E2E")]`, `[Trait("Layer", "PagesStaticSite")]`) resolving `_site/` from `A2UI_PAGES_SITE_DIR` (or falling back to `--skip-publish` temp-dir assembly via `tools/assemble-pages.ps1` on Windows / `tools/assemble-pages.sh` on POSIX, or clean `Assert.Skip` when Avalonia WASM publish output is absent), verifying unmodified `_site/` (`.nojekyll`, verbatim `catalog.json`, locked `composer-config.json`, landing page CSP/links/snippets/accessibility note, untrusted-origin rejection with 0 outbound responses) and trusted-harness `context.RouteAsync` (`**/composer-config.json` only) full `FR-006` / `FR-009` flow on both hosts (`RENDERER_READY`, `A2UI_CATALOG`, `GET_DEMOS`, `GET_COMPONENT_USAGES`, `RENDER_A2UI`, `SET_THEME`, `HIGHLIGHT_COMPONENT`, `?preset=fluent2|composer` + unknown fallback), asserting `brotliResponses == 0` and 0 CSP/page/console errors, and logging exact uncompressed cold-start byte counts per `contracts/static-security-and-pages-workflow-contract.md` §5 and `data-model.md` (`Static Host Security Boundary.Runtime bridge origin check`, `Static Delivery & Compression Profile.Uncompressed Cold-Start Bytes`, `Static Delivery & Compression Profile.Brotli Responses on Plain Static`)
- [ ] T022 [P] [US3] Create `.github/workflows/pages.yml` (`build` + pre-deploy `Layer=PagesStaticSite` smoke gate + `deploy`, zero Node.js dependency) per `contracts/static-security-and-pages-workflow-contract.md` §2 and `data-model.md` (`Pages Deployment Pipeline.Triggers`, `Pages Deployment Pipeline.Permissions`, `Pages Deployment Pipeline.Concurrency`, `Pages Deployment Pipeline.SDK / Workload`, `Pages Deployment Pipeline.Node.js Dependency`, `Pages Deployment Pipeline.Pre-Deploy Gate`, `Pages Deployment Pipeline.Actions`, `Pages Deployment Pipeline.Environment`)
- [ ] T023 [P] [US3] Extend `.github/workflows/ci.yml` `tier3-wasm-e2e` PR path-detection regex to include `site/`, `tools/`, and `.github/workflows/pages.yml` per `contracts/static-security-and-pages-workflow-contract.md` §3
- [ ] T024 [US3] Verification gate (User Story 3): run `tools/assemble-pages.ps1` (or `bash tools/assemble-pages.sh`) + `bash -n tools/assemble-pages.sh` (plus `bash tools/assemble-pages.sh --skip-publish` into a temp dir when `bash` is available) + `Layer=PagesStaticSite` capturing real uncompressed cold-start byte totals for both hosts, then verify `tools/verify.ps1 -Wasm` (or `bash tools/verify.sh --wasm`) passes with zero warnings (retaining existing Layer 3 compressed budgets per `data-model.md`: `Static Delivery & Compression Profile.Compressed Layer 3 Budget`)
- [ ] T025 [US3] Review gate (User Story 3): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against its tasks, cited spec/contract sections, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run the verification gate; record non-blocking findings or one-line rejections in the implement report
- [ ] T026 [US3] Auto-commit (User Story 3): verify `git status --short` has no unrelated changes, stage only this phase's files (`tools/assemble-pages.sh`, `tools/assemble-pages.ps1`, `tests/A2Ui.Wasm.E2E.Tests/Fixtures/PlainStaticSiteServer.cs`, `tests/A2Ui.Wasm.E2E.Tests/Suites/GitHubPagesStaticSiteE2eTests.cs`, `.github/workflows/pages.yml`, `.github/workflows/ci.yml`) by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: User Stories 1, 2, and 3 are independently functional, verified, reviewed, and committed

---

## Phase 6: User Story 4 - Live Showcase Documentation and Package/Repository Hygiene (Priority: P4)

**Goal**: Publish live showcase links, GitHub Pages static-hosting constraints, and measured uncompressed cold-start byte sizes in `README.md` and `docs/composer-dx.md` while confirming zero NuGet version bumps and zero upstream file edits

**Independent Test**: Review `README.md` and `docs/composer-dx.md`, verify empty diff on upstream trees and version files, and confirm `tools/verify.ps1 -Wasm` passes cleanly

- [ ] T027 [P] [US4] Update root `README.md` with live showcase landing-page link, all 4 1-click Composer deep links, and published `catalogs/basic/v1/catalog.json` link per `contracts/static-site-layout-contract.md` §2
- [ ] T028 [P] [US4] Update `docs/composer-dx.md` with hosted showcase links, GitHub Pages static-hosting constraints (no custom headers, no `frame-ancestors`, no `COOP`/`COEP`, no server-side `.br` rewriting, `.nojekyll`), and the real measured uncompressed cold-start byte sizes logged in `T024` per `data-model.md` (`Static Delivery & Compression Profile.Uncompressed Cold-Start Bytes`, `Static Delivery & Compression Profile.Delivery Mode`)
- [ ] T029 [US4] Verify zero NuGet version bumps and zero upstream reference edits via `git diff --stat -- specification/ catalogs/basic/v1/ conformance/ Directory.Build.props src/A2Ui.Composer*/*.csproj`
- [ ] T030 [US4] Verification gate (User Story 4): `tools/verify.ps1 -Wasm` (or `bash tools/verify.sh --wasm`) passes with zero warnings
- [ ] T031 [US4] Review gate (User Story 4): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against its tasks, cited spec/contract sections, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run the verification gate; record non-blocking findings or one-line rejections in the implement report
- [ ] T032 [US4] Auto-commit (User Story 4): verify `git status --short` has no unrelated changes, stage only this phase's files (`README.md`, `docs/composer-dx.md`) by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: User Stories 1–4 are independently functional, verified, reviewed, and committed

---

## Phase 7: Polish & Cross-Cutting Concerns

**Purpose**: End-to-end `quickstart.md` validation (including custom `--base-url` override check and clean comments verification) and final gate pass

- [ ] T033 Run `quickstart.md` validation scenarios end-to-end (including testing custom `-BaseUrl` / `--base-url` substitution, confirming `_site/` stays untracked via `git status --short`, and verifying zero planning IDs in comments)
- [ ] T034 Verification gate (Polish): `tools/verify.ps1 -Wasm` (or `bash tools/verify.sh --wasm`) passes with zero warnings (skip re-commit if no files changed)
- [ ] T035 Review gate (Polish): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of any Polish diff (if files changed) against `quickstart.md`, `spec.md`, and `.specify/memory/constitution.md`; fix blocking findings and re-run verification
- [ ] T036 Auto-commit (Polish): if Polish modified any files, verify `git status --short` has no unrelated changes, stage only those files by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive message, never use `--no-verify`, never push (otherwise skip)

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup + Foundational (Phase 1–2)**: No dependencies — starts immediately
- **User Story 1 (Phase 3)**: Depends on Phase 1–2 completion
- **User Story 2 (Phase 4)**: Depends on Phase 3 completion (extends `ArchitectureInvariantTests.cs` cleanly after US1 commits)
- **User Story 3 (Phase 5)**: Depends on Phase 3 (`site/`) and Phase 4 (host `<meta>` CSP tags) completion so assembled `_site/` passes `Layer=PagesStaticSite`
- **User Story 4 (Phase 6)**: Depends on Phase 5 completion (`T024` provides real measured uncompressed cold-start byte totals for `docs/composer-dx.md`)
- **Polish (Phase 7)**: Depends on Phase 6 completion

### Within Each User Story

- Tests (`T006`, `T012`, `T020`–`T021`) before or alongside implementation; TDD invariant tests verified red before green
- Verification gate → Review gate → Auto-commit before moving to the next phase

## Parallel Execution Examples (Up to 3 Concurrent Subagents)

- **User Story 1**: After `T006` fails red, dispatch `T007` (`site/index.html`) and `T008` (`site/css/site.css`) in parallel (2 subagents).
- **User Story 2**: After `T012` fails red, dispatch `T013` (`A2Ui.Blazor.Composer.Host/wwwroot/index.html`) and `T014` (`A2Ui.Avalonia.Composer.Host/wwwroot/index.html`) in parallel (2 subagents).
- **User Story 3**:
  - Wave 1 (3 subagents): `T018` (`tools/assemble-pages.sh`), `T019` (`tools/assemble-pages.ps1`), `T020` (`PlainStaticSiteServer.cs`).
  - Wave 2 (3 subagents): `T021` (`GitHubPagesStaticSiteE2eTests.cs`), `T022` (`.github/workflows/pages.yml`), `T023` (`.github/workflows/ci.yml`).
- **User Story 4**: Dispatch `T027` (`README.md`) and `T028` (`docs/composer-dx.md`) in parallel (2 subagents) once `T024` byte totals are captured.

## Implementation Strategy

### MVP First (User Story 1 Only)

1. Complete Phase 1–2: Setup + Foundational (`T001`–`T005`)
2. Complete Phase 3: User Story 1 (`T006`–`T011`)
3. **STOP and VALIDATE**: Confirm `site/index.html` + `site/css/site.css` pass Tier 0 CSP invariants independently

### Incremental Delivery

1. Setup + Foundational → clean baseline + `/_site/` ignored
2. User Story 1 → strict-CSP landing page + Tier 0 invariants (MVP)
3. User Story 2 → `<meta>` CSP on both trimmed WASM hosts + Tier 0/3 checks
4. User Story 3 → deterministic `_site/` assemblers + plain-static E2E smoke test + Pages workflow + `ci.yml` filter
5. User Story 4 → live showcase docs + measured uncompressed byte sizes + hygiene check
6. Polish → `quickstart.md` validation + final gate

## Notes

- `[P]` tasks = different files, no dependencies
- `[Story]` label maps each task to its user story (`US1`–`US4`) for traceability
- Do NOT write SpecKit planning IDs or file names (`FR-nnn`, `SC-nnn`, `US<n>`, `T001`, `research.md`, `plan.md`, `tasks.md`) in C#, Razor, JS, HTML, CSS, shell, or YAML comments
- Do NOT modify read-only upstream files under `specification/`, `catalogs/basic/v1/`, or `conformance/`
- Do NOT bump NuGet package versions (`lock-step:a2ui` stays `0.5.0`; preview Composer stays `0.2.0-preview.1`)
- Run `cupid` `guard` before the first edit and `cupid` `review` (`cupid-reviewer` subagent) after `/speckit-implement` completes
- One auto-commit per completed standalone vertical slice, staged by explicit path; never push, never use `--no-verify`
