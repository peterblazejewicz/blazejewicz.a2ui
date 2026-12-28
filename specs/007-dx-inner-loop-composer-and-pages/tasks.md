---

description: "Task list for DX Inner Loop, Symmetric Galleries, Local Composer, and GitHub Pages"
---

# Tasks: DX Inner Loop, Symmetric Galleries, Local Composer, and GitHub Pages

**Input**: Design documents from `/specs/007-dx-inner-loop-composer-and-pages/`

**Prerequisites**: plan.md (required), spec.md (required for user stories), research.md, data-model.md, contracts/, quickstart.md

**Tests**: Tests are MANDATORY for protocol, adapter, validation, security, renderer contract, and bug-fix changes (`.specify/memory/constitution.md`, Principle III). Write tests FIRST so they fail before implementation. Pin cross-renderer behavior in `tests/A2Ui.Renderer.ContractTests/` so both Avalonia and Blazor test projects exercise it.

**Organization**: Tasks are grouped into standalone vertical slices (Setup + Foundational, each User Story, and Polish). Each slice ends with a verification gate, a fresh-context review gate, and an explicit-path auto-commit before the next slice begins.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies)
- **[Story]**: Which user story this task belongs to (e.g., US1, US2, US3, US4, US5)
- Include exact file paths in descriptions

## Path Conventions

- **Build & Config**: `Directory.Build.props`, `Directory.Build.targets`, `A2Ui.slnx`, `A2Ui.Wasm.slnx`, `.gitignore`, `AGENTS.md`
- **Tooling & Workflows**: `tools/`, `.github/workflows/`
- **Samples**: `samples/A2Ui.Gallery.Shared/`, `samples/A2Ui.CustomCatalog.Sample/`, `samples/A2Ui.CustomCatalog.Sample.Avalonia/`, `samples/A2Ui.CustomCatalog.Sample.Blazor/`, `samples/A2Ui.Avalonia.Gallery/`, `samples/A2Ui.Blazor.Gallery/`, `samples/A2Ui.Blazor.Gallery.Client/`, `samples/A2Ui.Blazor.Composer.Host/`, `samples/A2Ui.Avalonia.Composer.Host/`
- **Tests**: `tests/A2Ui.Core.Tests/`, `tests/A2Ui.Avalonia.Tests/`, `tests/A2Ui.Blazor.Tests/`, `tests/A2Ui.Composer.Tests/`, `tests/A2Ui.Renderer.ContractTests/`, `tests/A2Ui.Blazor.E2E.Tests/`, `tests/A2Ui.Wasm.E2E.Tests/`
- **Docs & Site**: `README.md`, `CHANGELOG.md`, `docs/`, `site/`

---

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Establish gitignore rules, split the monolithic custom catalog sample by renderer boundary, and create the shared non-packable gallery support library

- [X] T001 Add `/.composer-src/` to `.gitignore` so locally cached pinned `a2ui-project/composer` clones remain untracked
- [X] T002 Split `samples/A2Ui.CustomCatalog.Sample/A2Ui.CustomCatalog.Sample.csproj` into renderer-agnostic core + Composer metadata (`samples/A2Ui.CustomCatalog.Sample/A2Ui.CustomCatalog.Sample.csproj` referencing only `src/A2Ui.Core/A2Ui.Core.csproj` and `src/A2Ui.Composer/A2Ui.Composer.csproj`), `samples/A2Ui.CustomCatalog.Sample.Avalonia/A2Ui.CustomCatalog.Sample.Avalonia.csproj` (`MetricCardCatalogEntry`, `RatingBarCatalogEntry`, `SampleCustomCatalogAvaloniaExtensions.AddSampleCustomCatalog`), and `samples/A2Ui.CustomCatalog.Sample.Blazor/A2Ui.CustomCatalog.Sample.Blazor.csproj` (`Microsoft.NET.Sdk.Razor`; `MetricCard.razor/.cs`, `RatingBar.razor/.cs`, `SampleCustomCatalogBlazorExtensions.AddSampleCustomCatalog`, `wwwroot/css/sample-custom-catalog.css`), preserving `Blazejewicz.A2Ui.CustomCatalog.Sample*` namespaces, temporarily carrying `<NoWarn>$(NoWarn);CS1591</NoWarn>` on the 2 new non-packable projects until `T014`–`T015`, and updating `A2Ui.slnx`, `A2Ui.Wasm.slnx`, `tests/A2Ui.Avalonia.Tests/A2Ui.Avalonia.Tests.csproj`, `tests/A2Ui.Blazor.Tests/A2Ui.Blazor.Tests.csproj`, `tests/A2Ui.Composer.Tests/A2Ui.Composer.Tests.csproj`, and `docs/custom-catalogs.md`
- [X] T003 Create non-packable `samples/A2Ui.Gallery.Shared/A2Ui.Gallery.Shared.csproj` (`net10.0`, `<IsPackable>false</IsPackable>`, temporarily carrying `<NoWarn>$(NoWarn);CS1591</NoWarn>` until `T014`–`T015`, referencing only `src/A2Ui.Core/A2Ui.Core.csproj`) and register it in `A2Ui.slnx`
- [X] T004 [P] Add `<Content Link="Specs/..." />` golden 79-example corpus packaging (`tests/fixtures/legacy-examples/v0_9/minimal/*.json`, `tests/fixtures/legacy-examples/v0_9_1/basic/*.json` excluding `00_*.json`, and `catalogs/basic/v1/examples/*.json` excluding `scaffold-*.json`) in `samples/A2Ui.Gallery.Shared/A2Ui.Gallery.Shared.csproj`, keeping `tests/A2Ui.Avalonia.Tests`'s extra 14 smoke fixtures isolated

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Build shared corpus, payload codec, telemetry collector, Kitchen Sink, and Host Code snippet infrastructure in `samples/A2Ui.Gallery.Shared/` required by all downstream stories

