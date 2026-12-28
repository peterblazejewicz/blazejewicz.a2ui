# Feature Specification: Core Component Codec Consolidation and Schema Guards

**Feature Branch**: `feat/milestone-006`

**Created**: 2026-12-28

**Status**: Draft

**Protocol Versions**: v0.9 / v0.9.1 / v1.0

**Affected Scope**: Core / Avalonia / Blazor / Composer / Tests

**Upstream References**: `catalogs/basic/v1/catalog.json`, `specification/v0_9/`, `specification/v0_9_1/`, `specification/v1_0/`, `conformance/core/` (read-only upstream authorities; no edits)

**Input**: User description: "/speckit-specify using docs/ideas/post-0.6-dx-roadmap.md document start Milestone 6 implemenation. Keep our way of working (up to 3 subagents working on the tasks), use reviews, skills and tools available. The branch: feat/milestone-006"

Seed input from `docs/ideas/post-0.6-dx-roadmap.md` (Milestone 6): "Refactor `src/A2Ui.Core/` component serialization, binding validation, and child traversal from 8 dispatch/registration sites into NativeAOT-safe collocated `ComponentCodec` descriptors (`FrozenDictionary<string, ComponentCodec>`) plus virtual `EnumerateDynamicValues()` and `EnumerateAdditionalChildIds()` hooks on `A2UiComponent`; fix the missing `TableComponent.Rows` check in `RpcHandler.ValidateComponentBindings` and stale `Video.description` / `ChoicePicker` properties in `GetConsumedProperties`; remove hardcoded `18`-component counts across test suites in favor of reading `catalogs/basic/v1/catalog.json`; and add Tier 0 completeness guards (per test project dependency boundary) covering Core, Avalonia, Blazor, and Composer default registrations."

## Clarifications

### Session 2026-12-28

- Q: Should adding a new Basic Catalog `v1` component continue requiring a per-subtype AOT JSON serializer-context entry alongside the component file and central descriptor registration? → A: Keep per-subtype AOT serializer-context entries and the `FR-008` serializer-context completeness guard, amending `SC-001` to count 1 component definition file + 1 central descriptor registration entry + 1 serializer-context attribute (down from 8 sites).
- Q: How should component-specific `v1.0` protocol validation rules (such as `Text` variants, `Tabs` non-empty items, `Slider` integer steps, `Icon` SVG paths, and `TextField` required value) be handled relative to the core touchpoint target? → A: Keep targeted component-specific `v1.0` wire checks localized in `V10VersionAdapter` and clarify in `SC-001` that the 3-entry baseline (component file + descriptor entry + serialization metadata entry) applies to components without custom `v1.0` wire validation rules.
- Q: Should Milestone 6 remove only the 4 originally cited stale consumed-property entries (`Video.description`, `ChoicePicker.choices`/`selectedId`/`multiSelect`) or all 10 unparsed stale entries in `GetConsumedProperties` (adding `List.justify`, `Tabs.activeTab`, `Modal.isOpen`, `TextField.action`, `TextField.description`, and `DateTimeInput.variant`)? → A: Expand `FR-003` and `SC-002` to remove all 10 unparsed stale entries so each consolidated component descriptor declares only properties actually read by its reader.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Collocated Component Serialization Descriptors and Stale-Property Bug Fix (Priority: P1)

A library maintainer aligning the core protocol library with an upstream Basic Catalog `v1` update needs to add or modify a component without hunting across separate read, write, and consumed-property dispatch tables. Today, those three parallel tables drift independently, causing real bugs: 10 stale consumed-property entries across 7 components (`Video.description`, `ChoicePicker.choices`/`selectedId`/`multiSelect`, `List.justify`, `Tabs.activeTab`, `Modal.isOpen`, `TextField.action`, `TextField.description`, and `DateTimeInput.variant`) silently swallow properties never parsed by the reader. Consolidating each known component type's wire name, consumed property names, reader logic, and writer logic into a single collocated descriptor registered in one central lookup table eliminates that 3-way drift with zero reflection so full ahead-of-time compilation and trimming remain intact.

