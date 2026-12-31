# Blazejewicz.A2Ui Constitution

This constitution defines the non-negotiable architecture, security, testing, and workflow
invariants for `Blazejewicz.A2Ui`. Repository layout, package inventories, and canonical
commands live in [AGENTS.md](../../AGENTS.md) and [TELEMETRY.md](../../TELEMETRY.md).

## Core Principles

### I. Upstream Protocol Authority (NON-NEGOTIABLE)

- `specification/v0_9_1/`, `specification/v1_0/`, `catalogs/basic/v1/`, and `conformance/`
  (`core/`, `e2e/`, `adapter/markdown_subset.yaml`) are read-only upstream authorities.
- Protocol DTOs, `IVersionAdapter` normalization (`v0.9`, `v0.9.1`, `v1.0`), validation rules,
  and Basic Catalog `v1` behavior (18 components, 14 default functions + `@index`, plus 12 opt-in
  extended helpers) MUST conform to those schemas, catalogs, and conformance suites.
- Upstream reference files MUST NOT be modified directly (only the local pointer `README.md`
  files at the top of `specification/`, `catalogs/`, and `conformance/` are editable).

Rationale: keeping upstream specs untouched makes protocol parity verifiable and upgrades
auditable across all three supported protocol versions.

### II. Renderer-Agnostic Core, AOT and Browser Portability (NON-NEGOTIABLE)

- Shared rendering semantics live in `Blazejewicz.A2Ui.Core.Rendering`. Renderer packages
  (`Blazejewicz.A2Ui.Avalonia`, `Blazejewicz.A2Ui.Blazor`) MUST NOT depend on
  `AgUi.Protocol`.
- All 8 `src/` library packages MUST declare `<IsAotCompatible>true</IsAotCompatible>` and
  `<SupportedPlatform Include="browser" />` and compile with zero IL/trimming warnings under
  `TreatWarningsAsErrors=true` in `Release`, pack, publish, and `CI` builds.
- Shared rendering code MUST avoid `#if BROWSER` divergence. Limit `OperatingSystem.IsBrowser()`
  checks to default service creation (such as `HttpA2UiImageLoader`) and browser interop
  packages (`A2Ui.Composer.Avalonia`).

Rationale: a single rendering engine preserves parity between desktop and WebAssembly hosts
without platform-specific forks or trimming regressions.

### III. Test-First and Cross-Renderer Verification (NON-NEGOTIABLE)

- Follow red-green-refactor (failing test before production code) for protocol, adapter,
  validation, security, renderer contract, and bug-fix changes.
- Cross-renderer behavior MUST be pinned in `tests/A2Ui.Renderer.ContractTests/` and exercised
  by both `A2Ui.Avalonia.Tests` and `A2Ui.Blazor.Tests`.
- Tier 0 and Tier 1 tests MUST run deterministically without a live browser or external
  network.
- Changes touching Blazor UI/interop MUST also pass Tier 2 real-browser tests
  (`tests/A2Ui.Blazor.E2E.Tests/`). Changes touching WASM hosting or Composer bridge packages
  MUST pass `A2Ui.Wasm.slnx` format/publish checks and Tier 3 multi-origin E2E tests
  (`tests/A2Ui.Wasm.E2E.Tests/`).

Rationale: contract and E2E tiers catch version drift, CSP violations, and trimming failures
that unit tests alone miss.

### IV. Security, Strict CSP and Input Safety (NON-NEGOTIABLE)

- Enforce UAX 31 identifier syntax (`Uax31Validator`), component hierarchy and cycle validation
  (`CompositionValidator`), linear-time portable regular expressions (`RegexSubset`), shared
  media URL scheme allowlisting (`MediaUrlPolicy`), and origin-checked Composer bridge
  transport (`A2Ui.Composer`).
- `A2Ui.Blazor` and Blazor sample hosts MUST maintain strict CSP (`style-src 'self'` without
  `'unsafe-inline'`): zero `MarkupString`, zero inline `style="..."` attributes, and dynamic
  numeric styles applied via CSSOM in `wwwroot/js/a2ui-interop.js` (e.g., `data-a2ui-weight`).

