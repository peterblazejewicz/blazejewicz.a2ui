# Feature Specification: Documentation Onboarding Fixes and Playground Polish

**Feature Branch**: `011-docs-onboarding-fixes`

**Created**: 2026-12-30

**Status**: Draft

**Protocol Versions**: v0.9 / v0.9.1 / v1.0 (documentation, quick-start fixtures, and Playground behavior; no wire-protocol changes)

**Affected Scope**: Docs (`README.md`, `CONTRIBUTING.md`, `CHANGELOG.md`, `TELEMETRY.md`, `AGENTS.md`, `src/PackageReadme.md`, `docs/getting-started.md`, `docs/architecture.md`, `docs/custom-catalogs.md`, `docs/theming.md`, `docs/visual-qa.md`) / Static Showcase (`site/index.html`) / Tooling (`tools/pack.ps1`, `tools/pack.sh`) / Samples (`A2Ui.Gallery.Shared`, `A2Ui.Blazor.Gallery.Client`) / Tests (`A2Ui.Core.Tests`, `A2Ui.Avalonia.Tests`, `A2Ui.Blazor.Tests`, `A2Ui.Wasm.E2E.Tests`)

**Upstream References**: Read-only references to `specification/v0_9_1/`, `specification/v1_0/`, `catalogs/basic/v1/`, and `conformance/` (no upstream files modified)

**Input**: User description: "Analyze and act on the documentation review brief at `docs/ideas/docs-onboarding-review-brief.md` after fact-checking it against the repository. Confirmed decisions: keep 'independent .NET implementation' wording for the relationship to the upstream A2UI project; skip adding `SECURITY.md` in this feature; include the Playground `#payload=` fix, standalone Playground heading alignment, and a richer v1.0 default Playground example in this feature; document the Avalonia-vs-Blazor button-width difference in `docs/theming.md` (parity fix tracked separately) and apply plain-language summaries (breaking changes first) to the `0.8.0` and future `CHANGELOG.md` entries only."

## Clarifications

### Session 2026-12-30

- Q: Which v1.0 Basic Catalog example should load by default when the Playground opens without a shared payload link? → A: `login-form.json` (JSON `"name"`: `Login Form with Validation`; gallery heading `"Login Form"` via existing filename-derived loader; rendered card heading `"Welcome back"`).
- Q: Should `Login Form with Validation` be the default screen for both the standalone web Playground and the hosted multi-mode Blazor Gallery, or only for the standalone Playground? → A: Both the standalone web Playground and the hosted multi-mode Blazor Gallery (`/server`, `/wasm`, `/auto`).
- Q: Where should the one-line definitions of `surface`, `catalog`, and `data model` live? → A: Inline in `README.md` (3 concise lines, also echoed in `docs/architecture.md`).
- Q: Should the 140-line cap on `README.md` be enforced by an automated Tier 0 test, or kept as a review-only editorial guideline? → A: Enforce `<= 140` lines in the Tier 0 documentation hygiene test suite.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Working, Compile-Checked Quick Starts for Avalonia and Blazor (Priority: P1)

A first-time developer copies the desktop (Avalonia) or web (Blazor) quick-start example from the README, getting-started guide, or package README into a new app and expects it to build cleanly, render "Hello A2UI!", and keep working when revisiting the page.

**Why this priority**: The current desktop quick start fails to compile in three ways, and the web quick start crashes on the second visit to the page. Broken first-run samples undermine trust immediately and prevent new adopters from succeeding.

**Independent Test**: Compile and render the exact documented desktop window markup and code-behind in an automated desktop test, compile and render the exact documented web page through a render, dispose, and re-render cycle in an automated web test, and confirm all four snippet locations remain identical.

**Acceptance Scenarios**:

1. **Given** a developer creates a new desktop app meeting the documented prerequisites (Avalonia 12.2.2 minimum, host theme, and the dependency-injection package), **When** they paste the documented complete window markup and code-behind and replace the sample namespace with their own, **Then** the app builds with zero errors and zero unused-import warnings and displays "Hello A2UI!".
2. **Given** a reader follows the desktop onboarding section in `docs/getting-started.md`, **When** reviewing host wiring guidance, **Then** the obsolete anonymous data-context advice is removed and replaced with the working host-service propagation pattern.
3. **Given** a developer pastes the documented web quick-start page into a web app and navigates away and back within the same session, **When** the page initializes a second time, **Then** it renders the existing surface cleanly without throwing a duplicate-surface error.
4. **Given** the four snippet locations (`README.md`, `docs/getting-started.md`, `src/PackageReadme.md`, and the shared gallery code samples), **When** automated verification runs, **Then** both quick-start snippet pairs match verbatim across all four locations and match the compiled test fixtures.

