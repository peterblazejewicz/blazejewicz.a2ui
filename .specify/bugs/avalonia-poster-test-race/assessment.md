# Bug Assessment: Two Avalonia video poster tests race the thread pool and fail intermittently in CI

- **Slug**: avalonia-poster-test-race
- **Created**: 2026-12-31
- **Source**: https://github.com/peterblazejewicz/blazejewicz.a2ui/actions/runs/52963135926/job/163980630376 (plus pasted log text)
- **Source host / policy**: `github.com`, `allowlisted` (read with the `gh` CLI)
- **Verdict**: valid (test defect; no product defect found)
- **Severity**: medium

## Report (verbatim or summarized)

CI run 52963135926 on `main` (push of `89fa5ed`, 2026-12-31), job "Tier 0/1 (Format, Build, Tests)", step "Run non-E2E, non-Visual tests":

> `Failed! - Failed: 2, Passed: 854, Skipped: 1, Total: 857, Duration: 13s 680ms - A2Ui.Avalonia.Tests.dll (net10.0|x64)`
>
> `error run failed: Tests failed: '.../tests/A2Ui.Avalonia.Tests/bin/Release/net10.0/TestResults/A2Ui.Avalonia.Tests_net10.0_x64.log'`

- All other jobs in the run that executed passed. "Lockstep Pack" was skipped because it needs this job. The separate "Deploy GitHub Pages Showcase" workflow for the same commit succeeded.
- The two `Failed! - Failed: 0, ... Total: 0` lines for `A2Ui.Avalonia.VisualTests` and `A2Ui.Blazor.E2E.Tests` are not failures. The filters exclude every test in those assemblies, and `--ignore-exit-code 8` accepts the empty result.
- The console log does not name the two failed tests. The run has no artifacts, so the `.log` file that names them is gone.

## Symptom

Two tests in `A2Ui.Avalonia.Tests` fail intermittently on a busy machine. They should pass regardless of thread scheduling.

The failing push did not cause this. Its 8 commits (`5d6be07..89fa5ed`) change nothing in `src/A2Ui.Avalonia`, `src/A2Ui.Core`, or `tests/A2Ui.Avalonia.Tests`, and in the three previous push runs none of this assembly's 857 tests failed (856 passed, 1 skipped) on the same runner image (`ubuntu-26.04`, `20261214.36.1`) and runtime (`10.0.16`).

## Reproduction

Reproduced on Ubuntu 24.04 (WSL) with SDK `11.0.101` and runtime `10.0.16`, using the existing Release build output.

1. Build `tests/A2Ui.Avalonia.Tests` in Release.
2. Pin the test process to 2 cores with `taskset`, and run 4 busy loops on the same 2 cores.
3. Run `dotnet A2Ui.Avalonia.Tests.dll --filter-class '*MarkdownAndMediaParityTests'` repeatedly.

| Condition | Runs | Result |
| --- | --- | --- |
| Full suite, 4 cores, no added load | 10 | Neither poster test failed |
| `MarkdownAndMediaParityTests` only, 2 cores, 4 busy loops | 43 | Each of the two tests failed 12 times; 18 runs had a failure, 6 of them had both |
| Full suite, 4 cores, 6 busy loops | 6 | `VideoCatalogEntry_BlockedOrFailingPoster_...` failed once; no other test failed |

In the first row, `QuickstartSnippetTests.AvaloniaQuickstartSnippets_MatchFixturesAndAllDocs` failed in every run only because the temporary copy lacked `tests/A2Ui.Avalonia.Tests/Fixtures`. It passed once the folder was copied.

Failures observed:

- `VideoCatalogEntry_SafePosterUrl_LoadsThumbnailCardAndPreservesBase64SummaryAsync`, line 230: `Assert.Same() Failure`, expected the bitmap, actual `null`.
- `VideoCatalogEntry_BlockedOrFailingPoster_RemovesPlaceholderImageWithoutThrowingAsync`, line 336: `Assert.Empty() Failure`, the placeholder `Image` is still present.

## Suspected Code Paths

- `tests/A2Ui.Avalonia.Tests/Catalog/MarkdownAndMediaParityTests.cs:224-226` — completes the poster load, then waits with one `Task.Yield()` and one `Dispatcher.UIThread.RunJobs()` before asserting.
- `tests/A2Ui.Avalonia.Tests/Catalog/MarkdownAndMediaParityTests.cs:331-333` — the same wait after a failed poster load.
- `tests/A2Ui.Avalonia.Tests/Catalog/MarkdownAndMediaParityTests.cs:450-464` — `PumpUiUntilAsync`, the existing helper that pumps the UI until a condition holds. The class's other asynchronous poster tests use it and did not fail in any run. It was added after these two tests, which were not converted.
- `src/A2Ui.Avalonia/Catalog/Entries/DisplayCatalogEntries.cs:266-320` — `LoadPosterAsync` awaits the loader with `ConfigureAwait(false)` (`:275`), then returns to the UI thread through `Dispatcher.UIThread.InvokeAsync` (`:283`, `:310`). This is correct production behavior.

