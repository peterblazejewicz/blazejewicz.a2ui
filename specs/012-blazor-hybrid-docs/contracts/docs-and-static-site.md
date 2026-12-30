# Contract: Documentation, Static Site, and Repository Invariants

**Feature**: `012-blazor-hybrid-docs` | **Date**: 2026-12-30 | **Spec**: [spec.md](../spec.md)

## 1. `README.md`

- Update the `## Installation` table labels (keeping `Version` column values synchronized with `0.8.0` / `0.2.0-preview.1`):
  - `Blazejewicz.A2Ui.Blazor` goal cell mentions Web & Blazor Hybrid (desktop/mobile) and links to `docs/getting-started.md` Blazor Hybrid section (e.g., anchor `#24-blazor-hybrid-maui-wpf-winforms`).
  - `Blazejewicz.A2Ui.Avalonia` goal cell mentions Desktop & WebAssembly.
- Keep introductory / "Why" wording aligned (no "web-only" / "desktop-only" phrasing).
- **Hard invariants**:
  - Total line count `<= 140` lines (`ArchitectureInvariantTests.Readme_DoesNotExceedMaximumLineCount`).
  - Hello World Blazor and Avalonia fenced code blocks remain **verbatim unchanged** (`QuickstartSnippetTests`).
  - Zero decorative emojis; all relative links resolve.

## 2. `src/PackageReadme.md`

- Update the `## Packages` table goal labels:
  - `Blazejewicz.A2Ui.Blazor` mentions Web & Blazor Hybrid (MAUI, WPF, WinForms).
  - `Blazejewicz.A2Ui.Avalonia` mentions Desktop & WebAssembly.
- Preserve the version-agnostic `Status` column (`Pre-1.0` / `Preview`).
- **Hard invariants**:
  - Valid NuGet CommonMark (`ArchitectureInvariantTests.PackageReadme_IsNuGetCommonMarkSafe`): zero raw HTML, zero HTML comments, zero Mermaid fences, zero relative links (absolute GitHub/trusted-host URLs only).
  - Hello World Blazor and Avalonia fenced code blocks remain **verbatim unchanged** (`QuickstartSnippetTests`).
  - Zero decorative emojis.

## 3. `docs/getting-started.md`

1. **Section 1 package table**: Align labels with Web & Blazor Hybrid / Desktop & WebAssembly; keep `Version` column live (`0.8.0` / `0.2.0-preview.1`).
2. **New subsection `### 2.4 Blazor Hybrid (MAUI, WPF, WinForms)`**:
   - Single-package note: install `Blazejewicz.A2Ui.Blazor` only (no separate Hybrid or WASM-only package; distinct from preview `Blazejewicz.A2Ui.Composer.Blazor` iframe bridge).
   - Runtime clarification: Blazor Hybrid runs natively on the desktop/mobile .NET runtime inside `BlazorWebView` (not WebAssembly), so `@rendermode` is not required and surfaces are interactive out of the box.
   - `HostPage` root requirement (Microsoft Learn): keep `BlazorWebView.HostPage` at `wwwroot/index.html` (web root), because subfolder host pages cannot resolve `_content/Blazejewicz.A2Ui.Blazor/...` RCL static assets.
   - Minimal `wwwroot/index.html` link snippet for `_content/Blazejewicz.A2Ui.Blazor/css/a2ui-default.css` and optional `data-a2ui-theme="light"` on `<html>`.
   - Concise `MauiProgram.cs` registration snippet showing custom `IUrlLauncher` registered **before** `builder.Services.AddA2UiBlazor()`.
   - Concise `MauiUrlLauncher : IUrlLauncher` snippet preserving `hasUserActivation`, `url.IsAbsoluteUri`, `(string[])["http", "https", "mailto", "tel"]` scheme allowlist (no `CsWinRT1032`), instance `new MediaUrlPolicy(...).IsAllowed(...)`, and delegating to `Microsoft.Maui.ApplicationModel.Launcher.Default.OpenAsync` with `.ConfigureAwait(false)` (no `CA2007`).
   - Brief `blazorWebView.TryDispatchAsync(sp => ...)` snippet (Microsoft Learn) for pushing A2UI JSON messages from native desktop/mobile UI into scoped `SurfaceManager`.
   - One-line reminder linking to Section 4 noting `AddA2UiAgUi(..., lifetime: ServiceLifetime.Scoped)` matches `AddA2UiBlazor()`'s scoped services under development scope validation.
   - Brief note for WPF and WinForms `BlazorWebView` hosts (same `IServiceCollection` pattern with `AddWpfBlazorWebView()` / `AddWindowsFormsBlazorWebView()` + `AddA2UiBlazor()`, `HostPage = "wwwroot\\index.html"`, and swapping in the host's OS browser launcher).
   - Verification note: Windows MAUI WebView2 was smoke-tested locally; macOS MacCatalyst/iOS `WKWebView`, Android `android.webkit.WebView`, WPF, WinForms, invoking the external OS browser via `Launcher.Default.OpenAsync`, `TryDispatchAsync`, and subfolder `HostPage` asset failure remain manual verification by host adopters.
3. **Section 4 AG-UI streaming lifetime wording**:
   - Clarify that `ServiceLifetime.Scoped` is required for **all** Blazor hosts (`Server`, `WebAssembly`, `Auto`, and `Blazor Hybrid`) to match `AddA2UiBlazor()`'s scoped `SurfaceManager` and `IUiDispatcher` under development scope validation (avoiding a captive dependency from `AddA2UiAgUi()`'s default `ServiceLifetime.Singleton` used with `AddA2UiAvalonia()`).
   - Update only the prose and inline comment around `lifetime:` in Section 4; do **not** touch `src/A2Ui.AgUi/`.
