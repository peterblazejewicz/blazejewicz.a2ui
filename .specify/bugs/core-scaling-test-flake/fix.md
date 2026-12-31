# Bug Fix: Core message-processing scaling test compares allocated bytes instead of time

- **Slug**: core-scaling-test-flake
- **Fixed**: 2026-12-31
- **Assessment**: ./assessment.md
- **Status**: applied

## Summary

`ConformanceYaml_MessageProcessorScaling_GrowthBound` compared two wall-clock times of a few milliseconds and failed at random. It now compares the bytes that the test thread allocates while it processes the two payloads, which is option (a) in the assessment's Open Questions. The repository owner was shown options (a) to (c) and chose (a) by starting this fix.

## Changes

| File | Change | Notes |
|------|--------|-------|
| `tests/A2Ui.Core.Tests/ConformanceMessageProcessorTests.cs` | modified | `ExecuteScalingCase` compares allocated bytes. `MeasureAllocatedBytes` replaces `MeasureMedianTicks`. The unused `System.Diagnostics` import is removed. |

The payloads, sizes, and `max_ratio` still come from the upstream YAML file. The warm-up run is kept. Nothing in `src/` or `conformance/` changed.

## Diff Highlights

```csharp
long before = GC.GetAllocatedBytesForCurrentThread();
RunScalingIteration(messages, strictMode, compositionSchema);
return GC.GetAllocatedBytesForCurrentThread() - before;
```

## Tests Added or Updated

- `ConformanceMessageProcessorTests.ConformanceYaml_MessageProcessorScaling_GrowthBound` (two cases): processing 800 single-component messages allocates at most 8 times as much as processing 200.
- `ConformanceMessageProcessorTests.ConformanceYaml_MessageProcessorScaling_MissingFixtures` uses the same helper. It stays explicit, because its upstream fixture is not synced, and it was not run.

## Local Verification

- `tools/verify.ps1` on Windows: passed. Format is clean, the Release build has 0 warnings, and `A2Ui.Core.Tests` has 1,914 passed and 387 skipped.
- The Tier 0/1 (browser-free tests) command from `.github/workflows/ci.yml:36` on Linux (WSL), in three copies at the same time with 4 cores each: 12 of 12 runs passed. Before the fix, 4 of 7 runs failed.
- The check can still fail: in a temporary copy, `HandleUpdateComponents` was changed to copy the surface's component dictionary for every message. Both cases failed in 3 of 3 runs, with a ratio of 10.35 each time.
- Not run: GitHub Actions, because the change is not pushed.
- `cupid:review` of the change: no findings. It asked whether the smaller margin described below is acceptable.

## Deviations from Assessment

- The assessment expected a ratio of about 15 for the deliberately broken copy. The measured ratio is 10.35. The figure of 15.413 came from the existing constrained path, which also builds a list and runs the composition validator for every message. A single dictionary copy allocates less, so the constant cost per message weighs more.
- The margin for that lighter defect is therefore smaller than the assessment says. The largest variation seen in the suite lowered the ratio by about one quarter (2.93 instead of 3.895). That would move 10.35 to about 7.8, so a single run could miss such a defect. Most runs would still report it.

## Follow-ups

- Known limit, accepted with option (a): the check does not notice code that walks the whole surface for every message without allocating.
- The quadratic cost of composition validation (`src/A2Ui.Core/Surfaces/SurfaceManager.cs:884-897`) is still there. Fix it before composition constraints are enabled in the product.
- `GallerySharedServicesTests.GalleryTelemetryCollector_CapturesAll5SourcesMetricsAndCapsAt100Entries` failed once during the assessment, under heavier parallel load than normal. It did not fail in the 12 runs above.
- `../avalonia-poster-test-race/test.md` says that `A2Ui.Core.Tests` passed in the last eight push runs on GitHub. The correct count is seven push runs and one pull request run.