---

### User Story 2 - Clear First-Time Onboarding Across README, Package README, and Landing Page (Priority: P1)

A first-time visitor opens the repository README, a package page README, or the public static landing page and immediately understands what the project does, how it relates to A2UI, how mature it is, where to try it live, and how to install and learn more—without wading through version jargon or internal project terminology.

**Why this priority**: Even with accurate reference docs, first-time readers could not tell why to choose the project, whether it is published to NuGet, or how mature it is after reading the README and landing page.

**Independent Test**: Review `README.md`, `src/PackageReadme.md`, and `site/index.html` against onboarding structure, line-count limit, live-version rules, NuGet README safety, Content Security Policy, required links, and image checks.

**Acceptance Scenarios**:

1. **Given** a visitor reads `README.md` from top to bottom, **When** scanning the opening, links, visuals, highlights, install table, and documentation list, **Then** the file is 140 lines or fewer, contains zero decorative emojis, and follows the reader-first order: plain-language purpose (explaining A2UI as an open protocol where agents send UI as data, not code, and this project as an independent .NET implementation), status (pre-1.0, breaking changes possible on minor versions, not yet published on nuget.org with a link to local-package setup), two demo links (Playground and Composer, with a one-line explanation of Composer), one light-theme side-by-side screenshot pair captioned as the same JSON rendered by both renderers, a brief "why this project" statement (one core, two native renderers with a matching look, without claiming exclusivity), benefit-first highlights with proof second, simplified install table (`Version` column without internal release-train labels, repeating not-yet-on-nuget.org status), inline one-line definitions of `surface`, `catalog`, and `data model` (also echoed in `docs/architecture.md`), and documentation links grouped under Use, Extend, and Contribute with the AI-agent guide link removed from root `README.md`.
2. **Given** the dark-theme screenshot pair is removed from `README.md`, **When** checking `docs/theming.md` and `site/index.html`, **Then** all four committed showcase PNG files remain in place and continue to display on both the theming guide and the static landing page.
3. **Given** a consumer reads the install table in `docs/getting-started.md` or `src/PackageReadme.md`, **When** checking column labels and maturity status, **Then** `docs/getting-started.md` uses a `Version` column with live build versions and no internal release-train label, while `src/PackageReadme.md` stays version-agnostic, free of internal release-train labels, and strictly compliant with NuGet CommonMark safety (no raw HTML, no Mermaid, no relative links, and trusted-host image URLs only).
4. **Given** a visitor opens `site/index.html`, **When** reading the lead and installation sections, **Then** the opening reuses the plain-language framing without internal hosting jargon ("trimmed", "same-origin", "Chrome Local Network Access prompts") or "Base URL" clutter, keeps the existing strict Content Security Policy, required showcase links (including Composer and Playground), at least four showcase images, and required static-site verification text, uses consistent Playground naming, removes `--source` from local-feed install commands, and accurately describes the quick-start snippets as compile-checked.

---

### User Story 3 - Reliable Playground Share Links, Consistent Naming, and Rich v1.0 Default Screen (Priority: P2)

A visitor opens the public web Playground either directly or via a shared `#payload=` URL and sees a consistently named, rich v1.0 screen—or their exact shared payload (or a clear error message if the shared payload is invalid).

**Why this priority**: Shared `#payload=` links currently fail on the static Playground because background example loading overwrites them, naming alternates between "Playground" and "A2UI Blazor Gallery", and the landing example shows only a minimal legacy text message instead of demonstrating interactive A2UI capabilities.

**Independent Test**: Load the standalone Playground with (a) a valid `#payload=` fragment while example loading completes after first render, (b) an invalid or oversized `#payload=` fragment under the same timing, and (c) no fragment—and load the hosted multi-mode Blazor Gallery (`/server`, `/wasm`, `/auto`) with no fragment—verifying preserved payload or error state, heading text, and the v1.0 default screen in automated tests.

