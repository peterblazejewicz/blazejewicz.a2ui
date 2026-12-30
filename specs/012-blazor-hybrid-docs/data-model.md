# Data Model: Blazor Hybrid Documentation and Package Metadata Coverage

**Feature**: `012-blazor-hybrid-docs` | **Date**: 2026-12-30 | **Spec**: [spec.md](spec.md)

This feature introduces no runtime DTOs, wire-protocol fields, or database entities. It models four structured documentation, metadata, and verification entities.

## 1. Renderer Host Matrix

Represents the aligned 2x2 capability mapping between both `Blazejewicz.A2Ui` renderers across Web and Desktop/Mobile targets.

| Field | Value (`Blazejewicz.A2Ui.Blazor`) | Value (`Blazejewicz.A2Ui.Avalonia`) |
|-------|-----------------------------------|-------------------------------------|
| **Package ID** | `Blazejewicz.A2Ui.Blazor` (`0.8.0`) | `Blazejewicz.A2Ui.Avalonia` (`0.8.0`) |
| **Web Target** | ASP.NET Core Blazor (`Server`, `WebAssembly`, `Auto`, `Static SSR`) | `Avalonia.Browser` (`WebAssembly`, `<canvas>`, partial ARIA) |
| **Desktop / Mobile Target** | Blazor Hybrid via `BlazorWebView` (`.NET MAUI`, `WPF`, `WinForms`; native .NET runtime, not WebAssembly) | `Avalonia.Desktop` (`Windows`, `macOS`, `Linux`; native UIA / NSAccessibility / AT-SPI2) |
| **Companion Composer Bridge** | `Blazejewicz.A2Ui.Composer.Blazor` (`0.2.0-preview.1`, iframe bridge only) | `Blazejewicz.A2Ui.Composer.Avalonia` (`0.2.0-preview.1`, iframe bridge only) |

**Validation rules** (`FR-003`, `FR-004`, `FR-006`, `FR-007`, `FR-008`, `SC-001`):
- No consumer-facing doc or landing page describes `Blazejewicz.A2Ui.Blazor` as "web-only" or `Blazejewicz.A2Ui.Avalonia` as "desktop-only".
- Blazor Hybrid is explicitly distinguished from WebAssembly (runs natively on host .NET runtime inside `BlazorWebView`; no `@rendermode`).

## 2. Blazor Hybrid Onboarding Recipe

Represents the single-section copy-paste setup guide in `docs/getting-started.md` (`§2.4`) for hosting `Blazejewicz.A2Ui.Blazor` in a Blazor Hybrid app.

| Attribute | Required Content |
|-----------|------------------|
| **Single package** | Install `Blazejewicz.A2Ui.Blazor` (no separate Hybrid or WASM-only package; distinct from `Blazejewicz.A2Ui.Composer.Blazor`) |
| **HostPage location** | Keep `BlazorWebView.HostPage` at `wwwroot/index.html` (web root) so `_content/Blazejewicz.A2Ui.Blazor/...` RCL static assets resolve |
| **Stylesheet & theme** | `<link href="_content/Blazejewicz.A2Ui.Blazor/css/a2ui-default.css" rel="stylesheet" />` and optional `data-a2ui-theme="light"` on `<html>` |
| **DI registration** | Register custom `IUrlLauncher` first (optional), then `builder.Services.AddA2UiBlazor()` in `MauiProgram.cs` |
| **Native UI → Blazor bridge** | `await blazorWebView.TryDispatchAsync(sp => { var surfaces = sp.GetRequiredService<SurfaceManager>(); surfaces.Process(json); });` |
| **Runtime model note** | Native .NET runtime inside `BlazorWebView` (not WebAssembly); no `@rendermode` directive needed |
| **AG-UI reminder** | One-line link to `§4` noting `ServiceLifetime.Scoped` for `AddA2UiAgUi(...)` across all Blazor hosts (including Hybrid) |
| **WPF / WinForms parity note** | Same `IServiceCollection` (`AddWpfBlazorWebView()` / `AddWindowsFormsBlazorWebView()` + `AddA2UiBlazor()`), `HostPage = "wwwroot\\index.html"`, and OS launcher swap |
| **Verification transparency** | Windows WebView2 smoke-tested; MacCatalyst/iOS/Android `WKWebView`/Android WebView, WPF, WinForms, `Launcher.Default.OpenAsync`, `TryDispatchAsync`, and subfolder `HostPage` failure noted as manual adopter checks |

**Validation rules** (`FR-005`, `FR-006`, `SC-002`):
- `MauiUrlLauncher` snippet enforces identical safety checks to `BlazorUrlLauncher` and avoids `CsWinRT1032` and `CA2007`.
- Existing Hello World Blazor/Avalonia/AG-UI snippets in `docs/getting-started.md` remain intact and verbatim synchronized where tested by `QuickstartSnippetTests`.

## 3. Custom URL Launcher Override