**⚠️ CRITICAL**: No user story work can begin until this phase is complete

- [X] T005 [P] Write failing Tier 0 unit tests in `tests/A2Ui.Core.Tests/GallerySharedServicesTests.cs` (referencing `samples/A2Ui.Gallery.Shared/A2Ui.Gallery.Shared.csproj`) covering `GalleryCorpusLoader` 79-example normalization, `GalleryPayloadCodec` encode/decode/desktop URL extraction/`> 64 KiB` rejection/invalid inputs, and `GalleryTelemetryCollector` `ActivityListener` + `MeterListener` capture with 100-entry ring buffer cap
- [X] T006 [P] Implement `GalleryExampleItem` (`GalleryExampleItem.Id`, `GalleryExampleItem.Name`, `GalleryExampleItem.Title`, `GalleryExampleItem.Filename`, `GalleryExampleItem.Description`, `GalleryExampleItem.ProtocolVersion`, `GalleryExampleItem.IsBasic`, `GalleryExampleItem.RawJsonMessages` per `data-model.md`), `GalleryCorpusLoader`, and AOT `GalleryJsonContext` per `contracts/gallery-and-playground-contract.md` §1 in `samples/A2Ui.Gallery.Shared/Corpus/GalleryExampleItem.cs` and `samples/A2Ui.Gallery.Shared/Corpus/GalleryCorpusLoader.cs`
- [X] T007 [P] Implement `GalleryPayloadCodec` for `ShareablePayloadLink` (`data-model.md`: `#payload=<base64url>` fragment format, desktop full-URL/fragment/raw inputs, `65,536`-byte / `64 KiB` UTF-8 decoded cap, and error states `InvalidBase64Url`, `ExceedsMaxSize`, `EmptyPayload`, `InvalidJson`) per `contracts/gallery-and-playground-contract.md` §2 in `samples/A2Ui.Gallery.Shared/Payloads/GalleryPayloadCodec.cs`
- [X] T008 [P] Implement `GalleryTelemetryCollector`, `GalleryTelemetryEntry` (`GalleryTelemetryEntry.TimestampUtc`, `GalleryTelemetryEntry.SourceName`, `GalleryTelemetryEntry.Name`, `GalleryTelemetryEntry.DurationMs`, `GalleryTelemetryEntry.SurfaceId`, `GalleryTelemetryEntry.CatalogId`, `GalleryTelemetryEntry.Status` per `data-model.md`), and `GalleryTelemetrySnapshot` (`GalleryTelemetrySnapshot.ErrorCount`, `GalleryTelemetrySnapshot.SurfaceOperationCount`, `GalleryTelemetrySnapshot.ActiveSurfaces`, 100-entry ring buffer cap per `data-model.md`) subscribing to the 5 library `ActivitySource`s and `A2Ui.Core` `Meter` per `contracts/gallery-and-playground-contract.md` §3 in `samples/A2Ui.Gallery.Shared/Telemetry/GalleryTelemetryCollector.cs`
- [X] T009 [P] Implement dynamic Basic Catalog `v1` `GalleryKitchenSink` (reading component names from `catalogs/basic/v1/catalog.json`, 18 components at baseline, plus `MetricCard`/`RatingBar` custom catalog demo payload) and `GalleryHostCodeSamples` in `samples/A2Ui.Gallery.Shared/KitchenSink/GalleryKitchenSink.cs` and `samples/A2Ui.Gallery.Shared/Snippets/GalleryHostCodeSamples.cs`
- [X] T010 Run `dotnet test` across `tests/A2Ui.Core.Tests/A2Ui.Core.Tests.csproj`, `tests/A2Ui.Avalonia.Tests/A2Ui.Avalonia.Tests.csproj`, `tests/A2Ui.Blazor.Tests/A2Ui.Blazor.Tests.csproj`, and `tests/A2Ui.Composer.Tests/A2Ui.Composer.Tests.csproj` to confirm `T005` passes and the split `A2Ui.CustomCatalog.Sample*` projects compile cleanly
- [X] T011 Verification gate (Setup + Foundational): run `tools/verify.ps1` (or `bash tools/verify.sh`), `dotnet format A2Ui.Wasm.slnx --verify-no-changes`, and `dotnet build A2Ui.Wasm.slnx --configuration Release --tl:off` and confirm zero warnings
- [X] T012 Review gate (Setup + Foundational): fresh-context read-only review (`code-reviewer` running `code-review-and-quality` plus `cupid-reviewer`) of the Phase 1–2 diff against `T001`–`T010`, `data-model.md`, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run `T011`
- [X] T013 Auto-commit (Setup + Foundational): verify `git status --short` has no unrelated changes, stage only Phase 1–2 files by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: Foundation ready — user story implementation can now begin

---

## Phase 3: User Story 1 - Frictionless Native `.NET` Inner Loop and Cross-Platform Local Packing (Priority: P1) 🎯 MVP

**Goal**: Scope `TreatWarningsAsErrors` and `EnforceCodeStyleInBuild` to `Release`/`CI` only, gate `GenerateDocumentationFile` on `IsPackable != 'false'`, remove all 17 redundant `CS1591` suppressions, align `AGENTS.md` §4–§5 with constitution `v1.1.0`, add deterministic loopback `launchSettings.json` profiles, and ship cross-platform `tools/pack.ps1` + cleaned-up `tools/pack.sh`.

