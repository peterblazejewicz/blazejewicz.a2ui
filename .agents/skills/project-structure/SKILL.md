---
name: project-structure
description: Explains the project structure of the A2UI .NET / Avalonia / Blazor solution. Use when navigating or exploring the codebase.
---

# A2UI .NET / Avalonia / Blazor Project Structure

```
A2UI/                               <- repo root
+-- A2Ui.slnx                       <- main solution file (21 projects)
+-- A2Ui.Wasm.slnx                  <- isolated WASM Composer hosts & E2E solution
+-- Directory.Build.props            <- shared MSBuild (Nullable, TreatWarningsAsErrors, VersionPrefix)
+-- Directory.Build.targets          <- lock-step:<train> tagging and exact [version] intra-repo pins
+-- Directory.Packages.props         <- central package management
+-- global.json                      <- .NET SDK pin (11.0.101, outputs net10.0)
+-- AGENTS.md                        <- authoritative repository guide
+-- CHANGELOG.md                     <- release changelog
+-- README.md                        <- architecture, catalog overview, and quickstart
+-- TELEMETRY.md                     <- ActivitySource and LoggerMessage observability guide
+-- tools/pack.sh                    <- committed and --local NuGet packaging script (lock-step:a2ui)
+-- tools/verify.ps1, verify.sh      <- single-command format, build, and test verification gates
+-- .githooks/pre-commit             <- opt-in staged-copy check (`git config core.hooksPath .githooks`)
+-- .mcp.json                        <- project-scoped MCP server definitions
+-- .specify/                        <- SpecKit constitution, hooks, overrides, bug triage
+-- specs/                           <- per-feature SDD specs, plans, and task lists
+-- .agents/skills/                  <- project-scoped agent skills (incl. spec-fact-check)
+-- .claude/skills/                  <- speckit-* workflow skills and thin wrappers for .agents/skills/
|
+-- src/                             <- Library projects (all <IsAotCompatible>true</IsAotCompatible>, browser platform enabled)
|   +-- A2Ui.Core/                   <- A2UI messages, validation, SurfaceManager, DataModel, FunctionRegistry (14 Basic v1 + 12 opt-in), RpcHandler, Core.Rendering
|   +-- AgUi.Protocol/               <- AG-UI event types, SSE parser, tool-call accumulator
|   +-- A2Ui.AgUi/                   <- Framework-agnostic AG-UI event bridge (AgentEventBridge over IUiDispatcher)
|   +-- A2Ui.Avalonia/               <- Avalonia renderer (18 controls, Controls/A2UiSurface.cs, A2UiDefaultStyles, IA2UiImageLoader)
|   +-- A2Ui.Blazor/                 <- Blazor RCL (18 controls, CSP-safe a2ui-interop.js, @layer a2ui CSS)
|   +-- A2Ui.Composer/               <- Preview A2UI Composer bridge contract, session, origin-checked JS transport
|   +-- A2Ui.Composer.Blazor/        <- Preview Blazor IJSRuntime transport and <A2UiComposerHost>
|   +-- A2Ui.Composer.Avalonia/      <- Preview Avalonia WASM [JSImport] transport and A2UiComposerHost
|
+-- tests/                           <- Test projects and shared test libraries
|   +-- A2Ui.Core.Tests/             <- Core unit + telemetry tests
|   +-- AgUi.Protocol.Tests/         <- Protocol unit tests
|   +-- A2Ui.AgUi.Tests/             <- AgentEventBridge unit + telemetry tests
|   +-- A2Ui.Avalonia.Tests/         <- Headless UI tests + spec example integration tests
|   +-- A2Ui.Blazor.Tests/           <- bUnit component, security, DI, reactivity, and contract tests
|   +-- A2Ui.Composer.Tests/         <- Unit, bUnit, and headless Avalonia tests for Composer bridge packages
|   +-- A2Ui.Blazor.E2E.Tests/       <- Tier 2 Playwright + AxeCore E2E tests
|   +-- A2Ui.Wasm.E2E.Tests/         <- Multi-origin Playwright E2E tests for WASM Composer hosts (A2Ui.Wasm.slnx)
|   +-- A2Ui.Renderer.ContractTests/ <- Shared cross-renderer contract and upstream E2E library (IsTestProject=false)
|   +-- A2Ui.TestHelpers/            <- Shared TestLoggerProvider + TestActivityListener (IsTestProject=false)
|
+-- samples/                         <- Desktop and web sample apps
|   +-- A2Ui.Avalonia.Gallery/       <- Offline spec-example replay harness (79 examples)
|   +-- A2Ui.Avalonia.Shell/         <- A2A desktop client
|   +-- A2Ui.Blazor.Gallery/         <- Blazor Web App gallery host (/server, /wasm, /auto, /wasm-stream)
|   +-- A2Ui.Blazor.Gallery.Client/  <- Blazor WebAssembly client project for A2Ui.Blazor.Gallery
|   +-- A2Ui.Blazor.Composer.Host/   <- Standalone static Blazor WASM host for A2UI Composer (A2Ui.Wasm.slnx)
|   +-- A2Ui.Avalonia.Composer.Host/ <- Standalone static Avalonia WASM host (net10.0-browser, A2Ui.Wasm.slnx)
|
+-- site/                            <- GitHub Pages site: index.html, header.html and composer-bar.html (inserted at assembly), css/ (site-shared.css: fonts, colours, header), fonts/, images/, favicon.svg
|
+-- specification/                   <- Protocol specs (read-only reference)
|   +-- v0_9/                        <- v0.9 specification
|   +-- v0_9_1/                      <- v0.9.1 specification
|   +-- v1_0/                        <- v1.0 specification
+-- catalogs/basic/v1/               <- v1.0 Basic Catalog specification and golden examples
+-- conformance/                     <- Conformance schema and suites (read-only reference)
    +-- core/                        <- Core protocol conformance test suites
    +-- e2e/                         <- End-to-end conformance scenarios
    +-- adapter/                     <- Adapter conformance suites (markdown_subset.yaml)
```

