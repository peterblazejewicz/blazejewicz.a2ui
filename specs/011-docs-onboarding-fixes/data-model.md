# Data Model: Documentation Onboarding Fixes and Playground Polish

**Feature**: `011-docs-onboarding-fixes` | **Date**: 2026-12-30 | **Spec**: [spec.md](spec.md)

This feature introduces no wire-protocol DTOs or database tables. The four entities below model the synchronized documentation artifacts, packaging configuration, Playground launch state machine, and contributor documentation split.

## 1. Quick-Start Snippet Pair

Represents the canonical minimal-host examples for Avalonia (desktop) and Blazor (web).

| Field | Type / Format | Constraints |
|---|---|---|
| `BlazorQuickstartCSharp` | Fenced `csharp` block | Contains `builder.Services.AddA2UiBlazor();`; identical in `GalleryHostCodeSamples`, `README.md`, `docs/getting-started.md`, and `src/PackageReadme.md`. |
| `BlazorQuickstartRazor` | Fenced `razor` block | Uses braced guard `if (Surfaces.GetSurface("hello") is not null) { return; }`; identical across all 4 locations and `tests/A2Ui.Blazor.Tests/Fixtures/Quickstart/HelloQuickstartPage.razor`. |
| `AvaloniaQuickstartAxaml` | Fenced `xml` block | Root `<Window>` declaring `xmlns:a2ui="using:Blazejewicz.A2Ui.Avalonia.Controls"`, `x:Class="MyApp.MainWindow"`, and `<a2ui:A2UiSurface SurfaceId="hello" />`; identical across all 4 locations and `tests/A2Ui.Avalonia.Tests/Fixtures/Quickstart/MainWindow.axaml`. |
| `AvaloniaQuickstartCSharp` | Fenced `csharp` block | Complete `MyApp.MainWindow` class calling `A2UiSurface.SetHostServices(this, hostServices)`; zero unused `using` directives; identical across all 4 locations and `tests/A2Ui.Avalonia.Tests/Fixtures/Quickstart/MainWindow.axaml.cs`. |

**Validation rules**:
- `AvaloniaQuickstartAxaml` and `AvaloniaQuickstartCSharp` must compile as real Avalonia XAML/C# in `A2Ui.Avalonia.Tests` and render `"Hello A2UI!"`.
- `BlazorQuickstartRazor` must compile as a real Razor component in `A2Ui.Blazor.Tests` and pass render -> dispose -> re-render without throwing.
- `GallerySharedServicesTests.GalleryHostCodeSamples_ProvidesNonEmptyBlazorAndAvaloniaSnippets` continues to pass (`AddA2UiBlazor`, `AddA2UiAvalonia`, `A2UiSurface`).

## 2. Local Package Feed Configuration

Represents the two-source NuGet configuration used for clean-cache local package installation.

| Field | Value / Format | Constraints |
|---|---|---|
| `Sources[0]` | `key="nuget.org"`, `value="https://api.nuget.org/v3/index.json"` | Resolves external transitive packages (`Avalonia`, `AGUI.Abstractions`, `Microsoft.Extensions.*`, `Microsoft.AspNetCore.Components.Web`). |
| `Sources[1]` | `key="a2ui-local"`, `value="<PATH-TO-REPO>/artifacts/local-feed"` | Resolves locally packed `Blazejewicz.A2Ui.*` and `Blazejewicz.AgUi.*` `.nupkg` artifacts. |
| `InstallCommand` | `dotnet add package <id> --version <version>` | Must omit `--source` so `nuget.config` governs both sources. |
| `PackStdout` | `<id> <version>` lines (one per package) | Machine-readable `stdout` contract of `tools/pack.ps1` and `tools/pack.sh`; unchanged. |

