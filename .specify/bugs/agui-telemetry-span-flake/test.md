# Bug Verification: AG-UI telemetry test counts only the spans of its own bridge

- **Slug**: agui-telemetry-span-flake
- **Tested**: 2026-12-31
- **Assessment**: ./assessment.md
- **Fix**: ./fix.md
- **Result**: verified

## Summary

The failure no longer reproduces. Both reproductions from the assessment still make the committed test fail, and the edited test passed every run of them. The commands of the CI job that failed pass at CI's exact path, and no regressions were found.

## Checks Performed

All runs are new; none are copied from the fix report. The Linux runs used WSL and CI's exact path, so the test order is the one in CI (the `FlushAsync` test runs directly before the telemetry test).

| Check | Command / Action | Result | Notes |
|-------|------------------|--------|-------|
| Reproduction, natural timing | Whole test project, 6 processes on 2 CPUs, 30 s | pass | Edited test: 0 of 98 runs failed. Committed test: 36 of 95 |
| Reproduction, every loop starts 30 ms late | Whole test project, 10 runs | pass | Edited test: 0 of 10 failed. Committed test: 10 of 10 |
| Harder than the assessment: other bridges emit both spans all the time | Whole test project, 10 runs | pass | Edited test: 0 of 10 failed. Committed test: 10 of 10 |
| Both filters are needed | As above, with one of the two trace id conditions removed | pass | Without the loop condition 10 of 10 failed; without the dispatch condition 9 of 10 |
| The test still finds a bridge that emits a span twice | Done in the fix step, not repeated | skipped | 5 of 5 failed for each span; the test has not changed since (see `fix.md`) |
| Updated test | `A2Ui.AgUi.Tests` in both suites below | pass | 18 of 18 on Linux and on Windows |
| Regression suite, Linux | The build and test commands of the job "Tier 0/1", read from `ci.yml` | pass | 0 warnings; every test project passed |
| Regression suite, Windows | `tools/verify.ps1` | pass | 0 warnings; every test project passed |
| Format | `dotnet format A2Ui.slnx --verify-no-changes` | pass | On both systems |
| The job on GitHub's own runner | Needs a push or a rerun | not-run | The fix is not committed or pushed yet |

## Output Excerpts

Committed test, every loop starts late (the same message as in CI):

```text
failed ProcessLoop_EmitsA2UiAgUiTelemetrySpansAsync
Assert.Single() Failure: The collection contained 2 matching items
Match indices: 0, 2
```

Edited test, the CI job's test command on Linux:

```text
Passed! - Failed: 0, Passed: 18, Skipped: 0, Total: 18 - A2Ui.AgUi.Tests.dll (net10.0|x64)
Passed! - Failed: 0, Passed: 1918, Skipped: 386, Total: 2304 - A2Ui.Core.Tests.dll (net10.0|x64)
Passed! - Failed: 0, Passed: 856, Skipped: 1, Total: 857 - A2Ui.Avalonia.Tests.dll (net10.0|x64)
```

## Residual Risks

- GitHub's runner itself has not run the fix. WSL differs from it in hardware and load.
- The test now depends on the bridge passing on the caller's trace. If that stops, the test fails. This is intended.
- A new test that counts bridge spans without this filter could have the same problem.
- The browser, visual and WASM suites were not run, because only a test in `A2Ui.AgUi.Tests` changed.

## Recommendation

Close the bug. The original failure was reproduced with the committed test and is gone with the edited one, under conditions harder than those in CI. The next push to `main` will confirm it on GitHub's runner.