**Independent Test**: Run `dotnet watch --project samples/A2Ui.Blazor.Gallery` with an intentional non-fatal warning to confirm Hot Reload does not abort, confirm `tools/verify.ps1` (`Release`) still fails on that same warning, launch `A2Ui.Avalonia.Gallery` in `Debug` with diagnostics enabled, and run `tools/pack.ps1 -Local` + `bash tools/pack.sh --local` followed by the printed `dotnet add package` commands in a clean temporary `.NET 10` consumer app (`exit 0`, zero `NU1101`).

### Implementation for User Story 1

- [X] T014 [US1] Update `Directory.Build.props` (move `<ContinuousIntegrationBuild>` above `<TreatWarningsAsErrors>` and `<EnforceCodeStyleInBuild>`, gate both on `'$(Configuration)' == 'Release' or '$(ContinuousIntegrationBuild)' == 'true'`, remove unconditional `<GenerateDocumentationFile>true</GenerateDocumentationFile>`) and `Directory.Build.targets` (add `<GenerateDocumentationFile Condition="'$(GenerateDocumentationFile)' == '' and '$(IsPackable)' != 'false'">true</GenerateDocumentationFile>`)
- [X] T015 [P] [US1] Remove all redundant `CS1591` suppressions across all 10 non-packable `samples/*/*.csproj` (7 existing + 3 added in `T002`–`T003`) and 10 `tests/*/*.csproj` files (retaining `MTP0001` in the 8 test `.csproj` files that declare `CS1591;MTP0001`)
- [X] T016 [P] [US1] Align build-strictness wording in `AGENTS.md` §4 and §5 with `.specify/memory/constitution.md` `v1.1.0` (`Release`/`CI` scoping of `TreatWarningsAsErrors` and `EnforceCodeStyleInBuild`; `GenerateDocumentationFile=true` on packable `src/` libraries)
- [X] T017 [P] [US1] Add deterministic loopback launch profiles in `samples/A2Ui.Blazor.Composer.Host/Properties/launchSettings.json` (`http://127.0.0.1:5121`, removing `<NoDefaultLaunchSettingsFile>true</NoDefaultLaunchSettingsFile>` from `samples/A2Ui.Blazor.Composer.Host/A2Ui.Blazor.Composer.Host.csproj`) and `samples/A2Ui.Avalonia.Composer.Host/Properties/launchSettings.json` (`http://127.0.0.1:5122`) per `contracts/composer-dev-and-host-contract.md` §2
- [X] T018 [P] [US1] Implement `tools/pack.ps1` (Windows PowerShell 5.1+ parity using `System.IO.Compression.ZipFile` and `Get-FileHash -Algorithm SHA256`) and update `tools/pack.sh` (remove the dead `tools/use-local-packages.sh` reference and print copy-paste local-feed `dotnet add package` commands to stderr while preserving `<id> <version>` stdout lines) per `contracts/pages-and-pack-contract.md` §3
- [X] T019 [US1] Add Tier 0 invariant checks in `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs` verifying non-packable projects do not carry stale `CS1591` suppressions and none of the 8 `src/` library `.csproj` files disable `GenerateDocumentationFile`
- [X] T020 [US1] Validate US1 end-to-end: confirm an intentional warning in `samples/A2Ui.Blazor.Gallery` warns without aborting `Debug` build and fails `Release` build (revert test warning afterward), and run `tools/pack.ps1 -Local` + verify printed `dotnet add package` commands succeed (`exit 0`, zero `NU1101`) in a clean temporary `.NET 10` consumer app
- [X] T021 [US1] Verification gate (User Story 1): `tools/verify.ps1` (or `bash tools/verify.sh`) and `dotnet format A2Ui.Wasm.slnx --verify-no-changes` pass with zero warnings
- [X] T022 [US1] Review gate (User Story 1): fresh-context read-only review (`code-reviewer` running `code-review-and-quality` plus `cupid-reviewer`) of the US1 diff against `T014`–`T020`, `spec.md` US1, `contracts/pages-and-pack-contract.md`, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run `T021`
- [X] T023 [US1] Auto-commit (User Story 1): verify `git status --short` has no unrelated changes, stage only US1 files by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: User Story 1 (MVP) is independently functional, verified, reviewed, and committed

---

## Phase 4: User Story 2 - Symmetric Interactive Galleries with Telemetry and Static Web `/playground/` (Priority: P2)

**Goal**: Bring `A2Ui.Blazor.Gallery` and `A2Ui.Avalonia.Gallery` to feature parity over `A2Ui.Gallery.Shared`, eliminate the 3-way corpus loader duplication, and publish `A2Ui.Blazor.Gallery.Client` statically as `/playground/` with strict `<meta>` CSP and subpath-safe `examples.json`.

**Independent Test**: Load a valid payload and open a `#payload=<base64url>` URL in `A2Ui.Blazor.Gallery` (and paste a fragment/URL, copy a shareable link, and verify `> 64 KiB` decoded rejection in both galleries); verify Action Log, `DataModel` JSON Inspector, Message Stepper, Telemetry Panel (`Surface.*`, `Renderer.Render`, `a2ui.errors`), Kitchen Sink, Host Code tab, Light/Dark, Fluent 2 ↔ Composer preset (+ Avalonia `Fluent2Theme` ↔ `FluentTheme`), and `A2Ui.CustomCatalog.Sample` toggles; confirm static `/playground/` loads under strict `<meta>` CSP while `/wasm` and `/auto` remain green.

