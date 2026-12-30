# Feature Specification: Blazor Hybrid Documentation and Package Metadata Coverage

**Feature Branch**: `012-blazor-hybrid-docs`

**Created**: 2026-12-30

**Status**: Draft

**Protocol Versions**: v0.9 / v0.9.1 / v1.0 (documentation, package metadata, and host onboarding coverage; no wire-protocol changes)

**Affected Scope**: Source metadata & XML docs (`src/A2Ui.Blazor/A2Ui.Blazor.csproj`, `src/A2Ui.Blazor/DependencyInjection/A2UiBlazorServiceCollectionExtensions.cs`, `src/A2Ui.Blazor/Services/BlazorUrlLauncher.cs`) / Docs (`README.md`, `src/PackageReadme.md`, `docs/getting-started.md`, `docs/architecture.md`, `AGENTS.md`) / Static Showcase (`site/index.html`) / Tests (`A2Ui.Blazor.Tests`, `A2Ui.Core.Tests`)

**Upstream References**: Read-only references to `specification/v0_9_1/`, `specification/v1_0/`, `catalogs/basic/v1/`, and `conformance/` (no upstream files modified)

**Input**: User description: "Go with option 1 (lean repo, docs-based samples): create a specification covering Blazor Hybrid support and consistent web/desktop positioning across source metadata, READMEs/docs, and the static website source without adding a MAUI/Hybrid sample project or CI workload."

## Clarifications

### Session 2026-12-30

- Q: Where should `AddA2UiAgUi` lifetime wording be clarified so Blazor Hybrid desktop hosts pass `ServiceLifetime.Scoped` instead of `ServiceLifetime.Singleton`? → A: Clarify `docs/getting-started.md` §4 AND include a one-line reminder linking to §4 inside the Blazor Hybrid subsection; keep `src/A2Ui.AgUi/` untouched.
- Q: What level of Blazor Hybrid sample detail should `docs/getting-started.md` include? → A: Concise .NET MAUI recipe (`MauiProgram.cs`, `wwwroot/index.html`, and `MauiUrlLauncher : IUrlLauncher`) plus a brief note explaining that WPF and WinForms `BlazorWebView` hosts follow the same `IServiceCollection` and `wwwroot/index.html` pattern.
- Q: How should NuGet metadata in `src/A2Ui.Blazor/A2Ui.Blazor.csproj` be updated? → A: Update `<Description>` to include Blazor Hybrid and append `blazor-hybrid;maui` to `<PackageTags>` on `src/A2Ui.Blazor/A2Ui.Blazor.csproj` only (preserving inherited `$(PackageTags)` and `lock-step:a2ui`).
- Q: How should `site/index.html` reflect Blazor Hybrid and aligned 2x2 renderer positioning? → A: Update both the Quick-Start installation headings and the Blazor card copy to mention Blazor Hybrid desktop/mobile reuse, with zero layout or CSS changes.
- Q: Which Microsoft Learn Blazor Hybrid implementation details should be included in `docs/getting-started.md`? → A: Include three Microsoft Learn details: (1) keep `BlazorWebView.HostPage` at `wwwroot/index.html` so `_content/{PackageId}/...` static web assets resolve, (2) show `blazorWebView.TryDispatchAsync(sp => ...)` for pushing A2UI updates from native UI into scoped `SurfaceManager`, and (3) note that `AddA2UiAgUi(..., lifetime: ServiceLifetime.Scoped)` matches `AddA2UiBlazor()`'s scoped services under development scope validation.
- Q: How should unverified live WebView2 `openUrl` behavior be accounted for? → A: Run a one-off live click check with a custom `IUrlLauncher` override and MAUI `Launcher.Default.CanOpenAsync` in the isolated Windows MAUI Blazor Hybrid smoke app (completed 2026-12-30); keep non-Windows Hybrid engines (`MacCatalyst`, `iOS`, `Android`), WPF/WinForms hosts, and actually launching an external OS browser window via `Launcher.Default.OpenAsync` labeled as manual verification by host adopters, and unit-test `IUrlLauncher` DI override + `openUrl` dispatch in `A2Ui.Blazor.Tests`.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Discover Blazor Hybrid Support in Package Metadata, README, and Package README (Priority: P1)