Rationale: agent-generated UI payloads are untrusted input and must render safely across
desktop and strict-CSP browser environments.

### V. Simplicity, YAGNI and Package Train Discipline

- Implement the simplest design that satisfies the current specification. Do not add
  abstractions, extension points, optional parameters, or fallback branches for unstated needs.
- `cupid` `guard` runs before the first edit and `cupid` `review` runs after implementation and
  bug fixes.
- Respect package train boundaries: the 5 `lock-step:a2ui` packages
  (`<LockStepTrain>a2ui</LockStepTrain>`) version in lock-step with exact `[version]`
  intra-repository pins (`Directory.Build.targets`); the 3 preview Composer packages
  (versioned independently as `0.x.y-preview.*`) omit `<LockStepTrain>` and remain outside the train.

Rationale: minimal designs stay maintainable and lock-step pinning prevents mixed-version
runtime failures for consumers.

### VI. Observability and Public API Hygiene

- Instrument operations with `ActivitySource` spans, low-cardinality `Meter` counters/gauges,
  and source-generated `[LoggerMessage]` delegates per [TELEMETRY.md](../../TELEMETRY.md).
- High-cardinality identifiers such as `a2ui.surface_id` belong only on `Activity` spans and
  structured log scopes—never on metric tags.
- Public APIs (all packable `src/` library packages, `IsPackable != 'false'`) MUST compile
  cleanly with `GenerateDocumentationFile=true` and zero compiler, analyzer, or formatter
  warnings in `Release`, pack, publish, and `CI` builds.

Rationale: consistent, bounded telemetry makes streaming and rendering failures diagnosable
without unbounded metric cardinality.

## Technical and Engineering Standards

- **SDK and target.** `global.json` pins the .NET 11 SDK (`11.0.101`, `latestMinor`). Projects
  target `net10.0` LTS (`net10.0-browser` for `A2Ui.Avalonia.Composer.Host`) with C# 14; do not
  use `.NET 11`-only runtime APIs.
- **Central Package Management.** Declare all package versions in `Directory.Packages.props`;
  never specify package versions in individual `.csproj` files.
- **Code style and analysis.** Root `.editorconfig` and composable per-project `.editorconfig`
  files without `root = true` (e.g., `src/A2Ui.Blazor/.editorconfig`) define formatting and
  analyzer rules. `Directory.Build.props` enforces `Nullable=enable`,
  `Microsoft.CodeAnalysis.NetAnalyzers`, and `Roslynator.Analyzers` on all builds, and enforces
  `TreatWarningsAsErrors=true` and `EnforceCodeStyleInBuild=true` on `Release` and `CI`
  (`ContinuousIntegrationBuild=true`) builds. `src/Directory.Build.props` enables
  `GenerateDocumentationFile=true` for all 8 `src/` library packages, while
  `Directory.Build.targets` suppresses `EnableGenerateDocumentationFile` for non-packable
  projects (`IsPackable == 'false'`).
  - *Exclusions*: Local `Debug` builds (`Configuration == 'Debug'` and
    `ContinuousIntegrationBuild != 'true'`) keep compiler and analyzer warnings visible without
    aborting `dotnet watch` or IDE Hot Reload; non-packable sample, test, and tool projects
    (`IsPackable=false`) omit XML documentation generation.
  - *Example*: An unused `using` or missing XML doc comment in `src/A2Ui.Core/` warns during
    local `Debug` `dotnet watch` and fails `tools/verify.ps1` / `tools/verify.sh` (`Release`)
    and `.github/workflows/ci.yml` (`CI`) with a non-zero exit code.
  - *Counter-example*: Relaxing `TreatWarningsAsErrors` in `Release` or `CI`, or disabling
    `GenerateDocumentationFile` on any shipped `src/` library package.
  - *Enforcement*: `tools/verify.ps1` / `tools/verify.sh`, `.github/workflows/ci.yml`,
    `tools/pack.sh` / `tools/pack.ps1`, and `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs`.
- **Test platform.** xUnit v3 on Microsoft Testing Platform (MTP). Pass MTP arguments
  (`--filter-query`, `--filter-not-trait`, `--ignore-exit-code 8`) after `--`.