### Tests for User Story 2 (MANDATORY - write first) ⚠️

- [X] T024 [P] [US2] Write failing tests first in `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs` (register `samples/A2Ui.Blazor.Gallery.Client/wwwroot/playground.html` in `StaticHtmlPages_EnforceStrictMetaCspWithoutInlineScriptsOrStyles`), `tests/A2Ui.Blazor.Tests/GalleryWorkspaceTests.cs` (bUnit tests for Live JSON, `#payload=`, `> 64 KiB` rejection, stepper, `DataModel` inspector, telemetry panel, Kitchen Sink, preset/custom-catalog toggles, Host Code tab), and `tests/A2Ui.Avalonia.Tests/GalleryViewModelTests.cs` (Live JSON, `#payload=` paste/copy, `> 64 KiB` rejection, search, telemetry panel, Kitchen Sink, preset/theme/custom-catalog toggles)

### Implementation for User Story 2

- [X] T025 [P] [US2] Replace the duplicated corpus logic in `tests/A2Ui.Renderer.ContractTests/Suites/GalleryCorpusLoader.cs` by referencing `samples/A2Ui.Gallery.Shared/A2Ui.Gallery.Shared.csproj` from `tests/A2Ui.Renderer.ContractTests/A2Ui.Renderer.ContractTests.csproj` and delegating to `GalleryCorpusLoader`
- [X] T026 [US2] Move `css/gallery.css` and `js/gallery-theme.js` from `samples/A2Ui.Blazor.Gallery/wwwroot/` to `samples/A2Ui.Blazor.Gallery.Client/wwwroot/`, add `samples/A2Ui.Blazor.Gallery.Client/wwwroot/playground.html` (exact strict `<meta>` CSP, `<base href="./" />`, `autostart="false"` on `blazor.webassembly.js`), `samples/A2Ui.Blazor.Gallery.Client/wwwroot/js/playground-boot.js` (`Blazor.start({ environment: "StandalonePlayground" })`), and `samples/A2Ui.Blazor.Gallery.Client/PlaygroundApp.razor` per `contracts/gallery-and-playground-contract.md` §4
- [X] T027 [US2] Update `samples/A2Ui.Blazor.Gallery/Program.cs` (add `--export-examples <outputPath>` CLI mode reusing `GalleryCorpusLoader` + `GalleryJsonContext`, replace `FileGalleryExampleSource` internals with `A2Ui.Gallery.Shared`, register `AddSampleCustomCatalog` from `A2Ui.CustomCatalog.Sample.Blazor`) and `samples/A2Ui.Blazor.Gallery.Client/Program.cs` + `samples/A2Ui.Blazor.Gallery.Client/Services/HttpGalleryExampleSource.cs` (mount `PlaygroundApp` only when `Environment == "StandalonePlayground"`, fetch relative `"examples.json"` vs. `"/api/examples"`, register `AddSampleCustomCatalog`) per `contracts/gallery-and-playground-contract.md` §1 & §4
- [X] T028 [US2] Upgrade `samples/A2Ui.Blazor.Gallery.Client/Components/GalleryWorkspace.razor` and external assets in `samples/A2Ui.Blazor.Gallery.Client/wwwroot/css/gallery.css` and `samples/A2Ui.Blazor.Gallery.Client/wwwroot/js/gallery-theme.js` (hash read/copy, preset stylesheet toggle, zero inline `style=` / `MarkupString`) to implement the full symmetric feature matrix (Live JSON, `#payload=`, stepper, Action/DataModel/Diagnostics log, `DataModel` inspector, `GalleryTelemetryCollector` panel, search, Kitchen Sink, Host Code tab, Light/Dark, preset, custom catalog toggle) per `contracts/gallery-and-playground-contract.md` §2–§3
- [X] T029 [P] [US2] Upgrade `samples/A2Ui.Avalonia.Gallery/` (`A2Ui.Avalonia.Gallery.csproj` referencing `A2Ui.Gallery.Shared` and `A2Ui.CustomCatalog.Sample.Avalonia`; replace `Services/GalleryDataLoader.cs` with `GalleryCorpusLoader`; update `ViewModels/GalleryViewModel.cs`, `Views/GalleryWindow.axaml`, `Views/GalleryWindow.axaml.cs`, `App.axaml`, `App.axaml.cs`) to implement the full symmetric feature matrix (Live JSON, `#payload=` paste/copy, Action/DataModel/Diagnostics log, `GalleryTelemetryCollector` panel, `DataModel` inspector, stepper, search, Kitchen Sink, Host Code tab, Light/Dark, Fluent 2 ↔ Composer preset, `Fluent2Theme` ↔ `FluentTheme`, `A2Ui.CustomCatalog.Sample` toggle) per `contracts/gallery-and-playground-contract.md` §2–§3
- [X] T030 [US2] Extend `tests/A2Ui.Blazor.E2E.Tests/Suites/CspAndAccessibilityAxeE2eTests.cs` (and `tests/A2Ui.Blazor.E2E.Tests/Suites/RenderModeAndHydrationE2eTests.cs` if needed) to verify `/wasm` and `/auto` telemetry panel rendering and `#payload=` loading with zero CSP violations
- [X] T031 [US2] Run `A2Ui.Core.Tests`, `A2Ui.Blazor.Tests`, `A2Ui.Avalonia.Tests`, and `A2Ui.Blazor.E2E.Tests` to confirm `T024` and `T030` pass
- [X] T032 [US2] Verification gate (User Story 2): `tools/verify.ps1 -E2E` (or `bash tools/verify.sh --e2e`) passes with zero warnings
- [X] T033 [US2] Review gate (User Story 2): fresh-context read-only review (`code-reviewer` running `code-review-and-quality` plus `cupid-reviewer`) of the US2 diff against `T024`–`T031`, `spec.md` US2, `contracts/gallery-and-playground-contract.md`, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run `T032`
- [X] T034 [US2] Auto-commit (User Story 2): verify `git status --short` has no unrelated changes, stage only US2 files by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: User Stories 1 and 2 are both independently functional, verified, reviewed, and committed

