---
name: build-and-test
description: How to build, test, and format .NET projects in the A2UI repository. Use this when verifying or testing changes.
---

- See `../project-structure/SKILL.md` for project structure details.
- `A2Ui.slnx` contains **21 projects** (all targeting `net10.0` LTS, built and tested with the `.NET 11.0.101` SDK pinned in `global.json`): 8 `src/` libraries, 9 `tests/` projects (7 runnable + 2 shared non-test libraries), and 4 `samples/`.
- `A2Ui.Wasm.slnx` isolates the standalone WebAssembly Composer hosts (`A2Ui.Blazor.Composer.Host` on `net10.0`, `A2Ui.Avalonia.Composer.Host` on `net10.0-browser`, requiring `dotnet workload install wasm-tools-net10`) and `A2Ui.Wasm.E2E.Tests` (`net10.0`).

## Build, Test, and Format Commands

Run all commands from the repo root. Use `--tl:off` when building to avoid terminal flickering in agents.

```bash
# Single-command verification gates (format check, Release build, Tier 0/1 tests)
pwsh -File tools/verify.ps1                   # add -E2E and/or -Wasm as needed
bash tools/verify.sh                          # add --e2e and/or --wasm as needed

# Build all 21 projects in A2Ui.slnx
dotnet build A2Ui.slnx --configuration Release --tl:off

# Run browser-free tests across A2Ui.slnx (MTP via xUnit v3)
dotnet test A2Ui.slnx --configuration Release --no-build -- --filter-not-trait Category=E2E --ignore-exit-code 8

# Run Blazor browser E2E tests (Playwright + AxeCore; install Chromium once)
pwsh tests/A2Ui.Blazor.E2E.Tests/bin/Release/net10.0/playwright.ps1 install chromium
dotnet test tests/A2Ui.Blazor.E2E.Tests/A2Ui.Blazor.E2E.Tests.csproj --configuration Release --no-build -- --filter-trait Category=E2E

# Standalone WASM Composer hosts and multi-origin Playwright E2E (A2Ui.Wasm.slnx)
# Requires `dotnet workload install wasm-tools-net10` for A2Ui.Avalonia.Composer.Host
dotnet format A2Ui.Wasm.slnx --verify-no-changes
dotnet publish samples/A2Ui.Blazor.Composer.Host/A2Ui.Blazor.Composer.Host.csproj --configuration Release --tl:off
dotnet publish samples/A2Ui.Avalonia.Composer.Host/A2Ui.Avalonia.Composer.Host.csproj --configuration Release --tl:off
dotnet build tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj --configuration Release --tl:off
pwsh tests/A2Ui.Wasm.E2E.Tests/bin/Release/net10.0/playwright.ps1 install chromium
dotnet test tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj --configuration Release --no-build -- --filter-trait Category=E2E

# Format all C# files and verify code style / analyzer rules are clean
dotnet format A2Ui.slnx --verify-no-changes

# Format whitespace only across the solution
dotnet format whitespace A2Ui.slnx

# Build/test/format a specific project (preferred for isolated/internal changes)
dotnet build src/A2Ui.Avalonia/A2Ui.Avalonia.csproj --configuration Release --tl:off
dotnet test tests/A2Ui.Avalonia.Tests --configuration Release
dotnet format whitespace src/A2Ui.Avalonia/A2Ui.Avalonia.csproj

# Run a single test using MTP filter-query syntax (MTP flags follow `--`)
# Use /<assembly>/<namespace>/<class>/<method> path with `*` wildcards
dotnet test tests/A2Ui.Core.Tests --configuration Release -- --filter-query "/*/Blazejewicz.A2Ui.Core.Tests/DataModelTests/Apply_UpdateDataModel_SetsNestedPath"

# Run tests matching a pattern across the solution (suppress exit code 8 when a project has no matches)
dotnet test A2Ui.slnx --configuration Release --no-build -- --filter-query "/*/*/DataModelTests/*" --ignore-exit-code 8

# Run tests directly via dotnet run (MTP native command line, bypasses dotnet test)
dotnet run --project tests/A2Ui.Core.Tests --framework net10.0 --configuration Release

# Show MTP command line help for a test project
dotnet run --project tests/A2Ui.Core.Tests --framework net10.0 --configuration Release -- --help

# Run sample applications
dotnet run --project samples/A2Ui.Avalonia.Gallery/A2Ui.Avalonia.Gallery.csproj --configuration Release
dotnet run --project samples/A2Ui.Avalonia.Shell/A2Ui.Avalonia.Shell.csproj --configuration Release
dotnet run --project samples/A2Ui.Blazor.Gallery/A2Ui.Blazor.Gallery.csproj --configuration Release

# Pack NuGet packages (lock-step:a2ui train: committed -> artifacts/packages/, local -> artifacts/local-feed/)
bash tools/pack.sh
bash tools/pack.sh --local
```

## Speeding Up Builds and Testing

| Change type | What to do |
|-------------|------------|
| Isolated/Internal logic | Build only the affected project and its test project. Fix issues, then build the full solution and run all tests before committing. |
| Public API surface | Build the full solution and run all tests immediately. |

### Package Restore tip