A first-time developer browsing the Blazor NuGet package description, XML documentation comments, root `README.md`, or `src/PackageReadme.md` immediately understands that the single `Blazejewicz.A2Ui.Blazor` package works for both Web hosting models (Server, WebAssembly, Auto, Static SSR) and Desktop/Mobile Blazor Hybrid hosts (MAUI, WPF, WinForms), matching the cross-surface reach of `Blazejewicz.A2Ui.Avalonia` across Desktop and WebAssembly.

**Why this priority**: Currently the package description, install tables, and documentation describe `Blazejewicz.A2Ui.Blazor` exclusively as a "Web UI" renderer, hiding the fact that desktop/mobile Blazor Hybrid apps can already adopt it with zero extra packages.

**Independent Test**: Inspect `src/A2Ui.Blazor/A2Ui.Blazor.csproj`, `A2UiBlazorServiceCollectionExtensions.cs`, `BlazorUrlLauncher.cs`, `README.md`, and `src/PackageReadme.md` and run repository documentation-hygiene and package-README tests to verify Blazor Hybrid discovery text, line count (`<= 140` lines for `README.md`), version freshness, and NuGet CommonMark safety.

**Acceptance Scenarios**:

1. **Given** a developer inspects the `Blazejewicz.A2Ui.Blazor` package metadata (`<Description>` and `<PackageTags>` in `src/A2Ui.Blazor/A2Ui.Blazor.csproj`) and service-registration XML docs (`A2UiBlazorServiceCollectionExtensions.cs` and `BlazorUrlLauncher.cs`), **When** reading supported host models and package tags, **Then** Blazor Hybrid (MAUI, WPF, WinForms) is explicitly included alongside Server, WebAssembly, Auto, and Static SSR, `blazor-hybrid;maui` is appended to `<PackageTags>` (preserving inherited `$(PackageTags)` and `lock-step:a2ui`), and `BlazorUrlLauncher` / `AddA2UiBlazor` XML docs note that Hybrid hosts may register a custom `IUrlLauncher` before `AddA2UiBlazor()` to delegate external URLs to the operating system browser.
2. **Given** a developer reads root `README.md` or `src/PackageReadme.md`, **When** scanning the install table and introductory framing, **Then** both clearly state that `Blazejewicz.A2Ui.Blazor` supports Web and Blazor Hybrid (desktop/mobile) and `Blazejewicz.A2Ui.Avalonia` supports Desktop and WebAssembly, while keeping `README.md` at 140 lines or fewer and keeping `src/PackageReadme.md` version-agnostic (`Status` column), free of raw HTML/Mermaid/relative links, and strictly compliant with NuGet CommonMark invariants.
3. **Given** existing quick-start snippets are synchronized across `README.md`, `docs/getting-started.md`, `src/PackageReadme.md`, `GalleryHostCodeSamples`, and compiled test fixtures, **When** automated quick-start snippet verification runs, **Then** both Blazor and Avalonia quick-start snippet pairs remain verbatim identical across all synchronized locations.

---

### User Story 2 - Self-Contained Blazor Hybrid Onboarding Guide with Custom URL Launching (Priority: P1)

A developer building a .NET MAUI (or WPF/WinForms) Blazor Hybrid application follows a dedicated Blazor Hybrid subsection in `docs/getting-started.md` to install, style, wire up, and launch external links safely from `Blazejewicz.A2Ui.Blazor` without needing a separate in-repo MAUI sample project.

**Why this priority**: Without a complete copy-paste recipe, Hybrid adopters have to guess whether a separate WASM/Hybrid package exists, whether `@rendermode` is required, how static web assets and themes load inside `BlazorWebView`, and how to redirect `openUrl` from an embedded webview popup to the system browser.

**Independent Test**: Review the Blazor Hybrid subsection in `docs/getting-started.md` for completeness of all required prerequisites and copy-paste snippets, and verify via automated unit tests that registering a custom `IUrlLauncher` before `AddA2UiBlazor()` takes precedence over the default `BlazorUrlLauncher` and receives A2UI `openUrl` button clicks.

**Acceptance Scenarios**:

1. **Given** a developer follows the Blazor Hybrid subsection in `docs/getting-started.md`, **When** preparing a MAUI, WPF, or WinForms Hybrid project, **Then** the guide provides a concise .NET MAUI recipe (`MauiProgram.cs`, `wwwroot/index.html`, and `MauiUrlLauncher : IUrlLauncher`) plus a brief note explaining that WPF and WinForms `BlazorWebView` hosts follow the same `IServiceCollection` and `wwwroot/index.html` pattern, explicitly stating: (a) install the single `Blazejewicz.A2Ui.Blazor` package (no separate Hybrid or WASM-only package), (b) keep `BlazorWebView.HostPage` at `wwwroot/index.html` (web root, because subfolder host pages cannot resolve `_content/{PackageId}/...` RCL static assets) and link `_content/Blazejewicz.A2Ui.Blazor/css/a2ui-default.css` with optional `data-a2ui-theme="light"` on `<html>`, (c) register `builder.Services.AddA2UiBlazor()` in `MauiProgram.cs` (or the host's `IServiceCollection` for WPF/WinForms), (d) push A2UI updates from native desktop/mobile UI code into the scoped `SurfaceManager` via `blazorWebView.TryDispatchAsync(sp => ...)`, and (e) Blazor Hybrid runs natively on the desktop/mobile .NET runtime inside `BlazorWebView` (not WebAssembly), so `@rendermode` directives are not needed and surfaces are interactive out of the box.
2. **Given** a Hybrid host wants `openUrl` actions to launch the operating system browser instead of a `BlazorWebView` popup (`window.open`), **When** following the `MauiUrlLauncher : IUrlLauncher` override recipe in `docs/getting-started.md`, **Then** the guide shows registering the custom `IUrlLauncher` before calling `AddA2UiBlazor()` (preserving user-activation, absolute URI, scheme allowlisting, and `MediaUrlPolicy` validation) and delegating to `Microsoft.Maui.ApplicationModel.Launcher.Default.OpenAsync` on MAUI (with a brief note that WPF/WinForms hosts swap in their OS launcher).
3. **Given** a Hybrid developer pairs `Blazejewicz.A2Ui.Blazor` with `AddA2UiAgUi()`, **When** consulting `docs/getting-started.md` §4 (or following the one-line reminder linking to §4 inside the Blazor Hybrid subsection), **Then** §4 clarifies passing `ServiceLifetime.Scoped` across Blazor hosts (including Blazor Hybrid) to match `AddA2UiBlazor()`'s scoped `SurfaceManager` and `IUiDispatcher` registrations and avoid captive dependencies under development scope validation (leaving `AddA2UiAgUi()`'s default `ServiceLifetime.Singleton` for `AddA2UiAvalonia()`); `src/A2Ui.AgUi/` remains untouched.
4. **Given** a reader inspects the Blazor Hybrid onboarding guide alongside the Composer packages, **When** deciding which package to install, **Then** the guide clarifies that Blazor Hybrid onboarding applies to the core `Blazejewicz.A2Ui.Blazor` renderer package, whereas `Blazejewicz.A2Ui.Composer.Blazor` remains a preview iframe bridge for A2UI Composer.

---

### User Story 3 - Consistent Web-and-Desktop Positioning on the Static Showcase Website and Architecture Reference (Priority: P2)

A visitor opening the public static landing page (`site/index.html`) or reading `docs/architecture.md` sees clear, aligned 2x2 positioning across both renderers: Blazor spans Web and Blazor Hybrid (desktop/mobile), and Avalonia spans Desktop and WebAssembly—while keeping the landing page strictly CSP-safe and contributor/agent reference `AGENTS.md` §3 synchronized with the updated `A2Ui.Blazor` description.

**Why this priority**: Alignment across the website, architecture doc, and agent source of truth prevents mixed messaging where `site/index.html` and `docs/architecture.md` frame Blazor as web-only while package metadata and README advertise Blazor Hybrid.

**Independent Test**: Inspect `site/index.html`, `docs/architecture.md`, and `AGENTS.md` §3, and run Tier 0 CSP/link/freshness invariant tests plus static-site verification (`Layer=PagesStaticSite`) against the locally assembled site.

**Acceptance Scenarios**:

1. **Given** a visitor views `site/index.html`, **When** reading the Blazor card copy and Quick-Start installation headings, **Then** both mention Blazor Hybrid desktop/mobile reuse via `BlazorWebView` (clearly distinct from the live WebAssembly demo) alongside Avalonia's desktop-and-WebAssembly reach, with zero layout or CSS changes, preserving the exact strict Content Security Policy (`default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:`), zero inline scripts/styles, all required Composer/Playground links, all four showcase images, and existing static-site verification invariants.
2. **Given** a reader opens `docs/architecture.md`, **When** reviewing renderer host coverage, **Then** a concise host-matrix table (2x2: Web vs. Desktop/Mobile for both Blazor and Avalonia) explains how the exact same `Blazejewicz.A2Ui.Blazor` package runs both in browsers and natively inside `BlazorWebView` (not WebAssembly), and how `Blazejewicz.A2Ui.Avalonia` runs on desktop OSes (Windows, macOS, Linux) and in browsers via WebAssembly.
3. **Given** an AI assistant or contributor reads `AGENTS.md` §3, **When** checking the `A2Ui.Blazor` package summary, **Then** it reflects Web and Blazor Hybrid support consistently with `A2Ui.Blazor.csproj` without implying any new sample project or workload was added.

---

### User Story 4 - Lean Repository Guardrails and URL-Launcher Override Verification (Priority: P2)

Maintainers keep the repository lean—free of MAUI, WPF, or WinForms sample projects, extra `.slnx` files, or CI workload installs—while automated unit tests verify the documented `IUrlLauncher` DI override precedence so the Hybrid customization recipe stays reliable across future refactors.

**Why this priority**: Enforcing the Option 1 decision prevents scope creep into heavy workload maintenance while pinning the exact DI registration behavior that the documented Hybrid recipe depends on.

**Independent Test**: Verify `A2Ui.slnx`, `A2Ui.Wasm.slnx`, `Directory.Packages.props`, and `.github/workflows/ci.yml` contain no new Hybrid sample projects or workloads, and run the targeted `A2Ui.Blazor.Tests` unit tests confirming custom `IUrlLauncher` registration precedence and `openUrl` button click dispatch.

**Acceptance Scenarios**:

1. **Given** the feature changes are applied, **When** inspecting `A2Ui.slnx`, `A2Ui.Wasm.slnx`, `Directory.Packages.props`, `samples/`, and `.github/workflows/ci.yml`, **Then** zero MAUI, WPF, or WinForms sample projects, solution files, package references, or CI workload steps are added, and `ArchitectureInvariantTests.ProjectFiles_TargetFrameworks_StayOnNet10` passes without allowlist exceptions.
2. **Given** a consumer registers a custom `IUrlLauncher` implementation in `IServiceCollection` before calling `AddA2UiBlazor()`, **When** resolving `IUrlLauncher` from the built service provider and clicking an A2UI `openUrl` button, **Then** the consumer's custom implementation is returned instead of the default `BlazorUrlLauncher` and receives the `openUrl` dispatch.
3. **Given** all documentation, metadata, and test updates are complete, **When** running the repository verification gate (`tools/verify.ps1` / `tools/verify.sh`), **Then** formatting, Release build (including XML documentation generation under `TreatWarningsAsErrors=true`), and Tier 0/1 tests pass with zero warnings.

---

### Edge Cases