---

## Phase 5: User Story 3 - One-Command Local Real A2UI Composer and Opt-In Custom Catalog Loading (Priority: P3)

**Goal**: Add `tools/composer-dev.mjs` proxying cached pinned `a2ui-project/composer` with live `dotnet watch` (or `--published`) Blazor and Avalonia Composer hosts on one loopback origin (`http://127.0.0.1:4200`), and wire opt-in `?catalog=sample` into both WASM Composer hosts without breaking default Layer 3 Brotli budgets.

**Independent Test**: Run `node tools/composer-dev.mjs --route /demos`, `--custom-catalog --route /gallery`, and `--published --route /demos`; confirm repeat startup `<= 10 s`, zero LNA prompts, zero `#allow-origin-btn` dialogs, zero API keys required, `MetricCard` + `RatingBar` rendered with `?catalog=sample`, and default `/` staying within `2,240,049` B (Blazor) and `5,423,711` B (Avalonia) Brotli budgets.

### Tests for User Story 3 (MANDATORY - write first) ⚠️

- [X] T035 [P] [US3] Write failing Layer 3 E2E tests in `tests/A2Ui.Wasm.E2E.Tests/Suites/BlazorWasmComposerHostE2eTests.cs` and `tests/A2Ui.Wasm.E2E.Tests/Suites/AvaloniaWasmComposerHostE2eTests.cs` asserting `?catalog=sample` advertises and renders `MetricCard` and `RatingBar`, `?catalog=unknown` falls back safely to Basic Catalog `v1`, and default `/` remains strictly Basic Catalog `v1` within Layer 3 Brotli budgets (`2,240,049` B Blazor; `5,423,711` B Avalonia)

### Implementation for User Story 3

- [X] T036 [P] [US3] Wire opt-in `?catalog=sample` into `samples/A2Ui.Blazor.Composer.Host/A2Ui.Blazor.Composer.Host.csproj` (reference `A2Ui.CustomCatalog.Sample.Blazor`), `samples/A2Ui.Blazor.Composer.Host/Program.cs` (parse `catalog=sample` to call `MergeSampleCustomCatalog` + `AddSampleCustomCatalog`), and `samples/A2Ui.Blazor.Composer.Host/wwwroot/js/preset-init.js` (inject `_content/A2Ui.CustomCatalog.Sample.Blazor/css/sample-custom-catalog.css` only when `catalog=sample`) per `contracts/composer-dev-and-host-contract.md` §3
- [X] T037 [P] [US3] Wire opt-in `?catalog=sample` into `samples/A2Ui.Avalonia.Composer.Host/A2Ui.Avalonia.Composer.Host.csproj` (reference `A2Ui.CustomCatalog.Sample.Avalonia`) and `samples/A2Ui.Avalonia.Composer.Host/Program.cs` (parse `catalog=sample` from `args[0]` to call `MergeSampleCustomCatalog` + `AddSampleCustomCatalog`) per `contracts/composer-dev-and-host-contract.md` §3
- [X] T038 [US3] Implement `tools/composer-dev.mjs` honoring `ComposerDevSessionConfig` (`ComposerDevSessionConfig.Port`, `ComposerDevSessionConfig.RendererMode`, `ComposerDevSessionConfig.Published`, `ComposerDevSessionConfig.CustomCatalog`, `ComposerDevSessionConfig.Route`, `ComposerDevSessionConfig.OpenBrowser`, `ComposerDevSessionConfig.ComposerCommit`, `ComposerDevSessionConfig.NodeMajorVersion` per `data-model.md`) and `contracts/composer-dev-and-host-contract.md` §1 (Node `24` check, `.composer-src/` cache stamp `.a2ui-built-sha`, single loopback origin, `dotnet watch` proxy + `--published`, dynamic `composer-config.json`, strict `frame-ancestors` CSP, clean child-process shutdown)
- [X] T039 [US3] Smoke-test `node tools/composer-dev.mjs` (default watch mode, `--custom-catalog`, and `--published`) confirming repeat startup `<= 10 s`, zero LNA/origin dialogs, and `MetricCard` + `RatingBar` rendering inside real Composer
- [X] T040 [US3] Verification gate (User Story 3): `tools/verify.ps1 -Wasm` (or `bash tools/verify.sh --wasm`) passes with zero warnings and both hosts remain within Layer 3 Brotli budgets (`2,240,049` B Blazor; `5,423,711` B Avalonia)
- [X] T041 [US3] Review gate (User Story 3): fresh-context read-only review (`code-reviewer` running `code-review-and-quality` plus `cupid-reviewer`) of the US3 diff against `T035`–`T039`, `spec.md` US3, `contracts/composer-dev-and-host-contract.md`, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run `T040`
- [X] T042 [US3] Auto-commit (User Story 3): verify `git status --short` has no unrelated changes, stage only US3 files by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: User Stories 1, 2, and 3 are independently functional, verified, reviewed, and committed

---