**Why this priority**: Centralizing component serialization and consumption into one descriptor removes the highest-frequency maintenance friction and fixes an active silent data-loss bug in component parsing.

**Independent Test**: Run core serialization round-trip tests across `v0.9`, `v0.9.1`, and `v1.0` plus targeted tests verifying that all 10 unparsed stale properties (`Video.description`, `ChoicePicker.choices`/`selectedId`/`multiSelect`, `List.justify`, `Tabs.activeTab`, `Modal.isOpen`, `TextField.action`, `TextField.description`, and `DateTimeInput.variant`) are preserved in extension data (subject to `v1.0` identifier/reserved-key validation) and unknown/custom component types continue falling back to the generic component representation.

**Acceptance Scenarios**:

1. **Given** a known Basic Catalog `v1` component type or the `Table` extension component, **When** it is serialized and deserialized through the core component converter across `v0.9`, `v0.9.1`, and `v1.0`, **Then** its wire representation, mixin-key rules (`@catalogId`/`@accessibility`/`@metadata`/`@checks` vs. bare `v0.9` equivalents), UAX 31 extension-key validation, and round-tripped fields match existing protocol behavior identically via a single collocated descriptor entry registered in one central lookup table.
2. **Given** any component payload carrying one of the 10 unparsed stale properties (`Video.description`, `ChoicePicker.choices`/`selectedId`/`multiSelect`, `List.justify`, `Tabs.activeTab`, `Modal.isOpen`, `TextField.action`, `TextField.description`, or `DateTimeInput.variant`), **When** deserialized by the core library, **Then** those properties are no longer silently discarded by consumed-property filtering and instead flow through normal extension-property handling (including `v1.0` reserved-key and UAX 31 checks).
3. **Given** an unregistered or custom `@catalogId` component payload, **When** deserialized by the core library, **Then** it continues deserializing cleanly into the generic fallback component without raising descriptor lookup errors or requiring runtime reflection.
4. **Given** a full trimmed and ahead-of-time-compatible Release build and WebAssembly publish, **When** component descriptors are compiled and exercised, **Then** zero reflection-based serialization fallbacks are used and zero IL/trimming warnings are emitted.

---

### User Story 2 - Polymorphic Binding Inspection and Child-Reference Traversal with Table Rows Fix (Priority: P2)

A protocol maintainer validating dynamic bindings, discovering surface roots, and checking composition constraints needs every known component type to participate automatically without maintaining separate centralized type-dispatch switches. Moving dynamic-value enumeration and non-standard child-reference discovery onto overridable hooks on the base component model removes parallel switches in RPC binding validation, surface root discovery, and composition validation. It also closes the live drift bug where `Table` component `rows` bindings were skipped during RPC binding validation, allowing forbidden agent-only function calls inside table row bindings to pass undetected.

**Why this priority**: Parallel switches for binding inspection and child discovery silently skip newly added components—as already happened with `Table` `rows`—turning routine component additions into security and correctness gaps.

**Independent Test**: Run a regression test that places an agent-only function call inside a `Table` component's `rows` binding and confirms RPC binding validation rejects it (failing without the fix), plus tests verifying surface root discovery and composition validation (including exact JSON Pointer error paths) for `Modal` (`trigger`, `content`) and `Tabs` (tab `child`) through the shared base-model hooks.

**Acceptance Scenarios**:

1. **Given** a `Table` component whose `rows` dynamic value references a function restricted to agent callers only, **When** RPC binding validation inspects the component, **Then** validation rejects it with the standard message-validation error (failing before this fix).
2. **Given** any known component carrying dynamic values—including button action function calls, event user messages and context entries, choice option labels, tab titles, table rows, validation check conditions, generic component properties, and extension data—**When** RPC binding validation runs, **Then** it inspects every yielded dynamic value via the base component model hook rather than a centralized component-type switch.
3. **Given** components with non-standard child references (`Modal` `trigger` and `content`, `Tabs` per-tab `child` entries) alongside standard `child`/`children` links, **When** surface root discovery and composition validation run, **Then** both consume the same polymorphic additional-child-reference hook and preserve identical root identification and exact JSON Pointer error paths (such as `/components/{index}/trigger`, `/components/{index}/content`, and `/components/{index}/tabs/{tabIndex}/child`).