Represents the DI replacement contract allowing Hybrid hosts to route A2UI `openUrl` calls through the operating system browser instead of `BlazorUrlLauncher` (`window.open`).

| Member / Rule | Contract |
|---------------|----------|
| **Interface** | `Blazejewicz.A2Ui.Core.Rendering.IUrlLauncher` |
| **Default registration** | `services.TryAddScoped<IUrlLauncher>(sp => new BlazorUrlLauncher(sp.GetRequiredService<A2UiJsInterop>()))` in `AddA2UiBlazor()` |
| **Override mechanism** | Host calls `services.AddScoped<IUrlLauncher, MauiUrlLauncher>()` **before** `services.AddA2UiBlazor()` |
| **Safety guards** | Require `hasUserActivation == true`, `url.IsAbsoluteUri`, scheme in `{"http", "https", "mailto", "tel"}` (case-insensitive), and instance check `new MediaUrlPolicy(allowedSchemes).IsAllowed(url.AbsoluteUri, out Uri? safeUri)` |
| **Verification** | `AddA2UiBlazor_CustomIUrlLauncherRegisteredBefore_TakesPrecedenceOverDefault` and `A2UiSurface_OpenUrlButton_DispatchesToCustomIUrlLauncherInWebViewHostAsync` in `tests/A2Ui.Blazor.Tests/BlazorSecurityAndDiTests.cs` |

**Validation rules** (`FR-002`, `FR-010`, `SC-003`):
- Resolving `IUrlLauncher` with `ValidateScopes = true, ValidateOnBuild = true` returns the host's custom implementation when registered prior to `AddA2UiBlazor()`.
- Clicking an A2UI v1.0 `Button` with `"@call": "openUrl"` dispatches `OpenAsync` with `hasUserActivation == true` and the target URI to the custom implementation.

## 4. Synchronized Package & Site Copy

Represents the set of owned repository artifacts whose host-support wording must stay consistent.

| Artifact | Scope of Change | Automated Invariant / Check |
|----------|-----------------|-----------------------------|
| `src/A2Ui.Blazor/A2Ui.Blazor.csproj` | `<Description>` + `<PackageTags>$(PackageTags);blazor-hybrid;maui</PackageTags>` | `tools/pack.{ps1,sh}` `.nuspec` check; `ArchitectureInvariantTests.ProjectFiles_EnforceAotBrowserCpmAndLockStepBoundaries` |
| `src/A2Ui.Blazor/DependencyInjection/A2UiBlazorServiceCollectionExtensions.cs` | XML docs mentioning Blazor Hybrid + custom `IUrlLauncher` override | `Release` build with `GenerateDocumentationFile=true` and `TreatWarningsAsErrors=true` |
| `src/A2Ui.Blazor/Services/BlazorUrlLauncher.cs` | XML docs mentioning Hybrid hosts overriding `IUrlLauncher` before `AddA2UiBlazor()` | `Release` build with `GenerateDocumentationFile=true` and `TreatWarningsAsErrors=true` |
| `README.md` | Install table + link to Blazor Hybrid section in `docs/getting-started.md` | `Readme_DoesNotExceedMaximumLineCount` (`<= 140`), `LivingDocs_MatchBuildVersionsAndUpstreamUrls`, `OwnedMarkdownDocs_HaveValidRelativeLinks`, `QuickstartSnippetTests`, no-emoji scan |
| `src/PackageReadme.md` | Package table labels (`Status` column unchanged) | `PackageReadme_IsNuGetCommonMarkSafe`, `QuickstartSnippetTests`, no-emoji scan |
| `docs/getting-started.md` | Package table, `§2.4` Blazor Hybrid recipe, `§4` AG-UI lifetime wording | `LivingDocs_MatchBuildVersionsAndUpstreamUrls`, `OwnedMarkdownDocs_HaveValidRelativeLinks`, `QuickstartSnippetTests`, no-emoji scan |
| `docs/architecture.md` | 2x2 Renderer Host Matrix table | `OwnedMarkdownDocs_HaveValidRelativeLinks`, no-emoji scan |
| `site/index.html` | Blazor card copy + Quick-Start installation headings (zero layout/CSS edits) | `StaticHtmlPages_EnforceStrictMetaCspWithoutInlineScriptsOrStyles`, `GitHubPagesStaticSiteE2eTests` (`Layer=PagesStaticSite`), no-emoji scan |
| `AGENTS.md` | `§3` `A2Ui.Blazor` summary line | No-emoji scan; manual alignment check against `A2Ui.Blazor.csproj` |

**Non-modified boundaries** (`FR-011`, `FR-012`, `SC-004`, `SC-006`):
- Untouched: `src/A2Ui.AgUi/`, `src/A2Ui.Core/`, `src/A2Ui.Avalonia/`, `src/A2Ui.Composer*`, `A2Ui.slnx`, `A2Ui.Wasm.slnx`, `Directory.Build.*`, `Directory.Packages.props`, `.github/workflows/ci.yml`, `samples/`, `specification/`, `catalogs/basic/v1/`, `conformance/`.