## Phase 6: User Story 4 - Same-Origin Static GitHub Pages Composer, Native Gzip WASM Loading, and Clean Bundle Assembly (Priority: P4)

**Goal**: Publish GA4-stripped pinned `a2ui-project/composer` same-origin at `/composer/` in `.github/workflows/pages.yml` and `tools/assemble-pages.{sh,ps1}`, add zero-dependency `DecompressionStream("gzip")` boot loaders and non-blank top-level notices to both WASM Composer hosts, purge stale fingerprints and `.br` sidecars, and auto-stamp `{{VERSION}}` from `Directory.Build.props`.

**Independent Test**: Run `tools/assemble-pages.ps1 -Output _site -BuildComposer` (or `.sh`) and run `GitHubPagesStaticSiteE2eTests` (`Layer=PagesStaticSite`) confirming same-origin `/composer/`, 0 GA4/tracker requests, 0 `#allow-origin-btn` dialogs, 0 console/page errors, `>= 55%` cold-start transfer reduction (`<= 2.8 MiB` Blazor, `<= 7.5 MiB` Avalonia), non-blank top-level notices, exactly 1 `dotnet.native.*.wasm` per host, `/playground/` load under strict `<meta>` CSP, and stamped version parity with `Directory.Build.props`.

### Tests for User Story 4 (MANDATORY - write first) ⚠️

- [X] T043 [US4] Write failing static-site E2E tests in `tests/A2Ui.Wasm.E2E.Tests/Suites/GitHubPagesStaticSiteE2eTests.cs` and update `tests/A2Ui.Wasm.E2E.Tests/Fixtures/PlainStaticSiteServer.cs` asserting `StaticPagesBundleManifest` invariants (`data-model.md`: `.nojekyll`, `index.html`, `css/site.css`, `catalogs/basic/v1/catalog.json`, `playground/`, `blazor-composer/`, `avalonia-composer/`, `composer/` with `404.html` and zero GA4), `>= 55%` cold-start transfer reduction (`<= 2.8 MiB` Blazor, `<= 7.5 MiB` Avalonia), non-blank direct-open notices, 1 `dotnet.native.*.wasm` per host, 0 `.br` sidecars, `/playground/` strict `<meta>` CSP, dynamic `<VersionPrefix>` parity with `Directory.Build.props`, and allowlist containing Pages origin + `https://a2ui-project.github.io`

### Implementation for User Story 4

- [X] T044 [P] [US4] Add static `#a2ui-standalone-notice` (linking to `../composer/` and `../playground/`, revealed on `window.parent === window` before WASM boot) and native `DecompressionStream("gzip")` external ES-module loader (`autostart="false"` on `blazor.webassembly.js`, `HEAD _framework/dotnet.js` compression probe, URL strings for `dotnetjs`/`configuration`, `"application/wasm"` MIME type, uncompressed fallback) in `samples/A2Ui.Blazor.Composer.Host/wwwroot/index.html`, `samples/A2Ui.Blazor.Composer.Host/wwwroot/css/host.css`, and `samples/A2Ui.Blazor.Composer.Host/wwwroot/js/host-boot.js` per `contracts/composer-dev-and-host-contract.md` §4–§5
- [X] T045 [P] [US4] Add static `#a2ui-standalone-notice` (linking to `../composer/` and `../playground/`, revealed on `window.parent === window` before WASM boot) and native `DecompressionStream("gzip")` `dotnet.withResourceLoader(...)` logic in `samples/A2Ui.Avalonia.Composer.Host/wwwroot/index.html`, `samples/A2Ui.Avalonia.Composer.Host/wwwroot/css/host.css`, and `samples/A2Ui.Avalonia.Composer.Host/wwwroot/main.js` per `contracts/composer-dev-and-host-contract.md` §4–§5
- [X] T046 [P] [US4] Update `site/index.html` (replace hardcoded `0.5.0` with `{{VERSION}}` and point Composer/Playground links to `./composer/` and `./playground/`), `tools/assemble-pages.sh` (`--composer-dist`, `--build-composer`), and `tools/assemble-pages.ps1` (`-ComposerDist`, `-BuildComposer`) per `data-model.md` (`StaticPagesBundleManifest`) and `contracts/pages-and-pack-contract.md` §1 (publish `A2Ui.Blazor.Gallery.Client` + export `_site/playground/examples.json`, optional/CI-required GA4-stripped `/composer/` + `404.html`, purge `.br` sidecars and stale `dotnet.native.*.wasm`, stamp `{{VERSION}}` from `Directory.Build.props`, allowlist Pages origin + `https://a2ui-project.github.io` in `composer-config.json`, run self-checks)
- [X] T047 [P] [US4] Update `.github/workflows/pages.yml` per `contracts/pages-and-pack-contract.md` §2 (`actions/setup-node@v4` with `node-version-file: .nvmrc`, Corepack, SHA-keyed Composer cache, `--base-href`, `--composer-dist`)
- [X] T048 [US4] Assemble `_site/` with pinned Composer (`tools/assemble-pages.ps1 -Output _site -BuildComposer`) and run `GitHubPagesStaticSiteE2eTests` (`Layer=PagesStaticSite`) to confirm `T043` passes
- [X] T049 [US4] Verification gate (User Story 4): `tools/verify.ps1 -Wasm` (or `bash tools/verify.sh --wasm`) and `Layer=PagesStaticSite` pass with zero warnings
- [X] T050 [US4] Review gate (User Story 4): fresh-context read-only review (`code-reviewer` running `code-review-and-quality` plus `cupid-reviewer`) of the US4 diff against `T043`–`T048`, `spec.md` US4, `contracts/composer-dev-and-host-contract.md`, `contracts/pages-and-pack-contract.md`, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run `T049`
- [X] T051 [US4] Auto-commit (User Story 4): verify `git status --short` has no unrelated changes, stage only US4 files by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: User Stories 1–4 are independently functional, verified, reviewed, and committed