`dotnet build` restores packages on each build, which can be slow.
Unless packages have changed, add `--no-restore` to skip this step:

```bash
dotnet build A2Ui.slnx --configuration Release --no-restore --tl:off
```

Remember to run `dotnet restore` after pulling changes, modifying project references, or building for the first time.

## Microsoft Testing Platform (MTP)

Tests use the [Microsoft Testing Platform](https://learn.microsoft.com/dotnet/core/testing/unit-testing-platform-intro) via xUnit v3 (`UseMicrosoftTestingPlatformRunner=true` and `TestingPlatformDotnetTestSupport=true` without a `dotnet.config`, so `dotnet test` uses the VSTest bridge). Key rules when invoking `dotnet test`:

- **`dotnet test A2Ui.slnx`** runs all test projects across the solution; when targeting an individual test project, pass the project path positionally (`dotnet test tests/<Project>`) rather than `--project`, and pass MTP flags (such as `--filter-query`, `--ignore-exit-code`, `--report-xunit-trx`) **after `--`**.
- **Test output** uses the MTP format (e.g., `Passed! - Failed: 0, Passed: 108, Skipped: 0`).
- **Test filtering** uses `--filter-query` with `/<assembly>/<namespace>/<class>/<method>` path syntax and `*` wildcards, not the VSTest `--filter "FullyQualifiedName~..."` syntax.
- **TRX reports** use `--report-xunit-trx` (after `--`) instead of `--logger trx`.
- **Running a test project directly** via `dotnet run --project <test-project>` bypasses `dotnet test` and runs the test executable with the MTP command line directly.
- **Exit code 8** means "no tests matched the filter" -- not a real failure. Use `--ignore-exit-code 8` (after `--`) when running filtered tests across the solution to suppress this.

## Project Map

| Source Project | Test Project | Description |
|----------------|-------------|-------------|
| `src/AgUi.Protocol/` | `tests/AgUi.Protocol.Tests/` | AG-UI event types, SSE parser, tool-call accumulator |
| `src/A2Ui.Core/` | `tests/A2Ui.Core.Tests/` | A2UI messages, adapters, `SurfaceManager`, `DataModel`, `FunctionRegistry` (14 Basic Catalog `v1` functions by default + 12 opt-in helpers), `RpcHandler`, `Core.Rendering` |
| `src/A2Ui.AgUi/` | `tests/A2Ui.AgUi.Tests/` | Framework-agnostic AG-UI event bridge (`AgentEventBridge` parameterized by `IUiDispatcher`) |
| `src/A2Ui.Avalonia/` | `tests/A2Ui.Avalonia.Tests/` | Avalonia 18 Basic Catalog controls (`CatalogRegistry`, `Controls/A2UiSurface.cs`), compiled `A2UiDefaultStyles`, `IA2UiImageLoader`, renderer |
| `src/A2Ui.Blazor/` | `tests/A2Ui.Blazor.Tests/`, `tests/A2Ui.Blazor.E2E.Tests/` | Blazor RCL with 18 Basic Catalog `v1` controls, CSP-safe ES module interop, bUnit and Playwright + AxeCore E2E tests |
| `src/A2Ui.Composer/` | `tests/A2Ui.Composer.Tests/` | Preview iframe bridge contract, `ComposerBridgeSession`, origin-checked JS transport (`0.1.0-preview.1`, outside `lock-step:a2ui`) |
| `src/A2Ui.Composer.Blazor/` | `tests/A2Ui.Composer.Tests/` | Preview Blazor `IJSRuntime` transport and `<A2UiComposerHost>` component |
| `src/A2Ui.Composer.Avalonia/` | `tests/A2Ui.Composer.Tests/` | Preview Avalonia WASM `[JSImport]` transport and `A2UiComposerHost` view |
| -- | `tests/A2Ui.Renderer.ContractTests/` | Shared cross-renderer contract and upstream E2E test library (`IsTestProject=false`) |
| -- | `tests/A2Ui.TestHelpers/` | Shared test utilities (`TestLoggerProvider`, `TestActivityListener`, `IsTestProject=false`) |
| `samples/A2Ui.Avalonia.Gallery/` | `tests/A2Ui.Avalonia.Tests/` (`GalleryParityTests`) | Offline spec-example replay harness (79 examples) |
| `samples/A2Ui.Avalonia.Shell/` | `tests/A2Ui.Avalonia.Tests/` (`ShellParityTests`) | A2A desktop Shell client |
| `samples/A2Ui.Blazor.Gallery/` & `.Client/` | `tests/A2Ui.Blazor.E2E.Tests/` | Blazor Web App gallery (`/server`, `/wasm`, `/auto`, `/wasm-stream`) |
| `samples/A2Ui.Blazor.Composer.Host/` | `tests/A2Ui.Wasm.E2E.Tests/` | Standalone static Blazor WASM host for A2UI Composer (`A2Ui.Wasm.slnx`) |
| `samples/A2Ui.Avalonia.Composer.Host/` | `tests/A2Ui.Wasm.E2E.Tests/` | Standalone static Avalonia WASM host for A2UI Composer (`net10.0-browser`, `A2Ui.Wasm.slnx`) |