- **Blazor conventions.** Follow `AGENTS.md` §5: `CA2007 = none` scoped to
  `[*.{razor,razor.cs,razor.g.cs}]` only (library `.cs` files keep `CA2007` and
  `.ConfigureAwait(false)`), compile-time literal `RenderTreeBuilder` sequence numbers scoped
  with `OpenRegion`/`CloseRegion`, and `@inject` for required services only (resolve optional
  services via `IServiceProvider.GetService<T>()`).
- **Source comments.** State behavior, rationale, or protocol constraints in their own words.
  MUST NOT cite SpecKit planning identifiers or files (`FR-nnn`, `SC-nnn`, `US<n>`, `T001`,
  `research.md`, `plan.md`, `tasks.md`) in C#, Razor, or JS comments. Public standards (A2UI
  specification, RFC 6901, UAX 31, CSP) may be cited. Enforced automatically alongside Blazor
  CSP (`MarkupString`, inline `style=`), shared-rendering `#if BROWSER`, and `.csproj` metadata
  invariants (AOT, browser platform, CPM, `AgUi.Protocol` isolation, lock-step train boundaries)
  by `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs`.
- **Test hygiene.** Test classes are `public sealed` (enforced by `.editorconfig`). Prefer
  `Subject_Condition_Expected` naming and deterministic fakes, signals, or channels over
  real-time sleeps or wall-clock timing assertions in Tier 0/1 unit tests (review-only; no
  retroactive rewrite of existing tests).
