# Bug Verification: The gallery telemetry test runs alone and checks exact counters

- **Slug**: gallery-telemetry-flake
- **Tested**: 2027-01-01
- **Assessment**: ./assessment.md
- **Fix**: ./fix.md
- **Result**: verified

## Summary

With the fix, the test did not fail in any run, neither under the conditions of the original failure nor in the two reproductions from the assessment. The version before the fix failed in all three. No telemetry of other tests reaches the collector any more, and no regressions were found.

## Checks Performed

All runs are new; none are copied from the fix report. "Old" is the version before the fix, `ff5e1d0`. Old and new ran at the same time and swapped CPUs during the run.

| Check | Command / Action | Result | Notes |
|-------|------------------|--------|-------|
| Reproduction, original conditions | Whole `A2Ui.Core.Tests`, 12 processes on 8 CPUs per version, Windows | pass | 0 of 97 runs failed. Old: 4 of 94 |
| Reproduction, Linux | The same project in WSL at CI's exact path, 9 processes on 6 CPUs per version | pass | 0 of 85 runs failed. Old: 5 of 88 |
| Reproduction, busy test classes | This class next to two temporary classes that create and delete surfaces for 3 s, 3 CPUs per version, Windows | pass | 0 of 32 runs failed. Old: 11 of 33 |
| No telemetry of other tests arrives | Temporary copy that waits 200 ms and fails on any foreign span or measurement, whole project, Windows | pass | 0 of 22 runs failed. Old: 15 of 24 |
| The updated test catches a broken collector | Six defects in a temporary copy, one at a time | pass | The test failed for all six, at the matching check, and passed without a defect |
| CI's Windows job | `dotnet test tests/A2Ui.Core.Tests/A2Ui.Core.Tests.csproj --configuration Release --tl:off`, run locally | pass | 1,919 passed, 386 skipped |
| CI's Linux job "Tier 0/1" | The format, build and test commands from `ci.yml`, in WSL at CI's path | pass | 0 warnings; every test project passed |
| Regression suite, format and analyzers, Windows | `tools/verify.ps1` | pass | Format clean, 0 warnings; every test project passed |
| The jobs on GitHub's own runners | Need a push | not-run | The fix is not committed or pushed yet |

A first attempt at the "busy test classes" check is not counted. It had only one CPU per version, so the test classes could not run in parallel, and the old version did not fail either (0 of 12 for both).

## Output Excerpts

Failures of the old version, all in `GallerySharedServicesTests.cs`:

```text
                         :251   :279   :283
original conditions        2      2      0
Linux                      3      2      0
busy test classes          0      4      7
```

What the stricter copy of the old version found in the collector, before the test had emitted its own 105 spans (two of 15 examples):

```text
FOREIGN 95 spans, 6718 operations
FOREIGN 4 spans, 4 operations
```

The collector keeps only 100 entries, so 95 is the most that can be seen next to the test's own five.

## Residual Risks

- A future test that leaves background work behind could still disturb the exact counters. The stricter copy looked for this and found none today.
- GitHub's runners have not run the fix.

**Found on the way, not part of this bug**: `SurfaceEvaluationSessionTests.ObserveRpcTaskAsync_LogsWarningOnFaultAndClearsInFlightSilentlyOnCancelAsync` failed in 1 of 88 Linux runs of the old version, at `SurfaceEvaluationSessionTests.cs:539`. It does not use the collector. It waits a fixed 50 ms after a cancellation and then expects a second call, so on a busy machine that wait is probably too short. That is an assumption from reading the test.

## Recommendation

Close the bug. All reproductions fail with the old version and pass with the fixed one, and the test now checks more than before. The next push will confirm it on GitHub's runners.