---

### User Story 3 - Schema-Driven Basic Catalog Expectations Across Test Suites (Priority: P3)

A contributor syncing an upstream Basic Catalog `v1` component addition or removal needs automated tests to derive the expected Basic Catalog component set from the single read-only schema authority (`catalogs/basic/v1/catalog.json`) rather than failing on scattered hardcoded `18` literals. Updating all five affected test files—`CatalogRegistryTests`, `BasicCatalogComposerDataTests`, `AvaloniaWasmComposerHostE2eTests`, `BlazorWasmComposerHostE2eTests`, and `GitHubPagesStaticSiteE2eTests`—keeps catalog counts automatically synchronized with the upstream schema.

**Why this priority**: Hardcoded counts create noisy, brittle updates across unit, Composer, and WASM E2E suites whenever upstream evolves the Basic Catalog.

**Independent Test**: Search `tests/` for hardcoded `18` Basic Catalog component-count assertions to confirm zero remain, and run all five updated test suites across Tier 0/1 and Tier 3 WASM E2E to confirm they pass using expectations loaded dynamically from `catalogs/basic/v1/catalog.json`.

**Acceptance Scenarios**:

1. **Given** the five test suites that previously hardcoded the Basic Catalog component count (`CatalogRegistryTests`, `BasicCatalogComposerDataTests`, `AvaloniaWasmComposerHostE2eTests`, `BlazorWasmComposerHostE2eTests`, and `GitHubPagesStaticSiteE2eTests`), **When** executed against the repository, **Then** each derives the expected Basic Catalog `v1` component count and/or component-name set dynamically from `catalogs/basic/v1/catalog.json`.
2. **Given** the read-only `catalogs/basic/v1/catalog.json` schema containing 18 Basic Catalog `v1` components at baseline, **When** all test files under `tests/` are inspected, **Then** zero assertions hardcode the literal `18` for Basic Catalog component counts (unrelated numeric literals such as layout padding remain untouched).

---

### User Story 4 - Multi-Layer Completeness Guards Respecting Project Boundaries (Priority: P4)

A maintainer wants automated, deterministic, browser-free guarantees that no future component addition can silently omit serialization registration, AOT serializer metadata, binding validation, or default renderer/Composer coverage. Because library layers have strict dependency boundaries, completeness guards live in each corresponding test project: core tests validate core component descriptors, AOT serialization metadata, binding-validation coverage, and Basic Catalog `v1` schema coverage; desktop renderer tests validate default desktop catalog coverage; web renderer tests validate default web catalog coverage; and Composer tests validate default Basic Catalog component-usage coverage.

**Why this priority**: Completeness guards turn the reduced touchpoint design into a permanent safeguard, ensuring drift bugs like missing `Table` `rows` validation or forgotten renderer registrations fail immediately at Tier 0.

**Independent Test**: Run browser-free Tier 0/1 tests across core, Avalonia, Blazor, and Composer test projects to confirm every completeness guard passes, and verify existing protocol conformance suites (30/30), architecture invariants, Tier 2 Blazor E2E, and Tier 3 WASM E2E remain green with zero warnings.

**Acceptance Scenarios**:

1. **Given** the concrete non-generic component subtypes defined in the core library and the components declared in `catalogs/basic/v1/catalog.json`, **When** core completeness invariant tests execute, **Then** they assert that every concrete non-generic component subtype has a registered serialization descriptor, an entry in the AOT JSON serializer context, and binding-validation coverage, and that every component in `catalogs/basic/v1/catalog.json` has a corresponding concrete component model in the core library.
2. **Given** the default Basic Catalog component registrations in the desktop (Avalonia) and web (Blazor) renderers and the default Basic Catalog component usages in Composer integration, **When** their respective Tier 0 test suites (`A2Ui.Avalonia.Tests`, `A2Ui.Blazor.Tests`, and `A2Ui.Composer.Tests`) execute, **Then** each asserts that every component declared in `catalogs/basic/v1/catalog.json` is registered or covered, respecting project dependency boundaries with zero new cross-project coupling.
3. **Given** the complete Milestone 6 changeset, **When** formatting, Release builds, Tier 0/1 tests (including all 30/30 upstream core conformance suites and architecture invariants), Tier 2 Blazor E2E, and `A2Ui.Wasm.slnx` trimmed publishes + Tier 3 WASM E2E run, **Then** all checks pass with zero warnings, zero regressions, and zero edits to read-only upstream files.