**Validation rules**:
- Documented identically across `docs/getting-started.md`, `site/index.html`, `tools/pack.ps1` (`Write-Diag` stderr), and `tools/pack.sh` (`echo` stderr).
- Preserves all 11 landing-page body tokens verified by `GitHubPagesStaticSiteE2eTests.VerifyLandingPageAsync`.

## 3. Playground Launch State

Represents the initial UI state of `GalleryWorkspace.razor` for both the standalone Playground (`IsStandalonePlayground = true`) and the hosted multi-mode Blazor Gallery (`IsStandalonePlayground = false`).

| Field | Type | Description |
|---|---|---|
| `IsStandalonePlayground` | `bool` | Controls `<h1>`: `"A2UI Blazor Playground"` when `true`, `"A2UI Blazor Gallery"` when `false`. |
| `_examples` | `IReadOnlyList<GalleryExampleItem>` | Loaded synchronously from `PersistentComponentState` (hosted routes) or asynchronously via `HttpGalleryExampleSource` (standalone Playground). |
| `_isCustomPayloadActive` | `bool` | Set to `true` after a valid `#payload=` link (or Live JSON / Kitchen Sink / Custom Catalog) renders. |
| `_payloadError` | `string?` | Set when `#payload=` decoding or JSON validation fails (malformed, invalid, or `> 64 KiB`). |
| `initial` | `GalleryExampleItem?` | Resolved via persisted key, then `"v1_0/basic/login-form.json"`, then `_examples.FirstOrDefault()`. |

**State transitions**:

```text
Initial Render (examples still loading on standalone Playground)
  ├── OnAfterRenderAsync reads URL hash with "#payload="
  │     ├── Valid payload   -> _isCustomPayloadActive = true, _payloadError = null, surface rendered
  │     └── Invalid/oversized -> _isCustomPayloadActive = false, _payloadError = <message>
  └── ExampleSource.LoadAsync() finishes
        ├── If _isCustomPayloadActive == true  -> DO NOT call SelectExample(initial); keep custom surface
        ├── If _payloadError != null           -> DO NOT call SelectExample(initial); keep error banner
        └── Otherwise                          -> SelectExample(initial) ("Login Form" / "Welcome back")
```

**Validation rules**:
- `GalleryCorpusLoader.DeriveTitleFromFilename` remains unchanged.
- Hosted `/server`, `/wasm`, `/auto` routes and standalone `/playground/` all default to `v1_0/basic/login-form.json` when no `#payload=` fragment is present.

## 4. Contributor Onboarding Reference

Represents the split between human contributor documentation and maintainer visual QA procedures.

| Artifact | Audience | Owns | Cross-Links |
|---|---|---|---|
| `CONTRIBUTING.md` | Human contributors | Prerequisites (`.NET 11.0.101` SDK + `.NET 10` runtime + ASP.NET Core 10 runtime), `tools/verify.{ps1,sh}`, human vs. agent rules separation, repo map (incl. `specs/`, `.specify/`, `.agents/`), "Your first change", "Where things live" table, `"Failed! - Total: 0"` note, Test Tiers 0–3 glossary, `tools/` index | Links to `docs/visual-qa.md` and `AGENTS.md` |
| `docs/visual-qa.md` | Maintainers & UI contributors | Visual QA pipeline, unused-token allowlists, two-suite blind behavioral parity, `ThemeShowcaseMatrix`, Skia visual tests, `visual-diff.{ps1,sh}`, screenshot regeneration recipe (extracted from `CONTRIBUTING.md` §§5–6) | Linked from `CONTRIBUTING.md`, `docs/theming.md`, `README.md`, and `AGENTS.md` §3 |

**Validation rules**:
- Zero broken relative links (enforced by `ArchitectureInvariantTests.OwnedMarkdownDocs_HaveValidRelativeLinks`).
- `docs/visual-qa.md` is automatically scanned by `ArchitectureInvariantTests.EnumerateOwnedLivingDocs` (no decorative emojis, no stale `github.com/google/A2UI`, valid relative links).
