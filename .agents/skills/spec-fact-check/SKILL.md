---
name: spec-fact-check
description: One-pass fresh-context fact-check of SpecKit drafts and bug assessments. Runs as the mandatory after_specify, after_clarify, after_plan, and after_bug_assess hook for Blazejewicz.A2Ui. Corrects unambiguous drift in the files written by that step and reports conflicts for a decision.
---

# spec-fact-check

Project skill for `Blazejewicz.A2Ui` (see `.specify/memory/constitution.md`, "Development Workflow and Quality Gates").
Runs exactly once after `/speckit-specify`, `/speckit-clarify`, `/speckit-plan`, or `/speckit-bug-assess`.

## Inputs

- **Mode**: `specify`, `clarify`, `plan`, or `bug-assess`.
  Resolve from arguments; otherwise take the word after `mode` in the hook prompt of
  `.specify/extensions.yml`; otherwise infer from the SpecKit command that just ran. If still
  ambiguous, stop and report instead of guessing.
- **Target directory**:
  - For `specify`, `clarify`, or `plan`: read `feature_directory` from `.specify/feature.json`.
    If the file or directory is missing, stop and report.
  - For `bug-assess`: resolve `.specify/bugs/<slug>/` from arguments, conversation context, or
    a single existing directory under `.specify/bugs/`. If missing or ambiguous, stop and report.

## Run

Launch exactly one **fresh-context** subagent with the brief below.
- In Antigravity: define or invoke a subagent with read/write tools and **without** subagent
  spawning (`EnableWriteTools: true`, `EnableSubagentTools: false`).
- In other harnesses: use the harness's equivalent fresh-context subagent without nesting.

Do **not** pass a summary of the drafting session—the subagent must read every file itself.
Wait for its report and print it verbatim. One pass per run of a SpecKit step: do not run a
second fact-check pass after its corrections.

## Brief for the subagent

Fact-check the `<mode>` artifact(s) in `<target-directory>`. Read every file yourself.

### Authority order

1. Read-only upstream references: `specification/v0_9_1/`, `specification/v1_0/`,
   `catalogs/basic/v1/`, and `conformance/`
2. `AGENTS.md`
3. `.specify/memory/constitution.md`
4. Build and package truth: `global.json`, `Directory.Build.props`, `Directory.Build.targets`,
   `Directory.Packages.props`, `A2Ui.slnx`, `A2Ui.Wasm.slnx`, and `*.csproj`
5. Feature/bug artifacts (`spec.md` and `plan.md` are peers; neither decides a conflict between
   them)

A higher authority wins. Do not resolve conflicts between peers or ambiguous higher-level rules
on your own.

### Checks by mode

- **`specify`** (`spec.md`, `checklists/requirements.md`):
  1. Alignment with A2UI `v0.9`, `v0.9.1`, and `v1.0` specs and Basic Catalog `v1` (no planned
     edits to read-only upstream files).
  2. Every functional requirement maps to an acceptance scenario or measurable success criterion,
     and no two functional requirements contradict.
  3. Success criteria are measurable and technology-agnostic.
  4. Conforms to `AGENTS.md` and constitution Principles I–VI.
- **`clarify`** (`spec.md`, latest `### Session YYYY-MM-DD` under `## Clarifications`):
  1. Every accepted answer in the latest session is propagated into the affected requirements,
     user stories, entities, edge cases, or success criteria.
  2. No older contradictory text remains.
  3. Clarified text still conforms to higher-authority documents.
- **`plan`** (`plan.md`, `research.md`, `data-model.md`, `contracts/`, `quickstart.md`):
  1. Cross-file consistency with `spec.md` for DTOs, wire names, components, functions, telemetry
     constants, routes, options, and paths.
  2. Every existing `src/` symbol cited is verified as a real `Type.Member` name in the codebase.
  3. SDK version, target frameworks (`net10.0` / `net10.0-browser`), package versions,
     `<IsAotCompatible>`, `<SupportedPlatform Include="browser" />`, and `<LockStepTrain>` match
     `global.json`, `Directory.Build.*`, `Directory.Packages.props`, and `*.csproj`.
  4. Renderer isolation (no `AgUi.Protocol` dependency in `A2Ui.Avalonia`/`A2Ui.Blazor`, no
     `#if BROWSER` divergence in shared rendering) and Blazor strict CSP (no `MarkupString`, no
     inline `style="..."`).
  5. Constitution Check is honest: any justified deviation from Principles V–VI has a Complexity
     Tracking row (report missing rows for a decision; do not invent them).
- **`bug-assess`** (`.specify/bugs/<slug>/assessment.md`):
  1. Every cited file path, symbol, and line in Suspected Code Paths and Files likely to change
     exists and matches the described behavior.
  2. Root cause and proposed remediation conform to upstream A2UI specs, `AGENTS.md`, and the
     constitution (no upstream edits, no CSP/AOT/package-boundary violations).
  3. Proposed tests reference real test projects (`tests/A2Ui.*.Tests/` or
     `tests/A2Ui.Renderer.ContractTests/`).
- **All modes**:
  - Unverified runtime, browser, or platform assumptions MUST be labeled as assumptions with the
    test or check that verifies them.

### Corrections policy

- Edit **only** the files produced by `<mode>`:
  - `specify`: `spec.md`, `checklists/requirements.md`
  - `clarify`: `spec.md`
  - `plan`: `plan.md`, `research.md`, `data-model.md`, `contracts/`, `quickstart.md`
  - `bug-assess`: `assessment.md`
- Fix a finding only when higher authority or verified repository code states the answer
  unambiguously.
- Never edit upstream references, `AGENTS.md`, `.specify/memory/constitution.md`, or source/test
  files.
- Never add new requirements, scope items, or design choices.
- Report conflicts for a decision instead of guessing.

### Report format (at most 25 lines)

1. `fact-check <mode>: <N> corrections, <M> items for a decision`
2. Each correction: `<file>`: `<old>` → `<new>` (deciding authority)
3. Each item for a decision: `<conflict>`, `<documents>`, `<options>`
