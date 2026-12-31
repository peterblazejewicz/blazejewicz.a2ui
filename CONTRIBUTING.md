# Contributing to Blazejewicz.A2Ui

Thank you for contributing to `Blazejewicz.A2Ui`. This guide covers local prerequisites, verification gates, your first change, repository layout, where components live, tooling, and pull request expectations.

For consumer installation and usage, start with [`README.md`](README.md) and [`docs/getting-started.md`](docs/getting-started.md).

---

## 1. Prerequisites

| Tool | Required For | Version / Notes |
|---|---|---|
| .NET SDK | Building & testing `A2Ui.slnx` | `11.0.101` (pinned in `global.json`; outputs `net10.0` LTS exclusively) |
| .NET 10 runtime | Running `net10.0` tests & sample apps | `.NET 10` runtime + `ASP.NET Core 10` runtime (or install the `.NET 10` SDK alongside `.NET 11`) |
| Shell | Running helper scripts | PowerShell 7+ (`pwsh`), Windows PowerShell 5.1+ (`powershell`), or Bash (macOS / Linux) |
| `wasm-tools-net10` | `A2Ui.Wasm.slnx` / `A2Ui.Avalonia.Composer.Host` | Optional: `dotnet workload install wasm-tools-net10` |
| Node.js + Corepack | Local real A2UI Composer & Pages Composer bundling | Optional: Node `24` (pinned in `.nvmrc`) |
| Playwright Chromium | Tier 2/3 real-browser E2E tests | Optional: install once per test project (see below) |

All core builds, `tools/A2Ui.TokenGen`, and Tier 0/1 tests require zero Node.js dependency and zero network access after restore.

---

## 2. Quick Verification (Run First)

Use the single-command verification gate from the repository root:

```powershell
# PowerShell 7+ (pwsh)
pwsh -NoProfile -File tools/verify.ps1

# Windows PowerShell 5.1+
powershell -NoProfile -File tools/verify.ps1

# Optional flags: -Visual (Avalonia Skia), -E2E (Blazor Playwright), -Wasm (WASM hosts & Tier 3 E2E)
pwsh -NoProfile -File tools/verify.ps1 -E2E -Visual -Wasm
```

```bash
# Bash (macOS / Linux)
bash tools/verify.sh

# Optional flags: --visual, --e2e, --wasm
bash tools/verify.sh --e2e --visual --wasm
```

`verify.{ps1,sh}` runs:

1. `dotnet format A2Ui.slnx --verify-no-changes`
2. `dotnet build A2Ui.slnx --configuration Release --tl:off` (enforces `TreatWarningsAsErrors=true`, `EnforceCodeStyleInBuild=true`, and XML docs on all 8 `src/` libraries)
3. Tier 0 + Tier 1 browser-free tests (`--filter-not-trait Category=E2E --filter-not-trait Category=Visual --ignore-exit-code 8`)
4. Optional Tier 2 Avalonia Skia visual tests (`-Visual` / `--visual`)
5. Optional Tier 2 Blazor Playwright E2E tests (`-E2E` / `--e2e`)
6. Optional `A2Ui.Wasm.slnx` format check, trimmed WASM Composer host publishes, and Tier 3 multi-origin Playwright E2E tests (`-Wasm` / `--wasm`, excluding `Layer=PagesStaticSite`; see [`docs/composer-dx.md`](docs/composer-dx.md) for local Pages static-site assembly and `Layer=PagesStaticSite` smoke checks)

> **Expected output note:** During a passing Tier 0/1 run, lines reading `Failed! - Failed: 0, Passed: 0, Skipped: 0, Total: 0` for `A2Ui.Blazor.E2E.Tests.dll` and `A2Ui.Avalonia.VisualTests.dll` are normal. Those projects contain only Tier 2 tests excluded by `--filter-not-trait`, and `--ignore-exit-code 8` accepts zero-test runs as success.

### Test Tiers 0–3