**Acceptance Scenarios**:

1. **Given** a user opens the standalone Playground with a valid `#payload=` share link while the example catalog finishes loading asynchronously after the first render, **When** the catalog load completes, **Then** the shared custom payload remains active and rendered instead of being overwritten by the default example.
2. **Given** a user opens the standalone Playground with an invalid or oversized `#payload=` share link while the example catalog finishes loading asynchronously, **When** the catalog load completes, **Then** the visible payload error message remains displayed instead of being silently cleared.
3. **Given** a user visits the standalone Playground versus the hosted multi-mode gallery, **When** reading the main page heading, **Then** the standalone Playground displays `"A2UI Blazor Playground"` to match public links, while the hosted gallery routes retain `"A2UI Blazor Gallery"`.
4. **Given** a user opens the standalone Playground or the hosted multi-mode Blazor Gallery (`/server`, `/wasm`, `/auto`) with no `#payload=` fragment, **When** initial loading finishes, **Then** the default example is the v1.0 Basic Catalog `login-form.json` screen (gallery heading `"Login Form"` and rendered card heading `"Welcome back"`, keeping existing filename-derived title loading unchanged) rather than the minimal legacy `"Hello, Minimal Catalog!"` text screen, and static-site verification checks reflect the new default.

---

### User Story 4 - Complete, Reproducible Adopter Guides and Local Pack Instructions (Priority: P2)

An adopter integrating the libraries into their own app follows the getting-started, custom-catalog, architecture, theming, telemetry, and changelog guides—and the local packaging scripts—without hitting missing-source restore failures, dead event handlers, streaming race conditions, missing component samples, or ambiguous package dependencies.

**Why this priority**: Each of these gaps caused real friction or runtime failures for an adopter building an actual app: clean-cache installs failed, event samples could never fire, multi-turn streaming crashed, and single-renderer telemetry code did not compile.

**Independent Test**: Exercise each documented command and workflow against a clean cache or minimal host setup (local `nuget.config` install, interactive form action serialization, two-turn AG-UI streaming with flush, single-renderer OpenTelemetry snippet review, custom-catalog snippet match against the sample app, and light-page dark-mode opt-out).

**Acceptance Scenarios**:

1. **Given** an adopter builds packages locally and runs on a clean package cache, **When** following `docs/getting-started.md`, `site/index.html`, or the output printed by `tools/pack.ps1` and `tools/pack.sh`, **Then** instructions configure a `nuget.config` containing both `nuget.org` and the local feed directory and run `dotnet add package <id> --version <version>` without `--source`, resolving all transitive dependencies.
2. **Given** an adopter follows the event-handling sections in `docs/getting-started.md` for both web and desktop, **When** interacting with the documented surface, **Then** both sections show a complete v1.0 Basic Catalog interactive form (column, text field bound to `/name`, primary button emitting `submitted`, and label text) so both data-model change and user-action handlers can fire, demonstrate serializing the action back to an agent (guarding against a missing surface), and link to `catalogs/basic/v1/examples/`.
3. **Given** an adopter follows the AG-UI streaming section in `docs/getting-started.md` for a multi-turn conversation, **When** two sequential streams pass through a shared bridge, **Then** the guide starts the bridge once, flushes after each stream turn, disposes only at application shutdown, and documents the expected server-sent event tool-call format (`TOOL_CALL_START`, `TOOL_CALL_ARGS` with newline-delimited JSON A2UI messages inside `delta` noting JSON escaping, and `TOOL_CALL_END`).
4. **Given** an adopter reads `docs/custom-catalogs.md`, **When** implementing a custom component, **Then** the guide includes the working web component, the desktop catalog entry from the custom-catalog sample, and a complete `@catalogId` JSON payload.
5. **Given** an adopter reads `docs/architecture.md`, `docs/getting-started.md`, `docs/theming.md`, `TELEMETRY.md`, and `CHANGELOG.md`, **When** looking up system flow, theme behavior, telemetry wiring, or release impact, **Then**:
   - `docs/architecture.md` starts with three plain sentences describing the round-trip flow (agent message, surface state, rendered controls, user action back) above the diagram.
   - `docs/getting-started.md` explains how a light-themed web host page opts out of OS dark mode by setting `data-a2ui-theme="light"` on the root HTML element.
   - `docs/theming.md` documents the known cross-renderer button-width difference in stretched columns (full width in desktop versus content width in web, with the parity fix tracked separately).
   - `TELEMETRY.md` labels which lines belong to each package so single-renderer apps compile and names the OpenTelemetry hosting package prerequisite.
   - `CHANGELOG.md` opens the `0.8.0` entry with a 2–3 sentence plain-language summary (breaking changes first) and establishes that structure for future releases without altering earlier entries.