---

### Edge Cases

- **Unknown and custom `@catalogId` components**: Unregistered component names and custom-catalog components continue deserializing into the generic fallback component without throwing descriptor errors or skipping extension-property inspection.
- **Unparsed stale properties across 7 components**: Once all 10 stale consumed-property entries (`Video.description`, `ChoicePicker.choices`/`selectedId`/`multiSelect`, `List.justify`, `Tabs.activeTab`, `Modal.isOpen`, `TextField.action`, `TextField.description`, and `DateTimeInput.variant`) are removed from consumed-property lists, deserialization preserves those properties as extension data rather than silently dropping them, while `v1.0` reserved-key (`@` / `a2ui_`) and UAX 31 identifier rules still apply to extension keys (and existing `V10VersionAdapter` message validation continues rejecting non-empty extension data on concrete non-generic components in `v1.0`).
- **Project extension components (`Table`) vs. Basic Catalog `v1` count**: `Table` is a concrete non-generic component subtype in the core library that is not declared in `catalogs/basic/v1/catalog.json`. Core completeness guards include `Table` for descriptor, AOT serializer context, and binding-validation coverage, while Basic Catalog `v1` schema-derived counts (18 at baseline) stay strictly scoped to `catalogs/basic/v1/catalog.json`.
- **Non-standard child references and error pointers**: Components with extra child links (`Modal` `trigger`/`content`, `Tabs` per-tab `child`) must surface exact JSON Pointer paths in composition validation diagnostics alongside their child IDs for surface root discovery.
- **Nested dynamic values during RPC binding validation**: Dynamic values nested inside button action events (user message and context dictionary), choice option labels, tab titles, table rows, validation check conditions, accessibility attributes (label, description, hidden), generic properties, and extension data must all be inspected so agent-only function calls cannot slip through any nesting path.
- **AOT and WebAssembly trimming safety**: Zero runtime reflection is permitted in component serialization descriptors or lookup tables; all 8 library packages retain `<IsAotCompatible>true</IsAotCompatible>` and `<SupportedPlatform Include="browser" />` with zero IL/trimming warnings under `PublishTrimmed=true` and `TrimMode=full`.
- **Read-only upstream files and version hold**: Upstream files under `specification/`, `catalogs/basic/v1/`, and `conformance/` remain untouched. Package train versions (`0.6.0` for the 5 `lock-step:a2ui` packages and `0.2.0-preview.1` for the 3 preview Composer packages) remain unchanged in Milestone 6; the `0.7.0` release bump is held until Milestone 8 completes.
- **Explicitly out of scope**: Roslyn incremental source generators (`netstandard2.0` project), local/Gallery/Composer/Pages DX changes (Milestone 7), Avalonia token parity and visual-diff work (Milestone 8), and version bump to `0.7.0`.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The core protocol library MUST consolidate component reading, writing, and consumed-property tracking into one collocated serialization descriptor per known component type registered in a single central lookup table, eliminating the three parallel switch tables, with zero runtime reflection and full AOT/trimming compatibility.
- **FR-002**: Component serialization and deserialization through the consolidated descriptors MUST remain wire-identical across `v0.9`, `v0.9.1`, and `v1.0` for all 18 Basic Catalog `v1` components, `Table`, and unknown/custom components, preserving mixin-key enforcement, UAX 31 validation, reserved-key rejection, and generic fallback behavior.
- **FR-003**: The core protocol library MUST remove all 10 unparsed stale consumed-property entries (`Video.description`, `ChoicePicker.choices`, `ChoicePicker.selectedId`, `ChoicePicker.multiSelect`, `List.justify`, `Tabs.activeTab`, `Modal.isOpen`, `TextField.action`, `TextField.description`, and `DateTimeInput.variant`) so each consolidated component descriptor declares only properties actually parsed by its reader and unparsed properties follow normal extension-property handling.
- **FR-004**: The base component model MUST expose a polymorphic dynamic-value enumeration hook used by RPC binding validation (replacing its centralized component-type switch) so all component-owned dynamic values, nested options/tabs/rows, action payloads, validation check conditions, accessibility attributes, generic properties, and extension data are inspected consistently.
- **FR-005**: RPC binding validation MUST validate `Table` component `rows` bindings (closing the live drift bug) and reject agent-only function calls inside `Table` `rows` with the standard message-validation error, verified by a regression test that fails without the fix.
- **FR-006**: The base component model MUST expose a polymorphic additional-child-reference enumeration hook (yielding each child ID and its relative JSON Pointer segment) consumed by both surface root discovery and composition validation, eliminating duplicate type switches for component-specific child links (`Modal` `trigger`/`content`, `Tabs` per-tab `child`).
- **FR-007**: All five test suites that hardcode the Basic Catalog component count (`CatalogRegistryTests`, `BasicCatalogComposerDataTests`, `AvaloniaWasmComposerHostE2eTests`, `BlazorWasmComposerHostE2eTests`, and `GitHubPagesStaticSiteE2eTests`) MUST derive expected Basic Catalog `v1` component counts and/or names dynamically from read-only `catalogs/basic/v1/catalog.json`, leaving zero hardcoded `18`-component count assertions in `tests/`.
- **FR-008**: Browser-free, deterministic Tier 0 completeness invariant tests MUST be added along project dependency boundaries: core tests verify every concrete non-generic known component subtype is registered in the descriptor lookup table, included in AOT JSON serializer metadata, and covered by binding validation, and that every component in `catalogs/basic/v1/catalog.json` is modeled in the core library; `A2Ui.Avalonia.Tests`, `A2Ui.Blazor.Tests`, and `A2Ui.Composer.Tests` each verify their respective default catalog registrations or Basic Catalog component usages cover every component declared in `catalogs/basic/v1/catalog.json`.
- **FR-009**: The changeset MUST preserve all constitution and engineering invariants: zero edits to read-only upstream files under `specification/`, `catalogs/basic/v1/`, or `conformance/`; `<IsAotCompatible>true</IsAotCompatible>` and `<SupportedPlatform Include="browser" />` on all 8 library packages; zero `#if BROWSER` divergence in shared rendering; renderer isolation from `AgUi.Protocol`; strict Blazor CSP (zero `MarkupString`, zero inline `style="..."`); zero SpecKit planning IDs in source comments; and unchanged package train versions (`0.6.0` on `lock-step:a2ui`, `0.2.0-preview.1` on preview Composer packages).
- **FR-010**: Milestone 6 MUST keep Roslyn incremental source generators, Gallery/Composer/Pages DX changes (Milestone 7), and Avalonia theming/visual-diff work (Milestone 8) out of scope, and MUST keep all 30/30 upstream core conformance suites, Tier 0/1 tests, Tier 2 Blazor E2E, and `A2Ui.Wasm.slnx` trimmed publishes + Tier 3 WASM E2E passing with zero warnings.

