# Phase 0 Research: Blazor Hybrid Documentation and Package Metadata Coverage

**Feature**: `012-blazor-hybrid-docs` | **Date**: 2026-12-30 | **Spec**: [spec.md](spec.md)

All unknowns were resolved before planning via codebase inspection, Microsoft Learn documentation lookup, and an isolated Windows MAUI Blazor Hybrid (`net10.0-windows10.0.19041.0`) WebView2 smoke test.

## Decision 1: Host-Agnostic RCL Architecture (Option 1 — Lean Repo)

- **Decision**: Keep `Blazejewicz.A2Ui.Blazor` as a platform-agnostic `net10.0` `Microsoft.NET.Sdk.Razor` Razor Class Library (RCL) with zero MAUI, WPF, or WinForms package dependencies, zero new sample projects or `.slnx` solution files, and zero CI workload additions.
- **Rationale**: Microsoft Learn's host-agnostic RCL guidance (`Combine Blazor Hybrid with .NET MAUI and Razor class libraries`) prescribes keeping shared Razor libraries free of `<UseMaui>` and platform SDK dependencies, abstracting platform hooks behind interfaces supplied via DI, and testing the RCL independently. The isolated Windows WebView2 smoke test confirmed `Blazejewicz.A2Ui.Blazor` (`0.8.0-local.*`) builds with zero warnings and renders interactively with CSS tokens, ES module interop, CSSOM layout weights, `<dialog>` modals, user actions, and `openUrl` dispatch—requiring zero `src/` runtime changes. Keeping the repository lean satisfies Constitution Principle V (YAGNI) and avoids CI workload/TFM exceptions in `ArchitectureInvariantTests.ProjectFiles_TargetFrameworks_StayOnNet10`.
- **Alternatives considered**:
  - In-repo MAUI sample under an isolated `A2Ui.Maui.slnx` (rejected: adds `maui-windows` CI workload, CPM MAUI packages, WinRT analyzer maintenance, and an `ArchitectureInvariantTests` allowlist exception without protecting any library-only code path).
  - In-repo WPF Blazor Hybrid sample on `net10.0-windows` (rejected: Windows-only, still adds sample/CI/allowlist overhead for zero library changes).

## Decision 2: NuGet Metadata Evaluation Order (`<Description>` and `<PackageTags>`)

- **Decision**: Update `<Description>` in `src/A2Ui.Blazor/A2Ui.Blazor.csproj` to include Blazor Hybrid (`MAUI`, `WPF`, and `WinForms`) alongside `Server`, `WebAssembly`, `Auto`, and `Static SSR`, and add `<PackageTags>$(PackageTags);blazor-hybrid;maui</PackageTags>` on `src/A2Ui.Blazor/A2Ui.Blazor.csproj` only.
- **Rationale**: Root `Directory.Build.props` defines the base `<PackageTags>` (`a2ui;agent-to-ui;ag-ui;a2a;avalonia;blazor;llm;declarative-ui;json-pointer`). Because `src/A2Ui.Blazor/A2Ui.Blazor.csproj` sets `<LockStepTrain>a2ui</LockStepTrain>`, `Directory.Build.targets` runs after project evaluation and appends `;lock-step:$(LockStepTrain)`. Using `$(PackageTags);blazor-hybrid;maui` preserves both inherited tags and `lock-step:a2ui`, keeping `tools/pack.ps1` / `tools/pack.sh` verification intact.
- **Alternatives considered**:
  - Setting `<PackageTags>` without `$(PackageTags)` (rejected: drops inherited repository tags).
  - Adding `blazor-hybrid;maui` in root `Directory.Build.props` (rejected: inaccurately tags `Core`, `AgUi.Protocol`, `A2Ui.AgUi`, `A2Ui.Avalonia`, and Composer packages).
  - Updating `<Description>` only (rejected: misses NuGet search discoverability requested in Clarification Q3).

## Decision 3: External URL Launching (`IUrlLauncher` DI Precedence) & Blazor Hybrid Recipe