- **Human-facing documentation and communication.** Keep human-facing documentation
  plain-language, concise, reproducible, accurate, and free of decorative clutter:
  - *No decorative emojis*: Owned human-facing files (`README.md`, `CONTRIBUTING.md`,
    `CHANGELOG.md`, `TELEMETRY.md`, `AGENTS.md`, `docs/**/*.md`, `src/PackageReadme.md`,
    `samples/**/README.md`, `site/index.html`, `.specify/memory/constitution.md`,
    `.github/ISSUE_TEMPLATE/**`, `.github/PULL_REQUEST_TEMPLATE.md`) and source/XML comments in
    `src/`, `tests/`, `samples/`, and `tools/` MUST NOT contain decorative emoji pictographs
    (`U+1F300..U+1FAFF`, `U+1F1E6..U+1F1FF`, `U+FE0F`, `U+20E3`, or decorative dingbats such as
    `U+2705`, `U+274C`, `U+2728`, `U+26A0`, `U+26A1`, `U+2B50`, `U+2757`, `U+2753`).
  - *Audience separation*: Root `README.md` MUST remain a concise, consumer-first elevator pitch
    and link hub (plain-language purpose, highlights, real visuals, consumer installation,
    compile-checked quick start with example output, documentation links, feedback/contributing,
    and license). Contributor setup, reproducible verification commands, and internal
    quality-gate details belong in `CONTRIBUTING.md`; deep architecture and catalog/function
    reference tables belong in `docs/`.
  - *NuGet package README readiness*: The file configured by `<PackageReadmeFile>`
    (`src/PackageReadme.md`) MUST be valid CommonMark for NuGet.org (zero Mermaid diagrams, zero
    raw HTML tags, zero relative links or relative images; absolute GitHub or trusted-host URLs
    only).
  - *Reproducibility and freshness*: Consumer guides MUST include complete copy-paste
    prerequisites (stylesheets, host themes, render modes, and explicit shell requirements such
    as `pwsh` vs. Windows PowerShell 5.1+ vs. Bash). Package version tables and upstream URLs
    (`https://github.com/a2ui-project/a2ui`) MUST match build truth (`Directory.Build.props`,
    `src/A2Ui.Composer/A2Ui.Composer.csproj`), and relative Markdown links in owned living docs
    MUST resolve.
  - *Deterministic real visuals*: UI documentation visuals MUST be real, deterministically
    captured screenshots from the showcase pipeline (`ThemeShowcaseMatrix` /
    `Layer=VisualCapture`), curated to at most 4 committed PNGs (`<= 150 KiB` each) under
    `site/images/` with a documented regeneration command—never the full 120-PNG visual diff
    corpus or unverified external images. The only exception is the next rule.
  - *Landing page illustrations*: `site/index.html` MAY use drawn illustrations, including
    simplified pictures of a rendered surface, to explain how A2UI works. An illustration:
    - MUST be drawn in the page with HTML, CSS, or inline SVG. It adds no image file and does not
      count toward the 4-PNG limit.
    - MUST take its protocol messages and surface data from one example in
      `catalogs/basic/v1/examples/`. Shortening and display formatting are allowed; invented
      data is not. Labels that explain the drawing, such as "Browser", are free text.
    - MUST NOT be presented as a screenshot. Claims about how a renderer or theme looks still
      need the captured PNGs.
    - MUST reach assistive technology at most once: as a single figure with a text alternative,
      or hidden when the text beside it already says the same.
  - *Scope*: All owned human-facing Markdown files, `site/index.html`, the `<PackageReadmeFile>`
    source, `.github/` issue/PR templates, and code comments under `src/`, `tests/`, `samples/`,
    and `tools/`.
  - *Exclusions*: Read-only upstream trees (`specification/`, `catalogs/`, `conformance/`),
    string literals in production or test fixtures (such as Unicode/emoji validation tests and
    `weather-current.json`), historical version entries in `CHANGELOG.md`, local planning notes
    under `docs/ideas/`, and standard technical/typographic Unicode (`—`, `–`, `→`, `↔`, `⇔`,
    `×`, `·`, `§`, `°`, `∞`, `€£¥¤`, box-drawing `─`, and author diacritics such as
    `Błażejewicz`). Diagrams that show no UI, such as the Mermaid diagrams in `docs/`, are not UI
    visuals, so neither visuals rule applies to them.
  - *Example*: A concise consumer `README.md` with cropped real Blazor/Avalonia showcase
    screenshots from `site/images/`, `src/PackageReadme.md` using absolute GitHub URLs, and
    `CONTRIBUTING.md` documenting `tools/verify.ps1` / `tools/verify.sh` with explicit shell
    prerequisites. On the landing page, an inline diagram in which one `updateDataModel` message
    from `flight-status.json` fills the same flight card in Blazor and Avalonia.
  - *Counter-example*: Adding rocket or checkmark emojis (`U+1F680`, `U+2705`) to headings,
    packing a `README.md` containing a `mermaid` fence or relative `docs/` links into `.nupkg`,
    documenting `0.7.0` while `Directory.Build.props` is `0.8.0`, dumping contributor
    Playwright commands into the consumer README, or using a drawn form with made-up data as
    proof that both renderers look the same.
  - *Enforcement*: Automated Tier 0 source-scan tests in
    `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs` (no-emoji scan, package-table version
    and upstream URL freshness, relative Markdown link integrity, NuGet README hygiene) plus
    `QuickstartSnippetTests` and `GitHubPagesStaticSiteE2eTests`; prose clarity, audience fit,
    visual framing, and the landing page illustration rule enforced by `spec-fact-check` and
    `code-reviewer` gates (review only).

## Development Workflow and Quality Gates

- **Artifacts.** Feature SDD artifacts live under `specs/NNN-<short-name>/`. Bug triage
  artifacts live under `.specify/bugs/<slug>/`.
- **Hook execution.** Hooks in `.specify/extensions.yml` are executed by the agent reading the
  SpecKit skill instructions; `settings.auto_execute_hooks` is not run by the Specify CLI.
- **Fact-check gate (`spec-fact-check`).** Runs once in a fresh-context subagent after
  `/speckit-specify`, `/speckit-clarify`, `/speckit-plan`, and `/speckit-bug-assess`
  (mandatory hooks in `.specify/extensions.yml`). It edits only the files written by that step
  for unambiguous drift against higher authority, reports conflicts for a decision, and never
  edits higher-authority documents.
- **Constitution Check.** Every `plan.md` evaluates Principles I–VI before Phase 0 research and
  re-evaluates them after Phase 1 design.
- **Pre-edit guard.** `cupid` `guard` runs before the first edit in `/speckit-implement` and
  `/speckit-bug-fix`.