### Key Entities

- **Component Serialization Descriptor**: Collocated contract pairing a known component's wire type name, consumed property names, reader logic, and writer logic in a single central registration entry.
- **Base Component Model**: Polymorphic base representation exposing common component fields plus overridable hooks for enumerating dynamic values and additional child references (with relative JSON Pointer segments).
- **Basic Catalog Schema Authority**: Read-only upstream catalog definition (`catalogs/basic/v1/catalog.json`) serving as the single dynamic source of truth for expected Basic Catalog `v1` component names and counts across tests.
- **Completeness Invariant Guard**: Automated boundary-scoped check asserting parity between concrete component models, serialization descriptors, AOT serialization metadata, default renderer catalogs, and default Composer usages against the schema authority.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Adding a new Basic Catalog `v1` component without custom `v1.0`-only wire validation rules to the core protocol library requires creating or updating at most 1 component definition file, 1 central descriptor registration entry, and 1 ahead-of-time serialization metadata registration entry (down from 8 scattered dispatch and registration sites), with 0 reflection-based serialization fallbacks and 0 trimming or ahead-of-time compilation warnings.
- **SC-002**: Both known core drift defects are closed and guarded against regression: invalid agent-only function bindings inside `Table` row data are rejected 100% of the time (verified by a test that fails without the fix), and 0 unparsed stale properties across all known component descriptors remain silently swallowed by consumed-property filtering (covering all 10 previously unparsed entries).
- **SC-003**: 0 test suites hardcode the Basic Catalog component count (`18`); 100% of catalog-count and component-coverage assertions derive their expected component list dynamically from the read-only Basic Catalog schema file.
- **SC-004**: Automated browser-free completeness guards execute across all four package layers (core protocol, desktop renderer, web renderer, and Composer integration) and fail immediately if any concrete known component type or Basic Catalog schema component lacks serialization registration, AOT serialization metadata, binding validation, or default renderer/Composer coverage—preserving full cross-renderer parity between desktop and web renderers.
- **SC-005**: 100% of existing protocol round-trip tests, composition and root-discovery checks, all 30 upstream core conformance suites, architecture invariant checks, and cross-renderer desktop, web, and WebAssembly end-to-end verification suites pass with 0 regressions, 0 warnings, and 0 edits to read-only upstream reference files.