## Root Cause Hypothesis

Confidence: **high** for the race. It was reproduced, and the failure messages match the code.

Both tests complete a `TaskCompletionSource` created with `RunContinuationsAsynchronously`, and `LoadPosterAsync` awaits it with `ConfigureAwait(false)`. The rest of the load therefore runs on a thread-pool thread, which later posts the UI update to the dispatcher. Meanwhile the test yields once and drains the dispatcher once. If the pool thread has not posted its update by then, the drain finds nothing and the assertion sees the old state: no bitmap in the first test, a leftover placeholder in the second. CI makes this more likely because `dotnet test A2Ui.slnx` runs several test assemblies at the same time.

Confidence that these are the two tests that failed in CI: **high, but inferred**. The CI log does not name them. The evidence is that CI had exactly two failures, only these two tests use the single-yield wait, and no other test failed under load.

Not explained by this bug: run 51952896182 (2026-12-26) also had one failure in `A2Ui.Avalonia.Tests` and one in `A2Ui.Core.Tests`. These two poster tests were added on 2026-12-29 (`bc3fbbd`), so that failure had another cause. Its log does not name the tests either.

## Proposed Remediation

**Preferred**:

1. In both tests, replace the `Task.Yield()` + `RunJobs()` pair with the existing `PumpUiUntilAsync` helper, waiting for the state the test asserts:
   - line 225: until the poster `Image` has a non-null `Source`;
   - line 332: until the card contains no `Image`.

   Keep the assertions unchanged, so a real regression still fails after the helper's limit (200 attempts with a 5 ms delay, at least 1 second).
2. Make CI name failed tests: add `-p:TestingPlatformShowTestsFailure=true` before the `--` in the Tier 0/1 test command (`.github/workflows/ci.yml:36`). The repository uses the VSTest mode of `dotnet test`, where failures are summarized into a `.log` file by default and this property reports each failed test. `--output Detailed` does not help in this mode: Tier 3 already passes it (`ci.yml:152`), and its log shows no test names.

**Alternatives**:

- *Copy the Tier 3 step "Print WASM E2E test log on failure"* (`ci.yml:154-163`) to the Tier 0/1 job, looping over all test projects. It follows an existing pattern and prints the full log, but it adds a step where the property adds one argument, and no failed run has exercised it yet. The log file written on Windows is UTF-16, so check that `cat` prints it readably on the Linux runner.
- *Upload `TestResults/` as an artifact on failure* (as the Blazor E2E job does at `ci.yml:223`). It keeps the full log, but the names are one download away instead of in the console. It could be added as well.
- *Re-run the failed job only.* It would probably pass, but the race stays.
- *Remove `RunContinuationsAsynchronously` from the two tests.* Not recommended: the UI thread has a synchronization context, so a `ConfigureAwait(false)` continuation should still move to the thread pool. [ASSUMPTION: from .NET await behavior, not tested here. *Verification*, only if this alternative is chosen: run the loaded loop from Reproduction with the option removed.]

**Files likely to change**:

- `tests/A2Ui.Avalonia.Tests/Catalog/MarkdownAndMediaParityTests.cs`
- `.github/workflows/ci.yml`

**Tests to add or update**:

- Update the two tests above in `tests/A2Ui.Avalonia.Tests`. No new test is needed.
- Verify by repeating the loaded `MarkdownAndMediaParityTests` loop from Reproduction. With the observed rate (18 of 43 runs failing), 40 or more clean runs are strong evidence.
- Run the full Tier 0/1 gate (`tools/verify.ps1` or `tools/verify.sh`).

## Risks & Considerations

- No change to `src/`, public API, packages, or upstream references.
- `PumpUiUntilAsync` polls with a short delay. The constitution prefers signals over real-time sleeps in Tier 0/1 tests, but the helper waits on a condition, already exists in this class, and only uses the full limit when the test is going to fail. A signal-based wait is also possible without changing `src/`: the placeholder `Image` is in the card before the load completes (`DisplayCatalogEntries.cs:245-250`), so a test could listen for its `Source` change or its removal. That adds a second waiting style to a class that already has one, so the helper stays preferred. The signal-based wait was not tried.
- `VideoCatalogEntry_RapidABAPosterUpdates_FailingFirstLoadDoesNotCancelRetryAsync` waits a fixed 25 ms (line 422) before checking that nothing changed. It cannot fail from slowness, but on a slow machine it can pass without having tested anything. This is a separate weakness and not part of this fix.
- [ASSUMPTION] `-p:TestingPlatformShowTestsFailure=true` prints the test names in this repository's CI. It is documented by Microsoft and present in the restored `Microsoft.Testing.Platform.MSBuild` targets, but was not run here. *Verification*: run the Tier 0/1 command locally with one deliberately failing test, then revert that test.

## Open Questions

- Which way should CI name failed tests: the MSBuild property (preferred above), or a copy of the existing Tier 3 log-printing step?
- Should the same property be added to the other `dotnet test` commands in `ci.yml` and to `tools/verify.{ps1,sh}`, or only to the Tier 0/1 job?
