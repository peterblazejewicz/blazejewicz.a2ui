# Bug Fix: Two Avalonia video poster tests race the thread pool and fail intermittently in CI

- **Slug**: avalonia-poster-test-race
- **Fixed**: 2026-12-31
- **Assessment**: ./assessment.md
- **Status**: applied

## Summary

Both poster tests now wait until the UI reaches the state they assert, using the `PumpUiUntilAsync` helper that the class already had, instead of yielding once and hoping the background load has finished. The Tier 0/1 CI job now also prints the name, location, and assertion of each failed test.

## Changes

| File | Change | Notes |
|------|--------|-------|
| `tests/A2Ui.Avalonia.Tests/Catalog/MarkdownAndMediaParityTests.cs` | modified | Two waits replaced. Assertions unchanged. |
| `.github/workflows/ci.yml` | modified | Added `-p:TestingPlatformShowTestsFailure=true` to the Tier 0/1 `dotnet test` command. |

## Diff Highlights

```diff
         tcs.SetResult(bitmap);
-        await Task.Yield();
-        global::Avalonia.Threading.Dispatcher.UIThread.RunJobs();
+        await PumpUiUntilAsync(() => FindAll<Image>(card).FirstOrDefault()?.Source is not null).ConfigureAwait(true);
```

```diff
         failTcs.SetException(new InvalidOperationException("Network error"));
-        await Task.Yield();
-        global::Avalonia.Threading.Dispatcher.UIThread.RunJobs();
+        await PumpUiUntilAsync(() => FindAll<Image>(failCard).Count == 0).ConfigureAwait(true);
```

## Tests Added or Updated

- `MarkdownAndMediaParityTests.VideoCatalogEntry_SafePosterUrl_LoadsThumbnailCardAndPreservesBase64SummaryAsync` — waits until the poster `Image` has a `Source`.
- `MarkdownAndMediaParityTests.VideoCatalogEntry_BlockedOrFailingPoster_RemovesPlaceholderImageWithoutThrowingAsync` — waits until the placeholder `Image` is gone.

## Local Verification

- `pwsh -NoProfile -File tools/verify.ps1` (Windows) → exit 0, `verify: all steps passed`. Format ok, Release build 0 warnings and 0 errors, `A2Ui.Avalonia.Tests` 856 passed, 0 failed, 1 skipped.
- Loaded runs on Ubuntu 24.04 (WSL), SDK `11.0.101`, runtime `10.0.16`, built on Linux from a temporary copy. The load is the one in the assessment: 2 cores with 4 busy loops for the class, 4 cores with 6 busy loops for the full suite.

  | Test code | Scope | Runs | Runs with a failure |
  | --- | --- | --- | --- |
  | Fixed, first session | class | 33 | 0 |
  | Fixed, side by side with old | class | 25 | 0 |
  | Old, side by side with fixed | class | 24 | 16 |
  | Fixed, both sessions | full suite | 7 | 0 |

  In the 16 failing runs of the old code, only the two tests named in the assessment failed.
- CI switch, checked with a deliberately failing test that existed only in the temporary copy:
  - Without the property: only the path of the `.log` file is printed.
  - With the property: `ProbeFailingTests.cs(8): error test failed: ...Probe_DeliberateFailure_IsNamedInOutput (47ms): Assert.Equal() Failure: Values differ`, exit 1.
  - With the property and no matching tests, `--ignore-exit-code 8` still gives exit 0, so the assemblies that Tier 0/1 filters out completely still pass.
- `ci.yml` parses as YAML.
- Not verified: a run on GitHub Actions. The change has not been pushed.

## Deviations from Assessment

None. The assumption about `TestingPlatformShowTestsFailure` is now confirmed on Linux with a local `dotnet test` run of `A2Ui.Avalonia.Tests`.

## Follow-ups

- Decide whether the other `dotnet test` commands in `ci.yml` and in `tools/verify.{ps1,sh}` should get the same property (open question in the assessment).
- `VideoCatalogEntry_RapidABAPosterUpdates_FailingFirstLoadDoesNotCancelRetryAsync` still waits a fixed 25 ms before checking that nothing changed. It cannot fail from slowness, but on a slow machine it can pass without testing anything.
- `VideoCatalogEntry_BlockedOrFailingPoster_RemovesPlaceholderImageWithoutThrowingAsync` does not assert that the placeholder `Image` exists before the load fails, so it would also pass if the placeholder were never added. The old code had the same gap (raised by the `cupid:review` pass, which had no findings on the diff).
- The failures in run 51952896182 (2026-12-26) had another cause, which is still unknown.
