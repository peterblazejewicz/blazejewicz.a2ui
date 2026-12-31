# Bug Verification: Two Avalonia video poster tests race the thread pool and fail intermittently in CI

- **Slug**: avalonia-poster-test-race
- **Tested**: 2026-12-31
- **Assessment**: ./assessment.md
- **Fix**: ./fix.md
- **Result**: verified

## Summary

The poster test race no longer reproduces: 60 of 60 runs under the assessment's CPU load were clean, where the old code failed in 16 of 24 (see `fix.md`). No regression from the fix was found.

The full Tier 0/1 command is still not reliable on 4 cores. A different, older test in `A2Ui.Core.Tests` failed in 4 of 7 runs. This fix does not touch it, but it can turn the same CI job red. See Residual Risks.

## Checks Performed

Linux checks ran on Ubuntu 24.04 (WSL), SDK `11.0.101`, runtime `10.0.16`, on a fresh Release build of the current uncommitted working tree in a temporary copy.

| Check | Command / Action | Result | Notes |
|-------|------------------|--------|-------|
| Reproduction (post-fix) | `MarkdownAndMediaParityTests` in a loop, 2 cores with 4 busy loops, 5 instances | pass | 60 runs, 0 failures |
| Reproduction, full suite | `A2Ui.Avalonia.Tests` without E2E and Visual, 4 cores with 6 busy loops | pass | 2 runs, 0 failures |
| Updated tests still catch a defect | In a second copy, `LoadPosterAsync` changed so that it never shows the bitmap and never removes a failed placeholder | pass | Both updated tests failed as they should, as did 3 other poster tests |
| CI command, `A2Ui.Avalonia.Tests` | The exact Tier 0/1 command from `ci.yml`, on 4 cores | pass | 7 runs, 856 passed and 1 skipped each time |
| CI command, whole solution | Same 7 runs | fail (unrelated) | 4 of 7 runs exited 1, each time because of one `A2Ui.Core.Tests` scaling test |
| Regression suite (Windows) | `pwsh -NoProfile -File tools/verify.ps1` | pass | `verify: all steps passed` |
| Lint / build | Part of `tools/verify.ps1`, plus the Linux solution build | pass | Format ok, 0 warnings, 0 errors |
| CI names failed tests | Output of the failing runs above | pass | The new switch named the failing test, file, line, and message |
| GitHub Actions run | n/a | not-run | The change is not committed or pushed |

## Output Excerpts

Loaded reproduction:

```text
## class: runs=60 clean=60 totals:      60   failed: 0;     60   total: 23;
```

Updated tests against the deliberately broken poster code:

```text
failed ...VideoCatalogEntry_BlockedOrFailingPoster_RemovesPlaceholderImageWithoutThrowingAsync
  Assert.Empty() Failure: Collection was not empty
failed ...VideoCatalogEntry_SafePosterUrl_LoadsThumbnailCardAndPreservesBase64SummaryAsync
  Assert.Same() Failure: Values are not the same instance
```

Unrelated failure, from a run with no other load on the machine:

```text
ConformanceMessageProcessorTests.cs(347): error test failed: ...ConformanceYaml_MessageProcessorScaling_GrowthBound
Scaling ratio for 'test_scaling_process_single_component_messages_relaxed_v10' exceeded limit: 800/200 ratio=17.03 > max_ratio=8
```

## Residual Risks

- **A second intermittent test can fail the same CI job.** `ConformanceMessageProcessorTests.ConformanceYaml_MessageProcessorScaling_GrowthBound` (`tests/A2Ui.Core.Tests/ConformanceMessageProcessorTests.cs:347`) measures wall-clock time at two payload sizes and fails when the ratio is above 8.
  - It failed in 2 of 3 runs while other test loops used other cores, and in 2 of 4 runs with no other load. The measured ratios were 8.07, 11.35, 12.92, and 17.03.
  - It dates from 2026-12-25 (`72f186a`), and this fix changes nothing in `A2Ui.Core` or its tests.
  - The cause is not determined. It may be timing noise, or processing time may really grow faster than linearly. A failure message in the same file (`:312`) says that `SurfaceManager.HandleUpdateComponents` copies `surface.Components` for each message.
  - It may explain the one `A2Ui.Core.Tests` failure in run 51952896182 (2026-12-26). That log does not name the test, so this is a guess.
  - The hosted runner may behave differently: `A2Ui.Core.Tests` passed there in the last eight push runs.
- The fix has not run on GitHub Actions yet.

## Recommendation

Close this bug once the change has been pushed and the Tier 0/1 job shows `A2Ui.Avalonia.Tests` passing. Open a separate bug for the scaling test with `/speckit-bug-assess`, because it can fail the same job at any time and should not be mistaken for this race coming back.