| Tier | Scope | How to Run |
|---|---|---|
| **Tier 0** | Fast offline unit, protocol, token, and architecture/doc-hygiene invariant tests | Included in `tools/verify.{ps1,sh}` |
| **Tier 1** | Browser-free renderer tests (bUnit, Avalonia headless, cross-renderer contract suites) | Included in `tools/verify.{ps1,sh}` |
| **Tier 2** | Real-Skia Avalonia visual tests (`Category=Visual`) & Playwright Blazor E2E (`Category=E2E`) | Pass `-Visual` / `--visual` and/or `-E2E` / `--e2e` |
| **Tier 3** | Trimmed WASM Composer publishes & multi-origin Playwright E2E (plus optional `Layer=PagesStaticSite`) | Pass `-Wasm` / `--wasm` (or see [`docs/composer-dx.md`](docs/composer-dx.md)) |

Install Playwright Chromium once before running `-E2E` or `-Wasm` for the first time:

```powershell
# PowerShell (pwsh)
pwsh tests/A2Ui.Blazor.E2E.Tests/bin/Release/net10.0/playwright.ps1 install chromium
pwsh tests/A2Ui.Wasm.E2E.Tests/bin/Release/net10.0/playwright.ps1 install chromium
```

```bash
# Bash (requires pwsh on PATH)
pwsh tests/A2Ui.Blazor.E2E.Tests/bin/Release/net10.0/playwright.ps1 install chromium
pwsh tests/A2Ui.Wasm.E2E.Tests/bin/Release/net10.0/playwright.ps1 install chromium
```

---

## 3. Your First Change

1. **Fork and branch** from `main` (e.g., `git checkout -b fix/my-change`).
2. **Run a sample app** to explore changes interactively:

```powershell
dotnet run --project samples/A2Ui.Blazor.Gallery/A2Ui.Blazor.Gallery.csproj
# Or desktop:
dotnet run --project samples/A2Ui.Avalonia.Gallery/A2Ui.Avalonia.Gallery.csproj
```

3. **Run a single test class** using Microsoft Testing Platform (MTP) `--filter-query` syntax after `--`:

```powershell
dotnet test tests/A2Ui.Blazor.Tests -- --filter-query "/*/*/BlazorControlCompositionTests/*"
```

> **Warning:** Do **not** use the legacy VSTest `--filter` flag on this repository. MTP silently ignores `--filter` and runs the entire test assembly instead.

4. **Update `CHANGELOG.md`?** Maintainers maintain `CHANGELOG.md` release entries (starting with a 2–3 sentence plain-language summary, breaking changes first). Mention any user-visible or breaking behavior clearly in your pull request description; you do not need to bump package versions in feature PRs.

---

## 4. Repository Map & Where Things Live

Live project inventories and counts are owned exclusively by [`A2Ui.slnx`](A2Ui.slnx) and [`A2Ui.Wasm.slnx`](A2Ui.Wasm.slnx).

* `src/` — Packable, NativeAOT-compatible `net10.0` library packages (`lock-step:a2ui` train plus preview `A2Ui.Composer*` bridge packages).
* `samples/` — Desktop and web sample apps, shared corpus/snippet library, custom catalog dogfood sample, and standalone WASM Composer hosts.
* `tests/` — Tier 0/1 unit and contract suites, Avalonia Skia visual tests, Playwright E2E suites, and shared non-test helpers.
* `tools/` — Cross-platform verification, packaging, token generation, visual diff/framing, local Composer proxy, and Pages assembly tooling.
* `docs/` — Architecture reference, onboarding tutorial, theming, custom catalogs, Composer DX, and visual QA guides.
* `specs/`, `.specify/`, `.agents/` — Maintainer planning artifacts, SpecKit configuration, and agent workflow tooling (human contributors do not need to edit or run these).
* `specification/`, `catalogs/basic/v1/`, `conformance/` — Read-only upstream A2UI reference schemas, catalogs, and conformance suites (never edit directly).

### Where Things Live (Basic Catalog Components)