- **Decision**: Add a concise .NET MAUI Blazor Hybrid onboarding subsection (`§2.4`) to `docs/getting-started.md` showing `MauiProgram.cs`, `wwwroot/index.html`, and `MauiUrlLauncher : IUrlLauncher` registered **before** `builder.Services.AddA2UiBlazor()`, plus a brief note explaining that WPF and WinForms `BlazorWebView` hosts follow the same `IServiceCollection` and `wwwroot/index.html` pattern and swap in their OS launcher. Include three Microsoft Learn details: (1) keep `BlazorWebView.HostPage` at `wwwroot/index.html` so `_content/{PackageId}/...` RCL static web assets resolve (subfolder host pages cannot resolve `../../_content/...`), (2) show `blazorWebView.TryDispatchAsync(sp => ...)` for pushing A2UI updates from native desktop/mobile UI code into the scoped `SurfaceManager`, and (3) include a one-line reminder linking to `§4` for `AddA2UiAgUi(..., lifetime: ServiceLifetime.Scoped)`. In the copy-paste `MauiUrlLauncher` snippet, mirror `BlazorUrlLauncher`'s safety checks (`hasUserActivation`, `url.IsAbsoluteUri`, `{http, https, mailto, tel}` allowlist, and instance `new MediaUrlPolicy(...).IsAllowed(...)`), use `(string[])["http", "https", "mailto", "tel"]` to avoid `CsWinRT1032`, and use `.ConfigureAwait(false)` on async `Launcher.Default.OpenAsync` calls to satisfy `CA2007`.
- **Rationale**: `A2UiBlazorServiceCollectionExtensions.AddA2UiBlazor()` uses `services.TryAddScoped<IUrlLauncher>(...)`, so pre-registered host launchers take precedence with zero library changes. The default `BlazorUrlLauncher` calls JS `window.open(...)` via `./_content/Blazejewicz.A2Ui.Blazor/js/a2ui-interop.js`; registering a native `IUrlLauncher` provides deterministic OS-browser launching across WebView2, Android WebView, and WKWebView without relying on JS popup policies.
- **Alternatives considered**:
  - Shipping a separate `Blazejewicz.A2Ui.Blazor.Maui` package (rejected: violates Option 1 / YAGNI).
  - Relying solely on `BlazorWebView.UrlLoading` (rejected: `UrlLoading` governs link navigation, not JS `window.open` calls uniformly across WebView engines).
  - Writing three separate full host recipes for MAUI, WPF, and WinForms (rejected in Clarification Q2 to keep `docs/getting-started.md` concise).

## Decision 4: `AddA2UiAgUi` Lifetime Guidance (`ServiceLifetime.Scoped` for All Blazor Hosts)

- **Decision**: Clarify `docs/getting-started.md` `§4` so all Blazor hosts (`Server`, `WebAssembly`, `Auto`, and `Blazor Hybrid`) pass `ServiceLifetime.Scoped` to `AddA2UiAgUi(...)` (avoiding captive dependencies under development scope validation), add a one-line cross-link reminder in `§2.4`, and leave `src/A2Ui.AgUi/` untouched.
- **Rationale**: `AddA2UiAgUi` defaults to `ServiceLifetime.Singleton` (for `AddA2UiAvalonia`, whose `AddA2UiCore()` defaults to `Singleton`), whereas `AddA2UiBlazor()` registers `AddA2UiCore(ServiceLifetime.Scoped)` and `TryAddScoped<IUiDispatcher>`. Resolving scoped services from a singleton creates a captive dependency that throws under development scope validation.
- **Alternatives considered**:
  - Also editing XML docs in `src/A2Ui.AgUi/DependencyInjection/A2UiAgUiServiceCollectionExtensions.cs` (rejected in Clarification Q1 to keep `src/A2Ui.AgUi/` untouched).

## Decision 5: Cross-Document & Static-Site Invariant Preservation