---

### User Story 5 - Clear Contributor Onboarding and Separation of Human vs. Agent Rules (Priority: P3)

A human contributor clones the repository for the first time and can set up prerequisites, understand which rules apply to humans versus AI agents, make and test a first change, find where each component lives, and interpret verification output—without getting lost in maintainer automation or visual-diff internals.

**Why this priority**: Clear contributor setup lowers the barrier to outside pull requests while keeping maintainer workflows (SpecKit, visual QA pipelines, screenshot capture) well organized.

**Independent Test**: Follow `CONTRIBUTING.md` from a fresh clone perspective, verify every prerequisite, directory entry, component path, test-filter command, Tier 0–3 definition, and extracted visual QA guide cross-reference against the live repository.

**Acceptance Scenarios**:

1. **Given** a contributor reads the prerequisites in `CONTRIBUTING.md`, **When** preparing their machine, **Then** the `.NET 10` runtime (including the ASP.NET Core 10 runtime, or the `.NET 10` SDK) is listed alongside the `.NET 11` SDK so all test projects and samples start without missing-runtime errors.
2. **Given** a human contributor reads the rules section in `CONTRIBUTING.md`, **When** deciding what applies to their pull request, **Then** `CONTRIBUTING.md` explicitly states that human contributors do not need SpecKit, agent skills, subagent reviews, or automated commits described in `AGENTS.md`, and lists the core rules that do apply to human contributions.
3. **Given** a contributor browses `CONTRIBUTING.md`, **When** navigating the repo and making a first change, **Then** the repository map includes `specs/`, `.specify/`, and `.agents/` described as maintainer planning and tooling; a "Your first change" section covers fork/branch, running a sample app, running a single test with the correct test-runner filter-query syntax (explicitly warning that `--filter` is silently ignored), and changelog expectations; a "Where things live" table maps each component's model, web control, desktop entry directory, and shared behavior contract test file; expected verification output notes that "Failed! - Total: 0" lines for excluded test projects are normal on a passing run; and Test Tiers 0–3 are defined once.
4. **Given** visual QA and screenshot regeneration procedures are moved out of `CONTRIBUTING.md` into `docs/visual-qa.md`, **When** following links across the repository, **Then** `CONTRIBUTING.md`, `docs/theming.md`, `README.md`, and `AGENTS.md` §3 link accurately to `docs/visual-qa.md` with zero broken relative links or anchors.

---

### Edge Cases

