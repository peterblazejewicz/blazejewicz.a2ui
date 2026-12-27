# Contract: Node.js LTS Tooling Pinning, Local Composer DX Guide, and `0.2.0-preview.1` Release

**Feature**: `003-composer-gallery-and-highlight-dx` | **Date**: 2026-12-27

## 1. Node.js Tooling Pinning (`.nvmrc`-Only, Pure `.NET` Core)

- **Root `.nvmrc` `[NEW]`**: Contains `24` followed by LF (`\n`), enabling automatic local `nvm` version switching (`nvm use`) aligned with `tests/composer-pin.json` (`"nodeVersion": "24"`).
- **Workflow alignment**: `.github/workflows/composer-nightly.yml` configures `actions/setup-node@v4` with `node-version-file: .nvmrc` and removes manual `node_ver` output extraction.
- **No `package.json` in Milestone 3**: Do not add `package.json` or `tools/package.json`. If a repo-managed `package.json` is introduced in a future change, its `engines.node` (and `engines.npm`) must lock to the same pinned Node major line (`24`).
- **Automated parity check (`[NEW] ArchitectureInvariantTests.NodeToolingPin_MatchesNvmrcComposerPinAndWorkflows`)**:
  - Verifies `.nvmrc` matches `tests/composer-pin.json`'s `nodeVersion` (`24`).
  - Scans `.github/workflows/*.yml` for every `actions/setup-node` step and verifies it references `node-version-file: .nvmrc` (or an identical pinned major version).
  - Scans the repository (excluding `node_modules`, `bin`, `obj`, `.composer-src`) for any `package.json` and verifies `engines.node` / `engines.npm` lock to the pinned major version if present.
- **Pure `.NET` guarantee**: `A2Ui.slnx`, `tools/A2Ui.TokenGen`, and `tools/verify.ps1` / `tools/verify.sh` (Tier 0/1) must execute with zero Node.js dependency.

## 2. Local Composer DX Guide (`[NEW] docs/composer-dx.md`)

Linked from root `README.md`. Must concisely cover:
1. Optional Node.js setup via `.nvmrc` (`nvm use`) matching `tests/composer-pin.json` (`24`, Maintenance LTS through 2028-04-30; not required for `.NET` builds/Tier 0/1).
2. Starting local Blazor/Avalonia WASM Composer hosts and previewing with `?preset=fluent2` (default) vs. `?preset=composer`.
3. Custom theme swapping in Composer previews (linking to `docs/theming.md`).
4. Chrome 142+ Local Network Access (`loopback-network`) prompt behavior when connecting `https://a2ui-project.github.io/composer/` to `http://localhost` / `http://127.0.0.1` vs. running Composer locally on loopback.
5. Running Layer 4 verification (`node tools/verify-real-composer.mjs`) against pinned `a2ui-project/composer` (`00a78e471b002deb2c9fa6a4e3e8fdc3db7deeee`).

## 3. Preview Composer Release (`0.2.0-preview.1`)

- Update `<VersionPrefix>0.2.0</VersionPrefix>` (keeping `<VersionSuffix>preview.1</VersionSuffix>` and omitting `<LockStepTrain>`) in:
  - `src/A2Ui.Composer/A2Ui.Composer.csproj`
  - `src/A2Ui.Composer.Blazor/A2Ui.Composer.Blazor.csproj`
  - `src/A2Ui.Composer.Avalonia/A2Ui.Composer.Avalonia.csproj`
- Keep `Directory.Build.props` at `<VersionPrefix>0.5.0</VersionPrefix>` (all 5 `lock-step:a2ui` packages untouched).
- Update `CHANGELOG.md`, `AGENTS.md`, and `README.md` to reflect `0.2.0-preview.1`.
- Leave `.specify/memory/constitution.md` untouched (descriptive baseline; any version update belongs in a separate `/speckit-constitution` PATCH amendment).
- Preserve all invariants enforced by `ArchitectureInvariantTests.cs`: AOT compatibility, `<SupportedPlatform Include="browser" />`, `net10.0` / `net10.0-browser` TFMs, zero `Avalonia.Themes.*` in shipped Avalonia libraries, zero Blazor CSP violations, zero `#if BROWSER` in shared rendering, zero upstream edits, and zero npm `a2ui-bridge` bundling.
- Maintain compressed first-load WASM budgets in `tests/A2Ui.Wasm.E2E.Tests/`:
  - Blazor WASM: `< 2,240,049` bytes
  - Avalonia WASM: `< 5,423,711` bytes
- Maintain Layer 4 compatibility with `tools/verify-real-composer.mjs` (`"Interactive Button"`, `"Profile Form"`, Demos, Gallery, `SET_THEME`, and clean error-free rendering).