## Main Folders

| Folder | Contents |
|--------|----------|
| `src/` | 5 `lock-step:a2ui` library packages (`Blazejewicz.A2Ui.Core`, `Blazejewicz.AgUi.Protocol`, `Blazejewicz.A2Ui.AgUi`, `Blazejewicz.A2Ui.Avalonia`, `Blazejewicz.A2Ui.Blazor`) and 3 preview Composer bridge packages (`Blazejewicz.A2Ui.Composer`, `Blazejewicz.A2Ui.Composer.Blazor`, `Blazejewicz.A2Ui.Composer.Avalonia`) |
| `tests/` | 7 runnable test projects in `A2Ui.slnx`, `A2Ui.Wasm.E2E.Tests` in `A2Ui.Wasm.slnx`, and 2 shared non-test libraries (`A2Ui.Renderer.ContractTests`, `A2Ui.TestHelpers`) |
| `samples/` | Desktop samples (`A2Ui.Avalonia.Gallery`, `A2Ui.Avalonia.Shell`), Blazor Web App gallery (`A2Ui.Blazor.Gallery`, `A2Ui.Blazor.Gallery.Client`), and standalone WASM Composer hosts (`A2Ui.Blazor.Composer.Host`, `A2Ui.Avalonia.Composer.Host` in `A2Ui.Wasm.slnx`) |
| `specification/` | Authoritative protocol specs and JSON schemas (`v0_9`, `v0_9_1`, `v1_0`) |
| `catalogs/basic/v1/` | Authoritative `v1.0` Basic Catalog schemas and golden examples |
| `conformance/` | Core, E2E, and adapter conformance test fixtures |
| `.specify/` | SpecKit (`v1.5.0`) constitution, hooks (`.specify/extensions.yml`), template overrides, and bug triage (`.specify/bugs/`) |
| `specs/` | Per-feature Spec-Driven Development artifacts (`spec.md`, `plan.md`, `tasks.md`, etc.) |
