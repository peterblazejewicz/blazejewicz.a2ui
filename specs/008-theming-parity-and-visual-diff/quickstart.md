# Quickstart Validation Guide: Milestone 8 (`008-theming-parity-and-visual-diff`)

**Date**: 2026-12-28 | **Spec**: [spec.md](spec.md) | **Plan**: [plan.md](plan.md)

Use these runnable validation scenarios to confirm every Milestone 8 requirement end-to-end.

## Prerequisites

- .NET SDK `11.0.101` (`global.json`, targeting `net10.0` LTS)
- Playwright Chromium installed once for Tier 2 Blazor E2E / visual capture:
  ```bash
  pwsh tests/A2Ui.Blazor.E2E.Tests/bin/Release/net10.0/playwright.ps1 install chromium
  ```

---

## 1. Token Parity, Line-Height Safety & Unused-Token Guard (US1)

```bash
# Verify emitted tokens are byte-for-byte up to date (70 Avalonia keys, 74 Blazor CSS props)
dotnet run --project tools/A2Ui.TokenGen/A2Ui.TokenGen.csproj -- --check

# Run Tier 0 token + architecture invariants + Avalonia styling tests
dotnet test tests/A2Ui.Core.Tests/A2Ui.Core.Tests.csproj --configuration Release
dotnet test tests/A2Ui.Avalonia.Tests/A2Ui.Avalonia.Tests.csproj --configuration Release
```

**Expected**:
- Zero drift reported by `A2Ui.TokenGen --check`.
- `A2UiTokens.axaml` contains 70 unique keys (`60` wired + `10` allowlisted); neither `A2UiFontLineHeightHeading` nor `A2UiFontLineHeightBody` appears in `A2UiTokens.axaml` or `A2UiComposerTokens.axaml`.
- Unused-token invariant passes with 0 unallowlisted unused tokens across `src/A2Ui.Avalonia/` and `src/A2Ui.Blazor/`.
- Per-message `Border.ValidationError` / `ValidationWarning` / `ValidationInfo` callouts render cleanly with `TextBlock.Validation*` inside.

---

## 2. Token-Driven Tests & Optional `--watch` Mode (US2)

1. Run `dotnet run --project tools/A2Ui.TokenGen/A2Ui.TokenGen.csproj -- --watch` in a temp copy (`--root <temp>`), save a valid edit (artifacts update atomically), save invalid JSON (logs error to stderr, leaves prior valid files intact and 0 `.tmp` files, keeps watching), press Ctrl+C (exits `0`).
2. Temporarily change a WCAG-compliant color or spacing value in `tokens/fluent2.tokens.json`, run `A2Ui.TokenGen`, and run `DesignTokenTests`, `DefaultStylesTests`, `DualThemeCompatibilityTests`, and `CspAndAccessibilityAxeE2eTests`:
   - **Expected**: All pass with **0** edits to hardcoded hex/RGB/px literals in those 4 test files (revert the temporary token edit afterward).

---

## 3. Isolated Skia Visual Tests & Expanded Blazor AxeCore (US3)

```powershell
# Default Tier 0/1 gate excludes BOTH Category=E2E and Category=Visual
.\tools\verify.ps1

# Opt-in Avalonia Skia visual test suite (0 skipped tests, non-null non-blank frames)
.\tools\verify.ps1 -Visual

# Tier 2 Blazor E2E including Composer Light/Dark + interactive states AxeCore scans
.\tools\verify.ps1 -E2E
```

*(Unix equivalent: `bash tools/verify.sh`, `bash tools/verify.sh --visual`, `bash tools/verify.sh --e2e`.)*

**Expected**: Zero warnings, zero skipped Skia tests in `A2Ui.Avalonia.VisualTests`, zero WCAG 2.2 AA AxeCore violations, and zero CSP violations.

---

## 4. Cached Same-OS Before/After Visual Diff (US4)

```powershell
# 1. Clean tree self-check (expect 0.00% diff on all scenarios, exit 0 with --fail-on-diff)
.\tools\visual-diff.ps1 -Base HEAD -Renderer all -FailOnDiff

# 2. Warm single-renderer filtered diff (expect <= 15 s)
Measure-Command { .\tools\visual-diff.ps1 -Base HEAD -Renderer avalonia -Filter button-variants }

# 3. Single-token sensitivity check (temporarily tweak radius.card or color.brand.bg,
#    run A2Ui.TokenGen, and confirm > 0% diff on BOTH renderers, exit 0 without -FailOnDiff)
.\tools\visual-diff.ps1 -Base HEAD -Renderer all -Filter nested-cards

# 4. Zero-match filter check (expect non-zero exit code 2)
.\tools\visual-diff.ps1 -Base HEAD -Filter does-not-exist
```

*(Unix equivalent: `bash tools/visual-diff.sh --base HEAD --renderer ... --filter ... --fail-on-diff`.)*

**Expected**:
- `.visual-cache/report/index.html` opens cleanly with side-by-side `before | after | heatmap + %` and zero external asset requests.
- `git status --short` shows **0** tracked/untracked PNG binaries (`.visual-cache/` is gitignored).

---

## 5. `0.7.0` Lock-Step Release Check (US5)

```powershell
.\tools\pack.ps1 -Local
.\tools\verify.ps1 -E2E -Wasm -Visual
```

*(Unix equivalent: `bash tools/pack.sh --local` and `bash tools/verify.sh --e2e --wasm --visual`.)*

**Expected**:
- All 5 `lock-step:a2ui` packages pack at `0.7.0-local.*` with exact `[version]` intra-repository pins.
- The 3 preview Composer packages remain at `0.2.0-preview.1` outside `lock-step:a2ui`.
- `tools/assemble-pages` stamps `0.7.0` into `_site/index.html`, verified by `GitHubPagesStaticSiteE2eTests`.
- `git status` confirms zero edits under read-only upstream paths (`specification/`, `catalogs/basic/v1/`, `conformance/`).