---

## Phase 7: User Story 5 - Five-Minute Adopter Front Door and Compile-Checked Quickstarts (Priority: P5)

**Goal**: Rewrite the top of `README.md`, create `docs/getting-started.md`, fix `site/index.html` install commands with auto-stamped `{{VERSION}}`, and back both ~15-line Hello World snippets with compiling tests asserting exact fenced-block parity.

**Independent Test**: Verify `QuickstartSnippetTests` in both `A2Ui.Blazor.Tests` and `A2Ui.Avalonia.Tests` pass against `README.md` and `docs/getting-started.md`, confirm `StaticHtmlPages_EnforceStrictMetaCspWithoutInlineScriptsOrStyles` passes on `site/index.html`, and confirm `GitHubPagesStaticSiteE2eTests` verifies the stamped version, single-renderer local-feed commands, and `/playground/` + `/composer/` links.

### Tests for User Story 5 (MANDATORY - write first) ⚠️

- [X] T052 [P] [US5] Write failing Tier 0 compile-checked quickstart and doc-parity tests in `tests/A2Ui.Blazor.Tests/QuickstartSnippetTests.cs` and `tests/A2Ui.Avalonia.Tests/QuickstartSnippetTests.cs` compiling the ~15-line Blazor and Avalonia Hello World snippets and asserting exact fenced-block parity against `README.md` and `docs/getting-started.md`

### Implementation for User Story 5

- [X] T053 [P] [US5] Rewrite the top of `README.md` and create `docs/getting-started.md` with the 4-row `AdopterPackageMatrixRow` (`data-model.md`) table (noting `Blazejewicz.A2Ui.Core` is transitive and consumers only need `.NET 10` SDK while repo builds use `.NET 11.0.101`), compile-checked ~15-line Blazor and Avalonia Hello World snippets matching `T052`, and a 30-second repository map
- [X] T054 [P] [US5] Update `site/index.html` (and `site/css/site.css` if needed, preserving exact `<meta>` CSP and zero `<script>`/`<style>`/`style=`) to replace broken combined install commands with separate single-renderer local-feed commands using the `{{VERSION}}` token from `T046` and add links to `docs/getting-started.md` and `docs/custom-catalogs.md`
- [X] T055 [US5] Run `A2Ui.Blazor.Tests`, `A2Ui.Avalonia.Tests`, `A2Ui.Core.Tests` (`StaticHtmlPages_EnforceStrictMetaCspWithoutInlineScriptsOrStyles`), and `GitHubPagesStaticSiteE2eTests` to confirm `T052`–`T054` pass
- [X] T056 [US5] Verification gate (User Story 5): `tools/verify.ps1 -Wasm` (or `bash tools/verify.sh --wasm`) and `Layer=PagesStaticSite` pass with zero warnings
- [X] T057 [US5] Review gate (User Story 5): fresh-context read-only review (`code-reviewer` running `code-review-and-quality` plus `cupid-reviewer`) of the US5 diff against `T052`–`T055`, `spec.md` US5, `data-model.md`, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run `T056`
- [X] T058 [US5] Auto-commit (User Story 5): verify `git status --short` has no unrelated changes, stage only US5 files by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: All 5 user stories are independently functional, verified, reviewed, and committed

---

## Phase 8: Polish & Cross-Cutting Concerns

**Purpose**: Final documentation sync, full end-to-end validation across all tiers, and final review

- [X] T059 [P] Update `docs/composer-dx.md` and `CHANGELOG.md` (`Unreleased`) to document `tools/composer-dev.mjs`, `tools/pack.ps1`, static `/playground/`, same-origin `/composer/`, and native gzip WASM loading
- [X] T060 Run all validation scenarios in `specs/007-dx-inner-loop-composer-and-pages/quickstart.md` including `node tools/verify-real-composer.mjs` against the cached `.composer-src/` and published WASM Composer hosts
- [X] T061 Verification gate (Polish): `tools/verify.ps1 -E2E -Wasm` (or `bash tools/verify.sh --e2e --wasm`) and `Layer=PagesStaticSite` pass with zero warnings and zero edits to read-only upstream files (`specification/`, `catalogs/basic/v1/`, `conformance/`)
- [X] T062 Review gate (Polish): fresh-context read-only review (`code-reviewer` running `code-review-and-quality` plus `cupid-reviewer`) of the Phase 8 diff against `T059`–`T061` and `.specify/memory/constitution.md`; fix blocking findings and re-run `T061`
- [X] T063 Auto-commit (Polish): verify `git status --short` has no unrelated changes, stage only Phase 8 files by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: No dependencies — starts immediately
- **Foundational (Phase 2)**: Depends on Phase 1 completion — BLOCKS all user stories
- **User Story 1 (Phase 3, P1)**: Depends on Phase 2 completion (MVP)
- **User Story 2 (Phase 4, P2)**: Depends on Phase 2 completion (and benefits from US1 relaxed `Debug` inner loop)
- **User Story 3 (Phase 5, P3)**: Depends on Phase 1 (split `A2Ui.CustomCatalog.Sample.*`) and US1 (`launchSettings.json` ports `5121`/`5122`)
- **User Story 4 (Phase 6, P4)**: Depends on US2 (`/playground/` + `--export-examples`) and US3 (host changes in Composer hosts)
- **User Story 5 (Phase 7, P5)**: Depends on US4 (`{{VERSION}}` stamping and `/playground/` + `/composer/` routes)
- **Polish (Phase 8)**: Depends on Phases 3–7 completion