| Layer | Location | Notes |
|---|---|---|
| Core component models | `src/A2Ui.Core/Components/` | `*Component.cs` (e.g., `ButtonComponent.cs`, `TextFieldComponent.cs`, `DateTimeInputComponent.cs`) |
| Blazor controls | `src/A2Ui.Blazor/Components/Catalog/` | One `A2Ui*.razor` file per Basic Catalog `v1` control (e.g., `A2UiButton.razor`, `A2UiTextField.razor`) |
| Avalonia catalog entries | `src/A2Ui.Avalonia/Catalog/Entries/` | Grouped entry files (`TextCatalogEntry.cs`, `ButtonCatalogEntry.cs`, `DisplayCatalogEntries.cs`, `LayoutCatalogEntries.cs`, `InputCatalogEntries.cs`, `InteractiveCatalogEntries.cs`, `MediaCatalogEntries.cs`) |
| Shared behavior contract tests | `tests/A2Ui.Renderer.ContractTests/Suites/` | `BasicControlsContractSuite.cs` & `BasicCatalogBehavioralParityContractSuite.cs` (plus `../Behaviors/basic-catalog-behaviors.json`) |

---

## 5. `tools/` Script Index

| Tool / Script | Purpose |
|---|---|
| `tools/verify.{ps1,sh}` | Single-command verification gate (format, Release build, Tier 0/1, optional `-Visual`/`-E2E`/`-Wasm`). |
| `tools/pack.{ps1,sh}` | Packs the 5 `lock-step:a2ui` packages with `.nuspec` train/pin checks (`-Local`/`--local` for `artifacts/local-feed`). |
| `tools/visual-diff.{ps1,sh}` | Cached same-OS before/after visual diff wrapper using a warm git worktree under `.visual-cache/`. |
| `tools/assemble-pages.{ps1,sh}` | Assembles the static GitHub Pages showcase bundle (`_site/`): inserts the shared header (with the build version) and the Composer site bar, copies `site/css/`, `site/fonts/`, `site/images/`, and the tab icon, and locks origin allowlists. |
| `tools/A2Ui.TokenGen/` | Zero-dependency pure-.NET DTCG `2025.10` token generator (`--check`, `--watch`, `--root`). |
| `tools/A2Ui.VisualDiff/` | Pure-.NET SkiaSharp PNG pixel-diff CLI, HTML report generator, and `frame` subcommand. |
| `tools/composer-dev.mjs` | Single-origin local dev proxy for previewing both renderers in pinned `a2ui-project/composer` (Node `24`). |
| `tools/verify-real-composer.mjs` | Layer 4 headless Chromium verification against pinned upstream `a2ui-project/composer` (Node `24`). |
| `tools/verify-behavioral-parity.mjs` | Layer 4 blind behavioral parity check comparing Angular `ng-basic-catalog` with published WASM hosts (Node `24`). |

**Optional git hook:** Enable `.githooks/pre-commit` per clone with `git config core.hooksPath .githooks` to block commits when a staged build input also has unstaged working-tree edits.

---

## 6. Visual QA & Showcase Screenshots

Unused-token allowlists, two-suite blind behavioral parity, the 10-scenario `ThemeShowcaseMatrix`, isolated Avalonia Skia visual tests, cached `visual-diff.{ps1,sh}` commands, and regenerating the 4 curated PNGs under `site/images/` live in [`docs/visual-qa.md`](docs/visual-qa.md).

---

## 7. Engineering Standards & Pull Requests

**Human contributors vs. AI agents:** Human contributors do **not** need SpecKit, `.agents/skills/`, subagent reviews, or the automated commit workflow described in [`AGENTS.md`](AGENTS.md) (those apply to maintainer AI-agent sessions).

Rules that apply to all pull requests:

* Pass `tools/verify.{ps1,sh}` (zero warnings in `Release`, clean `dotnet format`, XML docs on all `src/` libraries; add `-Visual`, `-E2E`, and/or `-Wasm` for touched layers).
* Declare all NuGet package versions in `Directory.Packages.props` (Central Package Management).
* Preserve strict Blazor CSP (zero `MarkupString`, zero inline `style="..."` attributes) and NativeAOT/browser portability.
* Do not edit read-only upstream trees (`specification/`, `catalogs/basic/v1/`, `conformance/`) or root `LICENSE`.
* Avoid decorative emojis in owned docs/comments and avoid referencing internal planning IDs (`FR-nnn`, `SC-nnn`, `US<n>`, `T001`, `plan.md`, `tasks.md`) in C#, Razor, or JS comments.
* Follow [`.specify/memory/constitution.md`](.specify/memory/constitution.md) for package train boundaries (`lock-step:a2ui` vs. independent preview Composer packages).
