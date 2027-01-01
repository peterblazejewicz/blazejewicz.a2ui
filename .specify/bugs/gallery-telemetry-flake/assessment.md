# Bug Assessment: The gallery telemetry test also counts the telemetry of tests that run next to it

- **Slug**: gallery-telemetry-flake
- **Created**: 2027-01-01
- **Source**: pasted text (failures seen in local test runs while `design-token-watch-flake` was verified); no URL supplied
- **Verdict**: valid (test defect; no defect in the collector was needed to explain it)
- **Severity**: low

## Report (verbatim or summarized)

`GallerySharedServicesTests.GalleryTelemetryCollector_CapturesAll5SourcesMetricsAndCapsAt100Entries` failed in 3 of 92 runs of the whole `A2Ui.Core.Tests` project, with 12 processes at once per version:

```text
Assert.Single() Failure: The collection did not contain any matching items    GallerySharedServicesTests.cs:251
Assert.Contains() Failure: Filter not matched in collection                   GallerySharedServicesTests.cs:279
Assert.True() Failure                                                         GallerySharedServicesTests.cs:283
```

## Symptom

The test creates a `GalleryTelemetryCollector`, emits its own spans and measurements, and expects to find them. On a busy machine, some of them are missing, or the number of active surfaces is lower than expected, and the test fails at random.

Severity rationale: only the test is affected. It has not failed in CI so far: it passed on Linux and on Windows in all 6 push runs since it was added (`f370f7e`). But it can turn CI red for changes that have nothing to do with it.

## Reproduction

**Natural timing**: run the whole `A2Ui.Core.Tests` project repeatedly, with 9 processes sharing 6 CPUs.

| System | Failed runs |
| --- | --- |
| Windows (five series) | 16 of 594 |
| Linux (WSL), at CI's exact path | 4 of 69 |

**More often**: run only `GallerySharedServicesTests` together with two temporary test classes that create and delete surfaces for 3 s. It then failed in 36 of 126 runs.

The failure is not new. At `89fa5ed`, before the recent commits that changed tests which send thousands of messages, it failed in 3 of 75 runs on Linux, under the same conditions as the 4 of 69 above.

## Suspected Code Paths

- `tests/A2Ui.Core.Tests/GallerySharedServicesTests.cs:19`: the class has no collection, so xUnit runs it at the same time as other test classes.
- `tests/A2Ui.Core.Tests/GallerySharedServicesTests.cs:248-251`, `:275-283`: the checks that fail.
- `samples/A2Ui.Gallery.Shared/Telemetry/GalleryTelemetryCollector.cs:56-79`: the collector listens to the five A2UI sources and the `A2Ui.Core` meter of the whole process. This is its purpose.
- `samples/A2Ui.Gallery.Shared/Telemetry/GalleryTelemetryCollector.cs:135-139`: it keeps the newest 100 entries and drops the oldest.

## Root Cause Hypothesis

Confidence: **high**.

Other test classes in the same process use `SurfaceManager`, which emits to the same source and meter. The collector records that too:

- **Missing entries (lines 251 and 279)**: if other tests emit about 100 spans between the test's own spans and its snapshot, they push out the entries the test looks for. Recorded failures show this: the collection is filled with `Surface.UpdateComponents` entries of other tests, each a few microseconds long.
- **Too few active surfaces (line 283)**: another test deletes surfaces that it created before the collector started. The collector sees only the "-1" measurements.

The problem was partly known. Commit `a7bcf3f` replaced the exact checks of the counters after `Clear()` with looser ones because of parallel tests, and the comment at line 277 explains the `>=` checks in the same way. The entries were not covered.

## Proposed Remediation

**Preferred**: run this test class on its own, and make its counter checks exact again.

1. Put `GallerySharedServicesTests` in a collection with `DisableParallelization = true`. xUnit runs such a collection when no other tests run. The repository already does this for other classes (`tests/A2Ui.Avalonia.Tests/Themes/DualThemeCompatibilityTests.cs:23-34`).
2. Replace the six loose counter checks with exact ones: 3 errors, 7 operations and 1 active surface before `Clear()`, and 0 for each of them after it. Remove the two comments about parallel tests, because they are no longer true.

Step 2 is worth doing because the loose checks miss real errors. With a collector that counts every error twice, the test passes today and fails with the exact checks.

Trials in temporary copies:

| Variant | Conditions | Failed runs |
| --- | --- | --- |
| Step 1 only | Windows, natural timing | 0 of 56 |
| Step 1 only | Linux at CI's path, natural timing | 0 of 64 |
| Step 1 only | Windows, with the two busy test classes | 0 of 90 |
| Steps 1 and 2 | Windows, natural timing | 0 of 110 |
| Steps 1 and 2 | Windows, with the two busy test classes | 0 of 53 |

The project did not become slower: 1.55 s with and without the change.

**Alternatives**:

- *Move only this test to a class of its own.* The other tests of the class could then still run in parallel. But that moves code for no measurable gain.
- *Let the collector ignore other telemetry, or keep more entries, in tests.* This changes sample code only for a test.
- *Repeat the test until it passes.* This hides real errors.

**Files likely to change**:

- `tests/A2Ui.Core.Tests/GallerySharedServicesTests.cs`

**Tests to add or update**:

- `GalleryTelemetryCollector_CapturesAll5SourcesMetricsAndCapsAt100Entries`, as described above. No new test is needed.
- Check the fix with both reproductions, and check that the test fails when the collector counts a measurement twice.

## Risks & Considerations

- **Work left behind by earlier tests**: a background task that still emits telemetry after its test has ended could disturb this test even when it runs alone. This did not happen in any trial run.
- **Exact checks**: a later test that emits to the `A2Ui.Core` meter from the same collection would not disturb it, because tests in one collection never run at the same time.
- **Other projects**: the gallery tests in `A2Ui.Avalonia.Tests` and `A2Ui.Blazor.Tests` use the same collector, but only check that something was recorded. They are not affected.

## Related Findings

Neither is part of this bug.

- **Gallery counter**: `GalleryTelemetryCollector.Clear()` also sets the number of active surfaces to 0, although the surfaces still exist. If a surface is deleted afterwards, the gallery can show "Active: -1". Found by reading the code, not tried.
- **The watch test of `design-token-watch-flake` still failed twice**: with that fix in place, it failed in 2 of 806 runs of the whole project on Windows, at `DesignTokenTests.cs:523` and `:542` ("did not regenerate", "did not recover"). Both were in one series. The tool's messages were not recorded in that series, and the failure did not come back in 539 later runs that recorded them. The cause is not known, so it is open whether this is the same bug. Both failures are recorded in `../design-token-watch-flake/test.md`.

## Open Questions

- None.
