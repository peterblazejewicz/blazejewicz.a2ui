# Bug Verification: Composition validation checks only the edges that an update changes

- **Slug**: composition-validation-quadratic
- **Tested**: 2026-12-31
- **Assessment**: ./assessment.md
- **Fix**: ./fix.md
- **Result**: verified

## Summary

The bug no longer reproduces on Windows or Linux, while the old code still fails in every run. No regressions were found, and no difference from the full validation in 3.9 million random updates.

## Checks Performed

| Check | Command / Action | Result | Notes |
|-------|------------------|--------|-------|
| Reproduction (post-fix) | Assessment steps 1 to 4, in a temporary copy: fixed code, the test file from before the fix, and upstream's real fixture | pass | 3 of 3 runs on Windows and 3 of 3 on Linux. |
| Reproduction, control | The same steps with the old code | fails, as expected | 6 of 6 runs, `ratio=15.64 > max_ratio=8`. |
| New / updated tests | `A2Ui.Core.Tests --filter-class '*CompositionValidatorTests' --filter-class '*ConformanceMessageProcessorTests'` | pass | 10 of 10 runs on each system. |
| New tests against the old code | The same command on Linux with the old `src/A2Ui.Core` | fails, as expected | Only the composition scaling case fails. The behavior tests pass, because behavior did not change. |
| Same decisions as a full validation | Random catalogs and updates on Linux, with seeds not used before | pass | 3,863,560 updates, 1,106,880 rejected, 0 mismatches. |
| Time and memory | Measured one after another on a quiet machine | pass | See the table below. |
| Regression suite, Windows | `tools/verify.ps1` | pass | `A2Ui.Core.Tests`: 1,918 passed, 386 skipped. |
| Regression suite, Linux | The `dotnet test` command from `ci.yml:36` | pass | Same counts as on Windows. |
| Lint / type-check | `dotnet format --verify-no-changes` and a Release build, on both systems | pass | 0 warnings. |
| Visual, Blazor E2E, and WASM E2E tests | none | not-run | No renderer file changed, and the product cannot enable the constraints. |
| GitHub Actions | none | not-run | The change is not pushed. |

## Output Excerpts

Time and allocated memory for one component per message. The fixed code ran three times on each system, the old code once on each.

| Messages | Old code, constraints | Fixed code, constraints | Fixed code, no constraints |
| --- | --- | --- | --- |
| 1,000 | 127 to 153 ms, 216 MB | 15 to 19 ms, 3.4 MB | 16 to 22 ms, 2.5 MB |
| 4,000 | 2,134 to 2,379 ms, 3,375 MB | 43 to 72 ms, 13 MB | 67 to 101 ms, 10 MB |

Old code, control run:

```text
4000/1000 ratio=15.64 > max_ratio=8 (bytesSmall=215844080, bytesLarge=3374896616)
```

## Residual Risks

- Rejected updates still run a full validation: 4,000 of them took 0.6 to 0.8 s with the fix, and 0.8 to 0.9 s with the old code. The assessment accepted this.
- The scaling test measures allocated memory, not time. A later change that walks the whole surface without allocating would not fail it.
- The constraints were set by tests, as before. No product code can set them yet, so there is no end-to-end check with a real catalog.
- `DesignTokenTests.RunWatch_RegeneratesOnValidEdit_SurvivesMalformedJson_AndExitsZeroOnCancelAsync` can fail on a busy Windows machine (see `fix.md`). It passed in this verification and is not related to this change.

## Recommendation

Close the bug. The original reproduction passes with the fix and fails without it on both systems, and the regression suites are clean. After the push, check that the Linux and Windows jobs pass on GitHub Actions.
