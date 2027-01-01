# Bug Fix: The gallery telemetry test runs alone and checks exact counters

- **Slug**: gallery-telemetry-flake
- **Fixed**: 2027-01-01
- **Assessment**: ./assessment.md
- **Status**: applied

## Summary

The test class of the gallery telemetry collector no longer runs at the same time as other tests, so their telemetry cannot disturb it. Its counter checks are exact again and now catch counting errors that the loose checks missed.

## Changes

| File | Change | Notes |
|------|--------|-------|
| `tests/A2Ui.Core.Tests/GallerySharedServicesTests.cs` | modified | New collection `GallerySharedServicesCollection` with `DisableParallelization = true`; six exact counter checks |

No product or sample code changed.

## Diff Highlights

```csharp
// The telemetry collector records the whole process, so no other test may run at the same time.
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class GallerySharedServicesCollection
{
    public const string Name = "GallerySharedServices";
}

[Collection(GallerySharedServicesCollection.Name)]
public sealed class GallerySharedServicesTests
```

```diff
-        Assert.True(snapshot.ErrorCount >= 3);
-        Assert.True(snapshot.SurfaceOperationCount >= 7);
-        Assert.True(snapshot.ActiveSurfaces >= 1);
+        Assert.Equal(3, snapshot.ErrorCount);
+        Assert.Equal(7, snapshot.SurfaceOperationCount);
+        Assert.Equal(1, snapshot.ActiveSurfaces);
```

The three checks after `Clear()` now expect 0.

## Tests Added or Updated

- `GallerySharedServicesTests.GalleryTelemetryCollector_CapturesAll5SourcesMetricsAndCapsAt100Entries`: now also pins the exact counter values, before and after `Clear()`.

## Local Verification

The version before the fix is `ff5e1d0`. Both versions ran at the same time, on separate CPUs of the same number. In the first two checks they also swapped CPUs during the run.

| Check | Before the fix | With the fix |
| --- | --- | --- |
| Whole `A2Ui.Core.Tests`, 9 processes on 6 CPUs, Windows | 6 of 77 runs failed | 0 of 72 |
| The same, on Linux (WSL) at CI's exact path | 4 of 88 runs failed | 0 of 85 |
| This class next to two temporary test classes that create and delete surfaces for 3 s, Windows | 11 of 31 runs failed | 0 of 30 |

All failures were in this test, at the three lines from the assessment (`:251`, `:279`, `:283`).

**Broken collectors.** In temporary copies, the collector was broken on purpose in six ways. The old test passed every time; the new test failed every time, at the matching check:

| Defect in the collector | Old test | New test |
| --- | --- | --- |
| Errors counted twice | passed | failed |
| Operations counted twice | passed | failed |
| Active surfaces never go down | passed | failed |
| `Clear()` leaves one error | passed | failed |
| `Clear()` leaves one operation | passed | failed |
| `Clear()` leaves active surfaces at -1 | passed | failed |

**Full gate**: `tools/verify.ps1` passed. Format clean, 0 warnings, and every test project passed (`A2Ui.Core.Tests`: 1,919 passed, 386 skipped).

## Deviations from Assessment

- None in the code. The assessment asks to remove the two comments about parallel tests. They are removed, and one new comment at the collection says why the class must run alone.

## Follow-ups

- The gallery can probably show "Active: -1" when a surface is deleted after the telemetry was cleared (see Related Findings in the assessment). Not part of this fix.
