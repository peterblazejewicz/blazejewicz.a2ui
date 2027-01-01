# Bug Verification: The token watcher and a program that reads its output no longer block each other

- **Slug**: design-token-watch-flake
- **Tested**: 2027-01-01; updated the same day, see "Later Results"
- **Assessment**: ./assessment.md
- **Fix**: ./fix.md
- **Result**: partial (first recorded as verified)

## Summary

The tool now applies an edit when another program has the CSS file open for a moment, and no regressions were found. In the checks below, the watch test did not fail with the fix, while the version before the fix failed under the same conditions. In later runs, the watch test still failed twice with the fix. The cause is not known.

## Checks Performed

All runs are new; none are copied from the fix report. The committed and the fixed version ran at the same time and swapped their CPUs halfway. "Committed" means the version before the fix, `b3f48e0`. The fix was committed afterwards, as `ff5e1d0`.

| Check | Command / Action | Result | Notes |
|-------|------------------|--------|-------|
| Reproduction, original conditions | Whole `A2Ui.Core.Tests`, 12 processes at once per version, `TEMP` on ReFS | pass | Watch test failed in 0 of 46 runs. Committed version: 4 of 46 |
| Reproduction, NTFS under load | Watch test only, 6 processes on 2 CPUs | pass | 0 of 34 runs failed. Committed version: 4 of 37 |
| Reproduction, the real tool | `--watch`, CSS file open in another program, closed 5 or 45 ms after the first attempt | pass | Edit applied 10 of 10. Committed tool: 1 of 10 |
| Known limit | As above, closed after 300 ms | as expected | The edit is still dropped (5 of 5) and the error printed, as the assessment says |
| Write-protected CSS file | `--watch`, CSS file read-only for 2.5 s, 3 runs | pass | One error line, the tool keeps running, the next edit is applied, no `.tmp` file left. The same as before the fix |
| New test catches a broken tool | Done in the fix step, not repeated | skipped | See `fix.md`; the code has not changed since |
| Updated and new test | Part of both Windows suites below | pass | On Linux the new test is skipped, as intended |
| CI's Windows job | `dotnet test tests/A2Ui.Core.Tests/A2Ui.Core.Tests.csproj --configuration Release --tl:off`, run locally with `TEMP` on NTFS | pass | 1,919 passed, 386 skipped |
| CI's Linux job "Tier 0/1" | The format, build and test commands from `ci.yml`, in WSL at CI's path | pass | 0 warnings; every test project passed |
| Regression suite, Windows | `tools/verify.ps1` | pass | Format clean, 0 warnings; every test project passed |
| The jobs on GitHub's own runners | CI run 53057811573 for `ff5e1d0` | pass | Added later. All jobs passed. Windows: 1,919 passed, 386 skipped |

## Output Excerpts

Failures of the watch test in the committed version (8 in the two load checks):

```text
3x  System.IO.IOException                              DesignTokenTests.cs:543
2x  System.IO.IOException                              DesignTokenTests.cs:524
1x  Watch mode did not regenerate after valid edit.    DesignTokenTests.cs:523
1x  Watch mode did not recover after malformed JSON.   DesignTokenTests.cs:542
1x  Assert.Empty() Failure: Collection was not empty   DesignTokenTests.cs:537
```

**The failure at line 537 is new.** It has the same cause. When the tool prints "Access to the path is denied." before the test writes its malformed JSON, the test takes that message for the expected JSON error. It then looks for leftover `.tmp` files while the tool is still writing. This was checked in temporary copies with a second reader that often has the CSS file open:

| Temporary copy | Tool | Denied message too early | Watch test, failed runs |
| --- | --- | --- | --- |
| Second reader | Committed | 23 of 108 | 33 of 108 |
| Second reader | Fixed | 2 of 145 | 0 of 145 |
| Second reader, and each `.tmp` file kept for 40 ms | Committed | 27 of 108 | 40 of 108 (27 at line 537) |
| Second reader, and each `.tmp` file kept for 40 ms | Fixed | 5 of 117 | 5 of 117 (all at line 537) |

Every failure at line 537 came with such an early message.

## Later Results

While `gallery-telemetry-flake` was assessed, the whole `A2Ui.Core.Tests` project ran 760 more times on Windows with this fix. The watch test failed in 2 of these runs:

```text
1x  Watch mode did not regenerate after valid edit.    DesignTokenTests.cs:523
1x  Watch mode did not recover after malformed JSON.   DesignTokenTests.cs:542
```

- **Conditions**: both failures were in one series of 55 runs, with 9 processes on 6 CPUs, other test processes on the other CPUs, and `TEMP` on ReFS.
- **What is known**: the new CSS did not appear within the 5 seconds that the test waits. The version before the fix failed with the same two messages, because the tool dropped the edit.
- **What is not known**: whether the tool dropped the edit again, for example because Windows denied all three attempts, or whether something else went wrong. That series did not record the tool's messages.
- **Attempts to see it again**: 539 of the 760 runs recorded the tool's messages, 111 of them while other builds kept the disk busy. 359 more runs of the watch test alone recorded them too. It did not fail in any of them.

## Residual Risks

- **The watch test can still fail on a busy Windows machine**, as described above. This is rare: 2 of 760 runs.
- **Line 537 can still fail in theory**, if Windows denies all three attempts in a row and a `.tmp` file exists at that moment. This happened only in the last row above, where the conditions were made worse on purpose. It did not happen in any run of the unchanged fixed version.
- A program that keeps the CSS file open for longer than about 60 ms can still make the tool drop an edit. The assessment accepted this.
- GitHub's runners have run the fix only once.

**Found on the way, not part of this bug**: `GallerySharedServicesTests.GalleryTelemetryCollector_CapturesAll5SourcesMetricsAndCapsAt100Entries` failed in 1 of 46 runs of the committed version and in 2 of 46 runs of the fixed version, in the check with 12 processes. It does not use the token tool. The collector listens to the whole process and keeps 100 entries, so spans of tests that run in parallel can probably push out the ones it looks for. That is an assumption from reading the test and the collector (`samples/A2Ui.Gallery.Shared/Telemetry/GalleryTelemetryCollector.cs:136`). The test is not among the failures of the four recent failed CI runs.

## Recommendation

Keep the fix. It repairs the tool, and it makes the watch test fail much less often. Do not count the watch test as fully stable yet. If it fails again, record what the tool wrote to its error output, and run `/speckit-bug-assess` with that evidence. The gallery telemetry test now has its own assessment: `../gallery-telemetry-flake/assessment.md`.