- **Decision**: Preserve all automated documentation, quick-start snippet, NuGet README, and static-site invariants while aligning copy across `README.md`, `src/PackageReadme.md`, `docs/getting-started.md`, `docs/architecture.md`, `site/index.html`, and `AGENTS.md` `§3`.
  - Keep `README.md <= 140` lines (currently 133 lines; 7 lines headroom) enforced by `ArchitectureInvariantTests.Readme_DoesNotExceedMaximumLineCount`.
  - Keep Hello World Blazor and Avalonia fenced blocks verbatim unchanged across `README.md`, `docs/getting-started.md`, `src/PackageReadme.md`, `GalleryHostCodeSamples`, and test fixtures (`QuickstartSnippetTests`).
  - Keep `src/PackageReadme.md` strictly NuGet CommonMark-safe with a version-agnostic `Status` column (`ArchitectureInvariantTests.PackageReadme_IsNuGetCommonMarkSafe`).
  - Update only the Quick-Start headings and Blazor card copy in `site/index.html` with zero layout or CSS changes, preserving exact meta CSP (`default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:`), zero `<script>`/`<style>`/`[style]`, all required relative/GitHub hrefs, all 4 showcase PNGs, and all 11 required body tokens verified by `GitHubPagesStaticSiteE2eTests.VerifyLandingPageAsync`.
- **Rationale**: Prevents regressions in existing Tier 0 (`ArchitectureInvariantTests`, `QuickstartSnippetTests`) and Tier 3 (`Layer=PagesStaticSite`) verification gates.
- **Alternatives considered**:
  - Adding a new 2x2 section to `site/index.html` (rejected in Clarification Q4 to avoid layout/CSS edits).

## Decision 6: Deterministic Unit Test Strategy (`A2Ui.Blazor.Tests`)

- **Decision**: Add two deterministic unit tests to `tests/A2Ui.Blazor.Tests/BlazorSecurityAndDiTests.cs`:
  1. `AddA2UiBlazor_CustomIUrlLauncherRegisteredBefore_TakesPrecedenceOverDefault` (validating DI container with `ValidateScopes = true, ValidateOnBuild = true` and asserting resolved `IUrlLauncher` is the custom instance, not `BlazorUrlLauncher`).
  2. `A2UiSurface_OpenUrlButton_DispatchesToCustomIUrlLauncherInWebViewHostAsync` (using `BunitContext` with `new RendererInfo("WebView", isInteractive: true)`, registering a custom spy `IUrlLauncher` before `AddA2UiBlazor()`, clicking a v1.0 `"@call": "openUrl"` button, and asserting `url`, `hasUserActivation == true`, and invocation count `== 1`).
- **Rationale**: Pins `FR-010` / `SC-003` directly inside the existing bUnit test project without introducing new projects, packages, or workloads. Note: `A2UiSurface` evaluates `openUrl` via `SurfaceEvaluationSession` -> `IUrlLauncher.OpenAsync`; registering before `AddA2UiBlazor()` ensures the custom launcher is injected into `A2UiSurface`.
- **Alternatives considered**:
  - Adding a separate Hybrid test project or Playwright WebView2 harness (rejected: violates Option 1 / `FR-011`).

## Evidence & Unverified Environments

- **Verified (2026-12-30, isolated `.local/A2Ui.MauiBlazor.Smoke/`)**: Windows MAUI Blazor Hybrid (`net10.0-windows10.0.19041.0`, WebView2) consuming locally packed `Blazejewicz.A2Ui.Blazor` (`0.8.0-local.*`): `0` baseline build warnings, `27` rendered nodes, `a2ui-default.css` + `@import url("./a2ui-tokens.css");` resolved (`#f5f5f5`), ES module `./_content/Blazejewicz.A2Ui.Blazor/js/a2ui-interop.js` loaded with all 5 exports, `data-a2ui-weight="2"` applied `style.flexGrow = "2"`, `<dialog>` modal opened/closed, `OnUserAction` fired, custom `IUrlLauncher` override won DI precedence, live `openUrl` button click invoked it with `hasUserActivation = true` for `https://github.com/a2ui-project/a2ui`, and `Launcher.Default.CanOpenAsync` returned `true` (`errors: []`).
- **Unverified (documented explicitly as manual adopter checks)**: macOS MacCatalyst (`WKWebView`), iOS (`WKWebView`), Android (`android.webkit.WebView`), WPF `BlazorWebView`, WinForms `BlazorWebView`, actually opening an external OS browser window via `Launcher.Default.OpenAsync`, `blazorWebView.TryDispatchAsync(sp => ...)` calls, and subfolder `HostPage` RCL asset-resolution failure.