## Assumptions

- **Version hold (reasonable default)**: Package train versions remain at `0.6.0` (`lock-step:a2ui`) and `0.2.0-preview.1` (preview Composer packages) during Milestone 6; the `0.7.0` release bump is held until Milestone 8 completes (unless a standalone `0.6.1` bugfix release is requested separately).
- **Targeted `v1.0` adapter validation stays in place (confirmed)**: Component-specific `v1.0` wire rules in `V10VersionAdapter` remain localized rather than introducing speculative cross-version validation abstractions, keeping the refactor minimal and focused on serialization, binding validation, and child traversal.
- **Extension component boundary (reasonable default)**: `Table` remains a project extension component (not part of `catalogs/basic/v1/catalog.json`), so Basic Catalog `v1` schema-derived counts stay at 18 at baseline while core subtype guards still cover `Table`.
- **No Roslyn source generator (reasonable default)**: Collocated zero-reflection descriptors and virtual base-model hooks satisfy the touchpoint reduction and AOT goals inside `src/A2Ui.Core/` without introducing a `netstandard2.0` source-generator project.
- **Protocol compatibility assumption (removing stale consumed properties)**: It is assumed that no existing protocol fixture or conformance suite expects any of the 10 removed stale entries (`Video.description`, `ChoicePicker.choices`/`selectedId`/`multiSelect`, `List.justify`, `Tabs.activeTab`, `Modal.isOpen`, `TextField.action`, `TextField.description`, `DateTimeInput.variant`) to be silently discarded rather than preserved in extension data. *Verification*: running the full core unit test suite and all 30 upstream core conformance suites in `tests/A2Ui.Core.Tests/`.
- **AOT and trimming assumption (zero-reflection component descriptors)**: It is assumed that collocated component descriptors and polymorphic base-model hooks operate with zero runtime reflection and produce zero IL/trimming warnings under full NativeAOT and WebAssembly trimming. *Verification*: Release build of `A2Ui.slnx` (`TreatWarningsAsErrors=true`) and trimmed Release publish + Tier 3 E2E of `A2Ui.Wasm.slnx` via `tools/verify.ps1 -E2E -Wasm`.
- **Cross-renderer parity assumption (schema-derived expectations and completeness guards)**: It is assumed that desktop (Avalonia), web (Blazor), and Composer integration layers already register all 18 components declared in `catalogs/basic/v1/catalog.json` and that deriving expectations dynamically from the schema file introduces zero flakiness across Tier 0/1 and Tier 3 WASM E2E runs. *Verification*: running `tools/verify.ps1 -E2E -Wasm` including `A2Ui.Avalonia.Tests`, `A2Ui.Blazor.Tests`, `A2Ui.Composer.Tests`, and `A2Ui.Wasm.E2E.Tests`.