- What happens when an embedded `BlazorWebView` triggers an A2UI `openUrl` action without a custom `IUrlLauncher` registered? The default `BlazorUrlLauncher` calls `window.open(...)` in the webview, which may open an embedded popup or be blocked depending on platform policy; the docs clearly guide Hybrid hosts to register a custom `IUrlLauncher` before `AddA2UiBlazor()` while preserving `hasUserActivation`, absolute URI checks, allowed schemes, and `MediaUrlPolicy`.
- What happens when `README.md` adds Blazor Hybrid positioning while already near the 140-line cap (currently 133 lines)? Tight wording keeps `README.md` at 140 lines or fewer so `ArchitectureInvariantTests.Readme_DoesNotExceedMaximumLineCount` continues to pass.
- What happens to existing quick-start snippet verification tests? The verbatim Hello World Blazor and Avalonia snippets stay unchanged across `README.md`, `docs/getting-started.md`, `src/PackageReadme.md`, `GalleryHostCodeSamples`, and compiled test fixtures so `QuickstartSnippetTests` remains green.
- What happens to `src/PackageReadme.md` NuGet.org rendering? It remains valid CommonMark with zero raw HTML, zero Mermaid diagrams, zero relative links, and a version-agnostic `Status` column (`Pre-1.0` / `Preview`).
- What happens when a developer confuses Blazor Hybrid with Blazor WebAssembly or adds `@rendermode InteractiveWebAssembly` to a Hybrid page? Docs explicitly distinguish Blazor Hybrid (native .NET runtime inside `BlazorWebView`, interactive without `@rendermode`) from Blazor WebAssembly.
- What happens when a developer looks for Composer integration in a Hybrid desktop app? Docs clarify that Blazor Hybrid onboarding covers the `Blazejewicz.A2Ui.Blazor` renderer package, whereas `Blazejewicz.A2Ui.Composer.Blazor` remains a preview iframe bridge for A2UI Composer.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: `src/A2Ui.Blazor/A2Ui.Blazor.csproj` MUST update `<Description>` to explicitly include Blazor Hybrid (for example, MAUI, WPF, and WinForms) alongside Server, WebAssembly, Auto, and Static SSR and append `blazor-hybrid;maui` to `<PackageTags>` (`$(PackageTags);blazor-hybrid;maui`) on `src/A2Ui.Blazor/A2Ui.Blazor.csproj` only—preserving inherited `$(PackageTags)` and `lock-step:a2ui`, without altering `<TargetFramework>`, `<LockStepTrain>`, `<IsAotCompatible>`, or `<SupportedPlatform>` metadata.
- **FR-002**: XML documentation comments in `src/A2Ui.Blazor/DependencyInjection/A2UiBlazorServiceCollectionExtensions.cs` and `src/A2Ui.Blazor/Services/BlazorUrlLauncher.cs` MUST mention Blazor Hybrid compatibility and document that Hybrid hosts can register a custom `IUrlLauncher` before `AddA2UiBlazor()` to open external URLs in the system browser, compiling cleanly with `GenerateDocumentationFile=true` and zero warnings under `TreatWarningsAsErrors=true`.
- **FR-003**: Root `README.md` MUST reflect that `Blazejewicz.A2Ui.Blazor` supports both Web and Blazor Hybrid (desktop/mobile) and `Blazejewicz.A2Ui.Avalonia` supports Desktop and WebAssembly, MUST remain at 140 lines or fewer, MUST keep live version numbers synchronized with `Directory.Build.props`, and MUST link naturally to the Blazor Hybrid guidance in `docs/getting-started.md`.
- **FR-004**: `src/PackageReadme.md` MUST update its package table label to reflect Web and Blazor Hybrid support for `Blazejewicz.A2Ui.Blazor` and Desktop and WebAssembly support for `Blazejewicz.A2Ui.Avalonia` while preserving its version-agnostic `Status` column and all NuGet CommonMark safety invariants (zero raw HTML, zero Mermaid, zero relative links, absolute trusted URLs only).
- **FR-005**: `docs/getting-started.md` MUST add a concise, self-contained Blazor Hybrid onboarding subsection providing a .NET MAUI recipe (`MauiProgram.cs`, `wwwroot/index.html`, and `MauiUrlLauncher : IUrlLauncher`) plus a brief note explaining that WPF and WinForms `BlazorWebView` hosts follow the same `IServiceCollection` and `wwwroot/index.html` pattern, covering: single-package installation (`Blazejewicz.A2Ui.Blazor`), keeping `BlazorWebView.HostPage` at `wwwroot/index.html` (noting subfolder host pages cannot resolve `_content/{PackageId}/...` RCL static assets), referencing `_content/Blazejewicz.A2Ui.Blazor/css/a2ui-default.css` in `wwwroot/index.html` and optional `data-a2ui-theme="light"` on `<html>`, calling `AddA2UiBlazor()` in `MauiProgram.cs` (or host DI setup), showing `blazorWebView.TryDispatchAsync(sp => ...)` for pushing A2UI messages from native UI code into scoped `SurfaceManager`, clarifying that Blazor Hybrid runs natively on the desktop/mobile .NET runtime inside `BlazorWebView` (not WebAssembly, no `@rendermode` directive required), showing `MauiUrlLauncher : IUrlLauncher` registered before `AddA2UiBlazor()` for system-browser `openUrl` handling (preserving user-activation, absolute URI, scheme allowlist, and `MediaUrlPolicy` validation), including a one-line reminder linking to §4 for `AddA2UiAgUi(..., lifetime: ServiceLifetime.Scoped)` (avoiding captive dependencies under development scope validation), and distinguishing `Blazejewicz.A2Ui.Blazor` from the preview `Blazejewicz.A2Ui.Composer.Blazor` iframe bridge.
- **FR-006**: `docs/getting-started.md` MUST update its package-selection table to match the aligned Web + Hybrid / Desktop + WebAssembly framing and live build versions, clarify the `AddA2UiAgUi` lifetime wording in §4 (noting `ServiceLifetime.Scoped` for Blazor Server, WebAssembly, and Blazor Hybrid hosts matching `AddA2UiBlazor()` under development scope validation; leaving `src/A2Ui.AgUi/` untouched), and keep all existing Blazor, Avalonia, and AG-UI quick-start snippets intact and verbatim synchronized where tested.
- **FR-007**: `docs/architecture.md` MUST add a concise 2x2 host-matrix table mapping both renderers (`Blazejewicz.A2Ui.Blazor` and `Blazejewicz.A2Ui.Avalonia`) across Web and Desktop/Mobile targets, clarifying that Blazor Hybrid executes natively on the host .NET runtime via `BlazorWebView` rather than WebAssembly.
- **FR-008**: `site/index.html` MUST update both the Quick-Start installation headings and the Blazor card copy to mention Blazor Hybrid desktop/mobile reuse (with Avalonia showing Desktop + WebAssembly reach and the live WebAssembly demo card remaining accurate), MUST make zero layout or CSS changes, and MUST preserve its exact meta Content Security Policy (`default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:`), zero inline scripts/styles, all required Composer/Playground links, and all four showcase images.
- **FR-009**: `AGENTS.md` §3 MUST update the `A2Ui.Blazor` summary line to mention Blazor Hybrid support consistently with `src/A2Ui.Blazor/A2Ui.Blazor.csproj` without altering project counts, inventories, or rules.
- **FR-010**: Automated tests in `tests/A2Ui.Blazor.Tests/` MUST verify both that registering a custom `IUrlLauncher` before `AddA2UiBlazor()` takes precedence over the default `BlazorUrlLauncher` and that clicking an A2UI `openUrl` button dispatches through that custom `IUrlLauncher` (without breaking any existing `AddA2UiBlazor` DI or `QuickstartSnippetTests` assertions).
- **FR-011**: The repository MUST remain lean: zero MAUI, WPF, or WinForms sample projects, zero new `.slnx` solution files, zero new MAUI/WebView package entries in `Directory.Packages.props`, and zero new CI workload installation steps in `.github/workflows/ci.yml` may be introduced by this feature.
- **FR-012**: All changes MUST contain zero decorative emojis in owned human-facing documents and source/XML comments, make zero modifications to read-only upstream directories (`specification/`, `catalogs/basic/v1/`, `conformance/`), leave `src/A2Ui.AgUi/` untouched, make zero behavioral/runtime changes to `src/` rendering code, keep all relative Markdown links valid, and pass `tools/verify.ps1` / `tools/verify.sh` plus static-site checks (`Layer=PagesStaticSite`) for `site/index.html`.

