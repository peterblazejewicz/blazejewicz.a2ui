# Bug Verification: Core message-processing scaling test no longer fails at random

- **Slug**: core-scaling-test-flake
- **Tested**: 2026-12-31
- **Assessment**: ./assessment.md
- **Fix**: ./fix.md
- **Result**: verified

## Summary

Under the same load, the old test failed in 6 of 19 runs and the fixed test in 0 of 28. The fixed test still fails when processing is deliberately made quadratic. No regressions were found.

## Checks Performed

| Check | Command / Action | Result | Notes |
|-------|------------------|--------|-------|
| Reproduction (post-fix) | Command from `.github/workflows/ci.yml:36` on Linux (WSL), 4 cores per copy | pass | Fixed test: 12 of 12 runs passed. Old test, running at the same time: 2 of 10 runs failed. |
| Reproduction, more samples | `A2Ui.Core.Tests` alone, same machine and core limits | pass | Fixed test: 16 of 16 runs passed. Old test: 4 of 9 runs failed. |
| Updated test can still fail | Both commands above, with `HandleUpdateComponents` changed in a temporary copy to copy the component dictionary for every message | pass | The test failed in 6 of 6 runs, in both cases each time. |
| Regression suite | `tools/verify.ps1` on Windows | pass | `A2Ui.Core.Tests`: 1,914 passed, 387 skipped. All other Tier 0/1 (browser-free) assemblies passed. |
| Regression suite on Linux | The 8 CI-command runs in the second batch | pass | Every assembly had 0 failures in all 8 runs. |
| Lint / type-check | `dotnet format --verify-no-changes` and the Release build, both inside `tools/verify.ps1` | pass | 0 warnings, 0 errors. |
| GitHub Actions | none | not-run | The change is not pushed. |

The old and fixed copies had the same product source code. They differed only in `ConformanceMessageProcessorTests.cs`.

## Output Excerpts

Old test:

```text
Scaling ratio for 'test_scaling_process_single_component_messages_relaxed_v10' exceeded limit: 800/200 ratio=8.50
Scaling ratio for 'test_scaling_process_single_component_messages_v10' exceeded limit: 800/200 ratio=15.41
```

Fixed test:

```text
Passed! - Failed: 0, Passed: 1914, Skipped: 387, Total: 2301 - A2Ui.Core.Tests.dll
```

Fixed test with the deliberately quadratic product code, 12 results in the full suite: ratios from 9.37 to 10.76, and 10.35 in 7 of them. The limit is 8.

## Residual Risks

- GitHub Actions has not run the change. The old test failed there rarely, if at all, so a green run on its own proves little.
- The fix report estimates that interference from parallel tests could hide a mild quadratic cost in a single run. That did not happen here: the lowest of the 12 results was 9.37. The sample is small, so it stays possible.
- The check does not notice code that walks the whole surface for every message without allocating. This limit was accepted when option (a) was chosen.
- `ConformanceYaml_MessageProcessorScaling_MissingFixtures` uses the changed helper but was not run, because its upstream fixture is not synced.

## Recommendation

Close the bug. The random failure reproduces with the old test and does not occur with the fixed one, and the test still detects a quadratic cost. Track the quadratic composition validation in `src/A2Ui.Core/Surfaces/SurfaceManager.cs:884-897` as its own bug.