4. **Hard invariants**:
   - Existing Blazor (`§2.2`), Avalonia (`§3.2`, `§3.3`), and interactive event form snippets remain intact and verbatim synchronized where tested by `QuickstartSnippetTests`.
   - Anchor `#24-blazor-hybrid-maui-wpf-winforms` matches GitHub's heading slug for `### 2.4 Blazor Hybrid (MAUI, WPF, WinForms)`.

## 4. `docs/architecture.md`

- Add a concise 2x2 **Renderer Host Matrix** table mapping `Blazejewicz.A2Ui.Blazor` and `Blazejewicz.A2Ui.Avalonia` across Web and Desktop/Mobile targets, clarifying that Blazor Hybrid runs natively on the host .NET runtime inside `BlazorWebView` (not WebAssembly) and linking to `getting-started.md#24-blazor-hybrid-maui-wpf-winforms`.
- Keep zero decorative emojis and valid relative links.

## 5. `site/index.html`

- Update **Blazor card copy** and **Quick-Start installation headings** only:
  - Mention Blazor Hybrid desktop/mobile reuse via `BlazorWebView` (distinct from the live WebAssembly demo card) on the Blazor card.
  - Update Quick-Start headings from `Web UI — Blazor` / `Desktop UI — Avalonia` to reflect Web & Blazor Hybrid / Desktop & WebAssembly while preserving the exact substring `"Core included transitively"` verified by `GitHubPagesStaticSiteE2eTests`.
- **Hard invariants** (zero layout or CSS changes):
  - Exact `<meta http-equiv="Content-Security-Policy" content="default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:" />`.
  - Zero `<script>`, zero `<style>`, zero inline `style=` attributes.
  - Preserve all required deep links, relative links, GitHub doc links, all 4 `./images/*.png` elements, and all 11 required body text tokens asserted in `tests/A2Ui.Wasm.E2E.Tests/Suites/GitHubPagesStaticSiteE2eTests.cs` (`VerifyLandingPageAsync`).
  - Zero modifications to `site/css/site.css`.

## 6. `AGENTS.md` §3

- Update the `A2Ui.Blazor/` summary line in `AGENTS.md` `§3` to include Blazor Hybrid (`MAUI`, `WPF`, `WinForms`) consistently with `src/A2Ui.Blazor/A2Ui.Blazor.csproj`.
- Leave project counts, inventories, engineering standards, and SpecKit rules unchanged.

## 7. Lean-Repo & Upstream Boundaries

- Zero new files under `src/` or `samples/`.
- Zero changes to `src/A2Ui.AgUi/`, `A2Ui.slnx`, `A2Ui.Wasm.slnx`, `Directory.Build.props`, `Directory.Build.targets`, `Directory.Packages.props`, `.github/workflows/ci.yml`, `specification/`, `catalogs/basic/v1/`, or `conformance/`.