### Key Entities

- **Renderer Host Matrix**: The aligned 2x2 capability mapping pairing Blazor (Web hosting models + Blazor Hybrid desktop/mobile) with Avalonia (Desktop OSes + WebAssembly).
- **Blazor Hybrid Onboarding Recipe**: The documented, copy-paste setup sequence for hosting `Blazejewicz.A2Ui.Blazor` inside `BlazorWebView` (MAUI, WPF, WinForms) without adding an in-repo sample project.
- **Custom URL Launcher Override**: The host-supplied replacement for the default browser-popup URL launcher, registered before renderer DI setup to open external links via the OS browser while preserving safety checks.
- **Synchronized Package & Site Copy**: The consistent host-support wording shared across package metadata, XML docs, `README.md`, `src/PackageReadme.md`, `docs/getting-started.md`, `docs/architecture.md`, `site/index.html`, and `AGENTS.md`.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: 100% of consumer-facing entry points (package description, XML docs, repository README, package README, getting-started guide, architecture guide, and static showcase page) consistently describe both renderers' full Web and Desktop/Mobile hosting reach with zero contradictory "web-only" or "desktop-only" labels.
- **SC-002**: A developer starting from a clean Blazor Hybrid project can identify every required step—single package install, `HostPage` at `wwwroot/index.html`, stylesheet link, service registration, `TryDispatchAsync` dispatch from native UI, absence of `@rendermode`, `ServiceLifetime.Scoped` reminder for `AddA2UiAgUi`, and custom external-link handling—from a single dedicated guide section without consulting repository internals.
- **SC-003**: Automated verification confirms in 100% of runs that a host-registered external URL launcher overrides the default launcher when registered prior to default renderer service registration and receives A2UI `openUrl` button click dispatches.
- **SC-004**: Repository lean-ness is preserved with 0 added sample projects, 0 added solution files, 0 added desktop-webview package dependencies, and 0 added CI workload steps.
- **SC-005**: 100% of existing documentation hygiene, line-count (`<= 140` lines for the repository README), version freshness, relative-link integrity, package README safety, strict Content Security Policy, quick-start snippet synchronization, and static-site verification checks pass with zero warnings and zero edits to upstream reference files.
- **SC-006**: 0 behavioral changes are introduced to the core protocol or rendering engines, preserving full existing cross-renderer parity between desktop and web hosts.