### Within Each User Story

- Tests MUST be written and FAIL before implementation
- Shared library / host updates before E2E validation
- Verification gate → Review gate → Auto-commit before moving to the next phase

### Parallel Opportunities

- **Phase 2**: `T006`, `T007`, `T008`, `T009` touch disjoint files in `samples/A2Ui.Gallery.Shared/`
- **Phase 3 (US1)**: `T015`, `T016`, `T017`, `T018` touch disjoint `.csproj`, `AGENTS.md`, `launchSettings.json`, and `tools/pack.*` files
- **Phase 4 (US2)**: `T025` (contract test loader) and `T029` (Avalonia Gallery) can run in parallel with `T026`–`T028` (Blazor Gallery + `/playground/`)
- **Phase 5 (US3)**: `T036` (Blazor Composer Host) and `T037` (Avalonia Composer Host) run in parallel alongside `T038` (`tools/composer-dev.mjs`)
- **Phase 6 (US4)**: `T044` (Blazor boot loader), `T045` (Avalonia boot loader), `T046` (`assemble-pages.*`), and `T047` (`pages.yml`) all touch disjoint files
- **Phase 7 (US5)**: `T052`, `T053`, `T054` touch disjoint test, doc, and landing-page files

---

## Implementation Strategy

### MVP First (Setup + Foundational + User Story 1)

1. Complete Phase 1–2 (`T001`–`T013`): clean split sample + shared Gallery library (verify, review, commit)
2. Complete Phase 3 (`T014`–`T023`): frictionless `Debug` `dotnet watch`, `launchSettings.json`, `tools/pack.ps1` + fixed `tools/pack.sh` (verify, review, commit)
3. **STOP and VALIDATE**: Confirm `US1` independently delivers immediate daily inner-loop value

### Incremental Delivery

1. Phase 1–2 → Shared foundation commit
2. Phase 3 (US1, P1) → Inner loop & local packing MVP
3. Phase 4 (US2, P2) → Symmetric Galleries, telemetry & `/playground/`
4. Phase 5 (US3, P3) → One-command local real Composer & `?catalog=sample`
5. Phase 6 (US4, P4) → Same-origin static GitHub Pages Composer & native gzip loader
6. Phase 7 (US5, P5) → 5-minute adopter front door & compile-checked quickstarts
7. Phase 8 (Polish) → Docs sync, `quickstart.md` + `verify-real-composer.mjs`, final gate

---

## Notes

- Max 3 parallel subagents per wave, each with disjoint file ownership.
- `[P]` tasks = different files, no dependencies.
- `[Story]` label maps each task to its user story for traceability.
- Search `src/` before adding new helpers, constants, or validation checks; reuse existing types/members.
- Do NOT write SpecKit planning IDs or file names (`FR-nnn`, `SC-nnn`, `US<n>`, `T001`, `research.md`, `plan.md`, `tasks.md`) in C#, Razor, or JS comments.
- One auto-commit per completed standalone vertical slice, staged by explicit path; never push, never use `--no-verify`.
- Do NOT modify read-only upstream files under `specification/`, `catalogs/basic/v1/`, or `conformance/`.
- Keep `lock-step:a2ui` at `0.6.0` and `A2Ui.Composer*` at `0.2.0-preview.1` (zero public API changes in `src/`).

---

## Phase 9: Convergence

**Purpose**: Close remaining low-severity gaps identified by `/speckit-converge` against `spec.md`, `plan.md`, `tasks.md`, and `.specify/memory/constitution.md`

- [X] T064 Review and remove the unused optional `string? baseUrl = null` parameter on `GalleryPayloadCodec.BuildPlaygroundUrl` in `samples/A2Ui.Gallery.Shared/Payloads/GalleryPayloadCodec.cs` (or wire `samples/A2Ui.Blazor.Gallery.Client/Components/GalleryWorkspace.razor` `CopyShareLinkAsync` through it) per Constitution V (unrequested)
- [X] T065 Update the lower sections of `README.md` (`### Live GitHub Pages showcase` to link same-origin `/composer/` and `/playground/`, the Solution structure table to list `A2Ui.Gallery.Shared` and split `A2Ui.CustomCatalog.Sample*`, and the Build/pack snippet to include `tools/pack.ps1`) per US4/AC1, FR-014 (partial)

---

## Phase 10: Convergence

**Purpose**: Close remaining gaps identified by `/speckit-converge` against `spec.md`, `plan.md`, `tasks.md`, and `.specify/memory/constitution.md`

- [X] T066 Fix `ToggleCustomCatalog` in `samples/A2Ui.Blazor.Gallery.Client/Components/GalleryWorkspace.razor` so toggling Custom Catalog Off after Kitchen Sink (or when `_activeExample` is `null`) restores Kitchen Sink or falls back to the first example instead of leaving the Custom Catalog surface rendered, and add a regression test in `tests/A2Ui.Blazor.Tests/GalleryWorkspaceTests.cs` per US2/AC2, FR-005 (partial)
- [X] T067 Remove the unused `Updated` event and its three `this.Updated?.Invoke()` calls from `samples/A2Ui.Gallery.Shared/Telemetry/GalleryTelemetryCollector.cs` per Constitution V (unrequested)
