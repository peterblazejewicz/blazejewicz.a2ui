# Bug Verification: The remote call cancel test repeats the call until it is sent

- **Slug**: rpc-cancel-test-flake
- **Tested**: 2027-01-01
- **Assessment**: ./assessment.md
- **Fix**: ./fix.md
- **Result**: verified

## Summary

With the fix, the test passes even when the cleanup of a cancelled call takes 4 s, and it did not fail in any run on a busy machine. The old test fails every time when the cleanup takes 200 ms or longer. The changed test still finds all four product defects from the assessment, and no regressions were found.

## Checks Performed

All runs are new; none are copied from the fix report. "Old" is the version before the fix, from `cbca4b8`. It was added to a temporary copy, next to the changed test. The delayed cleanup and the product defects exist only in that copy.

| Check | Command / Action | Result | Notes |
|-------|------------------|--------|-------|
| Reproduction, delayed cleanup | Cleanup delayed by 60, 200, 1000 and 4000 ms, 3 runs each, Windows | pass | 0 of 12 runs failed. Old: 1 of 3 at 60 ms, 9 of 9 from 200 ms |
| Reproduction, natural timing, Linux | Only this test, 128 processes per version, both on the same 16 CPUs, in WSL at CI's path | pass | 0 of 256 runs failed. Old: 1 of 256 |
| Reproduction, natural timing, Windows | Only this test, 24 processes per version, both on the same 4 CPUs | pass | 0 of 99 runs failed. Old: 0 of 89, so this series shows no difference |
| Original conditions | Whole `A2Ui.Core.Tests`, 5 processes on 3 CPUs, Windows | pass | 0 of 68 runs failed |
| The changed test finds product defects | Four defects, one at a time, 3 runs each | pass | 12 of 12 runs failed, as they should |
| The same for a wrong warning, on a busy machine | Cancellation logged as a warning, 64 processes on 4 CPUs, Linux | pass | 128 of 128 runs failed, as they should |
| CI's Windows job, Core tests | `dotnet test tests/A2Ui.Core.Tests/A2Ui.Core.Tests.csproj --configuration Release --tl:off`, run locally | pass | 1,919 passed, 386 skipped |
| CI's Linux job "Tier 0/1" | The format, build and test commands from `ci.yml`, in WSL at CI's path | pass | 0 warnings; every test project passed |
| Regression suite, format and analyzers, Windows | `tools/verify.ps1` | pass | Format clean, 0 warnings; every test project passed |
| Visual, browser and WASM tests | `tools/verify.ps1 -Visual -E2E -Wasm` | skipped | The fix changes one test in `A2Ui.Core.Tests`, which these do not use |
| The jobs on GitHub's own runners | Need a push | not-run | The fix is not committed or pushed yet |

## Output Excerpts

Delayed cleanup and product defects. The line numbers are those of the temporary copy; `:651` is the check from the report (`:539` in the old file):

```text
late:60      old      FAILED (152ms) :651   passed               passed
late:60      changed  passed                passed               passed
late:200     old      FAILED (156ms) :651   FAILED (119ms) :651  FAILED (138ms) :651
late:200     changed  passed                passed               passed
late:4000    old      FAILED (108ms) :651   FAILED (135ms) :651  FAILED (138ms) :651
late:4000    changed  passed                passed               passed
noremove     changed  FAILED (8s 142ms) :544   FAILED (7s 985ms) :544   FAILED (8s 051ms) :544
warn         changed  FAILED (118ms) :545      FAILED (79ms) :545       FAILED (82ms) :545
```

Natural timing on Linux:

```text
256 new ok
  1 old FAILED ... SurfaceEvaluationSessionTests.cs:651
255 old ok
```

## Residual Risks

- **Counting runs proves little here.** The natural failure is rare: 1 of 256 runs of the old test on Linux, none on Windows. The proof is the delayed cleanup.
- **A real defect is reported slowly.** If the call is never sent again, the test fails after about 6 s on Linux and 8 s on Windows. One run on a busy Windows machine took 9.6 s. The assessment says 5 to 8 s.
- **The limit of the loop**: a cleanup that takes longer than that would still fail the test. The longest one measured for the assessment took 388 ms.
- **A wrong warning more than about 10 ms late would be missed.** This did not happen in the 128 runs on a busy machine.
- GitHub's runners have not run the fix.

## Recommendation

Close the bug. The delayed cleanup makes the old test fail and no longer affects the changed one, and the test still finds the defects it is there for. The next push will confirm it on GitHub's runners.