## Assumptions

- **Option 1 scope (confirmed)**: The user explicitly selected Option 1 (lean repo, docs-based samples with metadata, README, docs, and static website updates—no MAUI, WPF, or WinForms sample project and no CI workload changes).
- **Verified vs. unverified Hybrid host environments**: A one-off isolated Windows MAUI Blazor Hybrid (`net10.0-windows10.0.19041.0`) smoke test against a locally packed `Blazejewicz.A2Ui.Blazor` package verified NuGet restore, build (`0` warnings for the baseline host; `CsWinRT1032` and `CA2007` analyzer warnings surfaced only in the smoke app's custom `SmokeMauiUrlLauncher`), CSS token loading (`@import url("./a2ui-tokens.css");`), ES module interop (`./_content/Blazejewicz.A2Ui.Blazor/js/a2ui-interop.js`), CSSOM layout weights, `<dialog>` modal open/close, `OnUserAction` callbacks, custom `IUrlLauncher` DI override precedence (`TryAddScoped<IUrlLauncher>`), live `openUrl` button click dispatch with user activation (`https://github.com/a2ui-project/a2ui`), and `Microsoft.Maui.ApplicationModel.Launcher.Default.CanOpenAsync` returning `true` in Windows WebView2 (zero runtime errors). Runtime execution on macOS MacCatalyst (`WKWebView`), iOS (`WKWebView`), Android (`android.webkit.WebView`), WPF `BlazorWebView`, and WinForms `BlazorWebView`—as well as actually launching an external OS browser window via `Launcher.Default.OpenAsync` (the automated probe called `CanOpenAsync` only), `blazorWebView.TryDispatchAsync(sp => ...)` calls (not exercised by `MainPage.xaml.cs`), and subfolder `HostPage` RCL asset-resolution failure (`MainPage.xaml` used `HostPage="wwwroot/index.html"`)—is **unverified** by automated tests and remains manual verification by host adopters.
- **Zero `src/` runtime code changes**: Because the Windows WebView2 smoke test succeeded without modifying `src/` logic, this feature changes only package metadata (`<Description>` and `<PackageTags>` on `src/A2Ui.Blazor/A2Ui.Blazor.csproj`), XML documentation comments in `src/A2Ui.Blazor/`, documentation Markdown, `site/index.html`, and unit tests. `src/A2Ui.AgUi/` remains untouched.
- **Versions and availability unchanged**: The `lock-step:a2ui` packages remain `0.8.0`, the preview Composer packages remain `0.2.0-preview.1`, and packages remain unpublished on nuget.org.
- **Static-site verification requirement**: Any edit to `site/index.html` must be verified during implementation against a locally assembled static site using `Layer=PagesStaticSite` in `tests/A2Ui.Wasm.E2E.Tests/` (per `docs/composer-dx.md`).