- What happens when a user visits the Blazor quick-start page, navigates to another route, and returns multiple times in the same session? The surface-existence guard skips duplicate creation and renders the existing surface.
- What happens when a developer follows local-feed install steps on a machine with an empty global package cache? Both `nuget.org` and the local feed are configured via `nuget.config`, so transitive external dependencies resolve without error.
- What happens when the Playground receives a valid `#payload=` link versus an invalid or oversized `#payload=` link while the catalog finishes loading asynchronously? Neither case allows the default example load to overwrite the custom payload or clear the error message.
- What happens when a multi-turn AG-UI stream sends two consecutive turns through a shared bridge? Starting once, flushing per turn, and disposing only at shutdown avoids both premature turn-1 cancellation and turn-2 closed-channel failures.
- What happens when a user clicks the documented event-form Submit button before typing into the Name field? The v1.0 example payload still emits a valid `submitted` event with an empty/null `/name` value without throwing.
- What happens when a light-themed web host page runs under an OS dark-mode preference? Setting `data-a2ui-theme="light"` on the root HTML element (not an inner wrapper) keeps the surface in light mode.
- What happens when `README.md` expands the desktop quick start to complete window and code-behind files? Trimming redundant demo links, moving the dark screenshot pair out of `README.md` (while keeping the files on disk), and tightening highlights keep `README.md` at 140 lines or fewer.
- What happens when a consumer opens `src/PackageReadme.md` on NuGet.org? It remains free of raw HTML, Mermaid fences, relative links, internal train labels, and unchecked hardcoded version numbers.
- What happens when visual QA and screenshot sections leave `CONTRIBUTING.md`? Cross-references in `docs/theming.md` and `README.md` are updated and checked by automated relative-link tests, and the new `docs/` file is automatically covered by repository documentation hygiene scans.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The Avalonia quick start MUST present complete, ready-to-paste window markup and code-behind using host-service propagation (without unused imports), state the dependency-injection package prerequisite, namespace replacement guidance, Avalonia 12.2.2 minimum version, and host-theme prerequisite, and remove obsolete anonymous data-context advice from `docs/getting-started.md`.
- **FR-002**: Automated desktop tests MUST compile and render the exact documented Avalonia quick-start files and verify they match all four synchronized snippet locations (`README.md`, `docs/getting-started.md`, `src/PackageReadme.md`, and shared gallery code samples).
- **FR-003**: The Blazor quick start MUST check whether the `"hello"` surface already exists before calling surface creation (`if (Surfaces.GetSurface("hello") is not null) { return; }`, using braces to match repository C# style) so navigating away and returning within the same session does not throw a duplicate-surface error.
- **FR-004**: Automated web tests MUST compile and verify the Blazor quick-start page across a render, dispose, and re-render cycle and verify exact snippet identity across all four synchronized snippet locations.
- **FR-005**: Root `README.md` MUST stay at 140 lines or fewer (enforced by an automated Tier 0 documentation hygiene test), contain zero decorative emojis, and use the reader-first sequence: plain-language purpose (explaining A2UI as an open data-not-code protocol and this project as an independent .NET implementation), pre-1.0 and not-yet-on-nuget.org status, two demo links (Playground and Composer with a one-line explanation of Composer), one light-theme comparison screenshot pair captioned as the same JSON rendered by both renderers, a brief "why this project" statement without exclusivity claims, benefit-first highlights with proof second, simplified install table, quick start, grouped documentation index (Use, Extend, Contribute) without the AI-agent guide link, and credits/license.
- **FR-006**: Root `README.md` MUST define `surface`, `catalog`, and `data model` inline in one plain-language line each, and `docs/architecture.md` MUST echo those definitions.
- **FR-007**: Install tables in `README.md` and `docs/getting-started.md` MUST repeat that packages are not yet on nuget.org, use a `Version` column without internal release-train labels, and keep live build versions synchronized with project metadata.
- **FR-008**: `src/PackageReadme.md` MUST replace its internal release-train column with a version-agnostic `Status` column (`Pre-1.0` / `Preview`) so it cannot silently drift from build versions or leak internal train jargon, and MUST maintain NuGet CommonMark safety (zero raw HTML, zero Mermaid fences, zero relative links, and trusted-host image URLs only).
- **FR-009**: `site/index.html` MUST adopt the plain-language opening without internal hosting jargon ("trimmed", "same-origin", "Chrome Local Network Access prompts") or "Base URL" clutter, preserve its exact Content Security Policy, required showcase links (including `./composer/` and `./playground/`), at least four showcase images from `site/images/`, and all required static-site verification text, remove `--source` from local-feed install commands, use consistent Playground naming, and accurately describe the quick-start snippets as compile-checked.
- **FR-010**: All four committed showcase PNG files in `site/images/` MUST be retained so `docs/theming.md` and `site/index.html` continue to display both light and dark pairs cleanly.
- **FR-011**: The standalone web Playground MUST preserve an active custom `#payload=` surface when asynchronous example-catalog loading finishes after initial render.
- **FR-012**: The standalone web Playground MUST preserve visible error feedback for an invalid or oversized `#payload=` link when asynchronous example-catalog loading finishes after initial render.
- **FR-013**: The standalone web Playground MUST display `"A2UI Blazor Playground"` as its main page heading, while the hosted multi-mode gallery routes retain `"A2UI Blazor Gallery"`.
- **FR-014**: Both the standalone web Playground and the hosted multi-mode Blazor Gallery (`/server`, `/wasm`, `/auto`) (when opened without a `#payload=` fragment) MUST default to the v1.0 Basic Catalog `login-form.json` example (keeping existing filename-derived title loading unchanged: gallery heading `"Login Form"`, rendered card heading `"Welcome back"`) rather than the minimal legacy `"Hello, Minimal Catalog!"` text screen, with static-site verification updated accordingly.
- **FR-015**: Local-feed installation instructions in `docs/getting-started.md`, `site/index.html`, `tools/pack.ps1`, and `tools/pack.sh` MUST show a `nuget.config` combining `nuget.org` with the local feed directory followed by `dotnet add package <id> --version <version>` without `--source`, resolving transitive dependencies on a clean cache.
- **FR-016**: Event-handling examples in `docs/getting-started.md` (both Blazor and Avalonia) MUST present a complete v1.0 Basic Catalog interactive form (`Column`, `TextField`, `Button`, `Text`) with bound `/name` data and a `submitted` action event, demonstrate serializing the action back to an agent (with a null check on the surface lookup), and link to `catalogs/basic/v1/examples/`.
- **FR-017**: The AG-UI streaming guide in `docs/getting-started.md` MUST start a shared bridge once, flush after each stream turn, dispose only at application shutdown, and document the expected SSE tool-call event format (`TOOL_CALL_START`, `TOOL_CALL_ARGS` with newline-delimited A2UI messages inside `delta` noting JSON string escaping, and `TOOL_CALL_END`).
- **FR-018**: `docs/custom-catalogs.md` MUST include the complete Blazor `MetricCard` component, the Avalonia `MetricCard` catalog entry matching the custom-catalog sample, and a complete `@catalogId` JSON payload example.
- **FR-019**: `docs/architecture.md` MUST open with three plain-language sentences explaining the round-trip flow (agent message, surface state, rendered controls, user action back) above the architecture diagram.
- **FR-020**: `docs/getting-started.md` MUST document how light-themed Blazor host pages opt out of OS dark mode by placing `data-a2ui-theme="light"` on the root HTML element.
- **FR-021**: `docs/theming.md` MUST document the Avalonia-versus-Blazor button-width difference inside stretched columns as a known cross-renderer difference (noting the parity fix is tracked separately).
- **FR-022**: `TELEMETRY.md` MUST mark which telemetry registration lines require which package so single-renderer apps compile cleanly and MUST name the OpenTelemetry hosting package prerequisite.
- **FR-023**: `CHANGELOG.md` MUST open the `0.8.0` release entry with a 2–3 sentence plain-language summary (breaking changes first) as the template for future releases, leaving earlier historical entries unchanged.
- **FR-024**: `CONTRIBUTING.md` MUST list the `.NET 10` runtime (including ASP.NET Core 10 runtime, or the `.NET 10` SDK) alongside the `.NET 11` SDK; clearly separate human contributor rules from AI-agent rules in `AGENTS.md`; include `specs/`, `.specify/`, and `.agents/` in the repository map as maintainer planning and tooling; add a "Your first change" section (fork/branch, running a sample, running a single test with test-runner filter-query syntax warning that `--filter` is silently ignored, and changelog expectations); add a "Where things live" component path table (Core model, Blazor control, Avalonia entry directory, shared behavior contract tests); explain normal zero-test "Failed!" lines during passing filtered verification runs; define Test Tiers 0–3 once; and extract visual QA / screenshot regeneration into `docs/visual-qa.md` with updated cross-references in `CONTRIBUTING.md`, `docs/theming.md`, `README.md`, and `AGENTS.md` §3.
- **FR-025**: All changes MUST contain zero decorative emojis across owned human-facing documents and source comments, make zero modifications to read-only upstream directories (`specification/`, `catalogs/basic/v1/`, `conformance/`), keep all relative Markdown links valid, and pass repository verification checks (including static-site checks).

### Key Entities

- **Quick-Start Snippet Pair**: The canonical desktop and web minimal-host examples kept identical across `README.md`, `docs/getting-started.md`, `src/PackageReadme.md`, shared gallery samples, and compiled test fixtures.
- **Local Package Feed Configuration**: The two-source NuGet configuration combining `nuget.org` with a locally packed feed directory so consumer installs succeed on a clean cache.
- **Playground Launch State**: The initial displayed state of the standalone web Playground—determined by a valid `#payload=` fragment, an invalid/oversized `#payload=` fragment error, or the default v1.0 Basic Catalog example.
- **Contributor Onboarding Reference**: The split between human contributor guidance in `CONTRIBUTING.md` and maintainer visual QA / screenshot procedures in `docs/visual-qa.md`.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: 100% of quick-start examples (both desktop and web) compile cleanly in automated verification, render the greeting without error, remain usable when the web page is left and revisited in the same session, and match verbatim across all four synchronized documentation and sample locations.
- **SC-002**: A first-time visitor reading only the repository README (140 lines or fewer) can identify what the project does, its relationship to the upstream protocol, its pre-1.0 and unpublished status, where to try the live tools, and understand the one-line definitions of `surface`, `catalog`, and `data model` without leaving the README.
- **SC-003**: Following local-package installation instructions on a machine with an empty package cache installs both desktop and web packages without missing-dependency errors.
- **SC-004**: On the standalone web Playground, 100% of valid shared-payload links remain rendered after catalog loading completes, 100% of invalid or oversized shared-payload links keep their error message visible, the page heading matches public "Playground" links, and opening either the standalone Playground or the hosted multi-mode Blazor Gallery (`/server`, `/wasm`, `/auto`) without a shared payload displays the v1.0 `login-form.json` example (gallery heading `"Login Form"`, rendered card heading `"Welcome back"`) instead of a minimal legacy text message.
- **SC-005**: Following the updated interactive event examples triggers both data-model change and user-action callbacks on both desktop and web renderers, and running two consecutive turns through the documented streaming-bridge lifecycle completes without dropping turn-1 surfaces or failing on turn 2.
- **SC-006**: 100% of owned documentation hygiene, freshness, link integrity, package README safety, strict security-policy, and static-site verification checks pass with zero warnings and zero edits to upstream reference directories.
- **SC-007**: A contributor in a fresh clone can identify all required runtimes, distinguish human pull-request rules from maintainer agent workflows, run a single sample and a single filtered test on the first try, locate any component across Core, desktop, web, and shared behavior tests, and follow valid links from `CONTRIBUTING.md` to the extracted visual QA guide.

## Assumptions

- **Relationship wording (confirmed)**: `"independent .NET implementation"` is the approved description of this project's relationship to the upstream A2UI project.
- **`SECURITY.md` out of scope (confirmed)**: Adding `SECURITY.md` is explicitly skipped for this feature and may be handled in a separate governance change.
- **GitHub repository metadata out of scope**: Updating the GitHub "About" description and website URL is a manual repository-owner action outside git.
- **Button-width parity fix out of scope (confirmed)**: `docs/theming.md` documents the Avalonia-versus-Blazor button-width difference in stretched columns as a known difference; fixing the visual parity gap itself is tracked separately.
- **Historical changelog entries unchanged (confirmed)**: Only the `0.8.0` entry in `CHANGELOG.md` receives the new plain-language summary format (breaking changes first) as the template for future releases; earlier entries are left as written.
- **Cross-renderer Playground default**: Defaulting both the standalone web Playground and the hosted multi-mode Blazor Gallery to the v1.0 Basic Catalog `login-form.json` example (keeping existing `GalleryCorpusLoader` filename-derived title loading unchanged, so the gallery heading is `"Login Form"` and the rendered card heading is `"Welcome back"`) aligns the web Playground's opening protocol version (`v1.0`) with the existing desktop Gallery (which defaults to `v1.0` and alphabetically selects `Account Balance`) while keeping all 79 golden examples available in the picker.
- **Unverified external environments**: Linux (full CI suite) and Windows (`A2Ui.Core.Tests` only) automated checks run in `.github/workflows/ci.yml` (`ubuntu-latest` and `windows-latest`), whereas macOS runtime checks, live external agent connections, and embedding Composer inside third-party host apps were not exercised in the review brief and have no automated CI check (manual verification required).
- **README line-count cap**: The 140-line cap on `README.md` is enforced by an automated Tier 0 documentation hygiene test as part of this feature, alongside existing no-emoji, freshness, and link-integrity invariants.
- **Local verification scope**: Static-site checks run separately from the default verification script and must be executed against the locally assembled static site per `docs/composer-dx.md` before completing changes to `site/index.html` or the Playground.