- **Vertical-slice delivery cadence (`/speckit-implement`).** Each standalone phase (Setup with
  Foundational, each User Story, and Polish) completes three gates before the next phase
  begins:
  1. *Verification gate*: `tools/verify.ps1` / `tools/verify.sh` passes with zero warnings
     (`dotnet format A2Ui.slnx --verify-no-changes`, `dotnet build A2Ui.slnx --configuration Release --tl:off`,
     and Tier 0/1 `dotnet test A2Ui.slnx --configuration Release --no-build -- --filter-not-trait Category=E2E --filter-not-trait Category=Visual --ignore-exit-code 8`),
     plus `-Visual`/`--visual` (Tier 2 Avalonia Skia visual tests), `-E2E`/`--e2e` (Tier 2
     Blazor E2E), and/or `-Wasm`/`--wasm` (`A2Ui.Wasm.slnx` format/publish and Tier 3 WASM
     E2E) whenever Avalonia visual/styling, Blazor UI/interop, or WASM/Composer paths change.
  2. *Phase review gate*: a fresh-context read-only review (`code-reviewer` subagent running
     `code-review-and-quality`) reviews the phase diff once against the phase's tasks, cited
     spec/contract sections, and this constitution. Specifically check:
     - For each changed argument, constant, or branch, whether a test fails when it changes.
     - For each new constant, format, or validation helper in production or test-support code,
       search the repository for an existing one with the same meaning.
     Blocking findings (correctness, protocol/contract, security/CSP, AOT, or constitution
     violations) MUST be fixed and the verification gate re-run before commit. Non-blocking
     findings are fixed, recorded as follow-up tasks, or rejected with a one-line reason in the
     implement report.
  3. *Phase auto-commit*: once verified and accepted, commit that vertical slice automatically
     by staging only the phase's files by explicit path (never `git add -A`, `git add .`, or
     `git commit -a`). Never pass `--no-verify`, never push, and create no branch unless
     requested. Skip auto-commit only when the plan, tasks, or user prompt explicitly disables
     commits.
- **Post-implementation and post-bug-fix `cupid` review.** Mandatory `cupid` `review`
  (`cupid-reviewer` subagent) runs via `after_implement` (over `main...HEAD` on a feature branch,
  else `<commit before the run>..HEAD`) and `after_bug_fix` (over the bug-fix diff/commit).
  Every finding MUST be verified against the code, tests, and spec or `assessment.md`
  (`confirmed` or `refuted` with `file:line`) before applying or recommending changes.

## Governance

- **Authority order.** Upstream specs (`specification/`, `catalogs/basic/v1/`,
  `conformance/`) → [AGENTS.md](../../AGENTS.md) → `.specify/memory/constitution.md` →
  build/package truth (`global.json`, `Directory.Build.props`, `Directory.Build.targets`,
  `Directory.Packages.props`, `A2Ui.slnx`, `A2Ui.Wasm.slnx`) → feature/bug artifacts
  (`spec.md`, `plan.md`, `assessment.md`). `spec.md` and `plan.md` are peers; on conflict
  between them, report for a decision.
- **Exceptions.** Principles I–IV take no exceptions; changing them requires a MAJOR amendment.
  Justified deviations from Principles V–VI require a row in the feature's `plan.md` Complexity
  Tracking table naming the principle, reason, scope, and rejected simpler alternative.
- **Amendments.** Use `/speckit-constitution` with semantic versioning: MAJOR for removing or
  redefining a principle, MINOR for adding or materially expanding a principle or section, and
  PATCH for wording clarifications.
- **Rule introduction.** A new or amended engineering rule MUST state its scope, exclusions,
  one example, one counter-example, and enforcement mechanism (source-scan test or review
  only), and bring existing code into line in the same change.
- **Compliance review.** Enforced by `spec-fact-check` after document-generating steps,
  `/speckit-plan` Constitution Check, `/speckit-analyze`, per-phase `code-reviewer` gates,
  `cupid` `guard`/`review`, and CI (`.github/workflows/ci.yml`).

**Version**: 1.3.0 | **Ratified**: 2026-12-27 | **Last Amended**: 2026-12-30
