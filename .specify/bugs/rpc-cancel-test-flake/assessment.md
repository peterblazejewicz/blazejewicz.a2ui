# Bug Assessment: The remote call cancel test waits a fixed 50 ms for work that can take longer

- **Slug**: rpc-cancel-test-flake
- **Created**: 2027-01-01
- **Source**: pasted text (a failure seen in a local test run while `gallery-telemetry-flake` was verified); no URL supplied
- **Verdict**: valid (test defect; no product defect was needed to explain it)
- **Severity**: low

## Report (verbatim or summarized)

`SurfaceEvaluationSessionTests.ObserveRpcTaskAsync_LogsWarningOnFaultAndClearsInFlightSilentlyOnCancelAsync` failed in 1 of 88 runs of the whole `A2Ui.Core.Tests` project on Linux (WSL), with 9 processes sharing 6 CPUs. The failing check was `SurfaceEvaluationSessionTests.cs:539`:

```csharp
Assert.Equal(2, cancelCalls.Count);
```

## Symptom

The test starts a remote call, cancels it, waits 50 ms, and repeats the call. It expects the repeated call to be sent to the agent. On a busy machine, the repeated call is sometimes not sent, and the test fails at random.

Severity rationale: only the test is affected, and it has never failed in CI. But it can turn CI red for changes that have nothing to do with it.

## Reproduction

**Every time**: in a temporary copy, delay the cleanup of a cancelled call (`SurfaceEvaluationSession.cs:1415`) by 200 ms. The test then fails at the same check, in 3 of 3 runs.

**Natural timing**: run only this test in many processes at once. The copies used here behave like the committed code. They also record when the cleanup finished, and after a failure they keep repeating the call for up to 5 s.

| System | Load | Failed runs | Cleanup took longer than 50 ms | Longest cleanup |
| --- | --- | --- | --- | --- |
| Linux (WSL) | 48 processes on 6 CPUs, two groups | 3 of 323 | 11 | 107 ms |
| Linux (WSL) | 36 processes on 6 CPUs | 0 of 180 | 0 | 42 ms |
| Windows | 30 processes on 5 CPUs | 0 of 142 | 5 | 85 ms |
| Windows | 16 processes on 2 CPUs | 0 of 61 | 2 | 388 ms |

- In all three failures, the cleanup was only late. The repeated call was sent 8, 9 and 68 ms after the failed check.
- Without a delay, the cleanup takes less than 1 ms (the median in every series).
- The whole project did not show the failure again: 0 of 194 runs on Linux and 0 of 191 on Windows.

## Suspected Code Paths

- `tests/A2Ui.Core.Tests/Rendering/SurfaceEvaluationSessionTests.cs:526-527`: cancels the call, then waits 50 ms.
- `tests/A2Ui.Core.Tests/Rendering/SurfaceEvaluationSessionTests.cs:538-539`: repeats the call and expects it to be sent.
- `src/A2Ui.Core/Rpc/RpcHandler.cs:848`: the pending call continues on a thread-pool thread after it is cancelled (`RunContinuationsAsynchronously`).
- `src/A2Ui.Core/Rendering/SurfaceEvaluationSession.cs:1413-1419`: removes the "in flight" mark of the cancelled call. This is the cleanup.
- `src/A2Ui.Core/Rendering/SurfaceEvaluationSession.cs:1255-1259`: while the mark is there, the same call is not sent again.

## Root Cause Hypothesis

Confidence: **high**.

`CancelAsync()` finishes when the call is marked as cancelled. The cleanup runs after that, on a thread-pool thread, and nothing tells the test when it is done. The test assumes that 50 ms are enough. On a busy machine, the system can pause the thread that does the cleanup for longer than that. The repeated call then still finds the "in flight" mark and is not sent.

Most late cleanups did not fail the test, because the wait of the test was late as well. This is why the failure is rare.

**No effect on users of the two renderers**: the gap matters only when the same call is repeated with the same cache after a cancellation. Both renderers drop the cache whenever they cancel the calls of a surface (`src/A2Ui.Avalonia/A2UiRenderer.cs:276-287` and `:292-310`, `src/A2Ui.Blazor/Components/A2UiSurface.razor.cs:375-390`). `RpcHandler` can also cancel calls without dropping the cache (`CancelSurfaceCalls`, `CancelAll`), but in `src/` this happens only when a surface is deleted (`src/A2Ui.Core/Rpc/RpcHandler.cs:179-183`).

## Proposed Remediation

**Preferred**: wait for the result instead of for a fixed time.

1. Remove the 50 ms wait.
2. Repeat the call in a loop until it is sent, with a wait of 10 ms after each attempt and at most 500 attempts. Then check that exactly 2 calls were sent. An attempt sends nothing while the mark is there, and the first attempt that sends a call sets the mark again. So the loop cannot send too many calls.
3. Move the check for new warnings behind the loop. The product removes the mark before it writes a warning (`SurfaceEvaluationSession.cs:1422-1430`), so the loop must also wait once after the attempt that succeeds.

Trials in the temporary copy:

| Product | Committed test | Changed test |
| --- | --- | --- |
| As committed | passed, 3 of 3 | passed, 3 of 3 |
| Cleanup delayed by 200 ms | failed, 3 of 3 | passed, 3 of 3 |
| Cleanup does not remove the mark | failed, 3 of 3 | failed, 3 of 3 |
| Cancellation is logged as a warning | failed, 3 of 3 | failed, 3 of 3; also 94 of 94 on a busy machine |
| Cancellation does not reach the call | failed, 3 of 3 | failed, 3 of 3 |
| Cancelled call is stored as failed | failed, 3 of 3 | failed, 3 of 3 |

The changed test still finds all four defects, and it no longer depends on the speed of the cleanup.

**Alternatives**:

- *Wait longer.* The longest cleanup took 388 ms, so a safe fixed wait would have to be long, and every run would pay for it.
- *Use `SpinWait.SpinUntil`, as `DesignTokenTests` does.* It blocks a thread-pool thread, and the cleanup needs one.
- *Let the product report when the cleanup is done.* This adds product code only for a test.

**Files likely to change**:

- `tests/A2Ui.Core.Tests/Rendering/SurfaceEvaluationSessionTests.cs`

**Tests to add or update**:

- `ObserveRpcTaskAsync_LogsWarningOnFaultAndClearsInFlightSilentlyOnCancelAsync`, as described above. No new test is needed.
- Check the fix with the delayed cleanup, under load, and with the four defects from the table.

## Risks & Considerations

- **A real defect is reported later**: if the repeated call is never sent, the test fails after 5 to 8 s instead of 50 ms.
- **The check for warnings still depends on a short wait**: a wrong warning that is written more than about 10 ms after the mark is removed would be missed. The committed test has the same kind of gap. It did not happen in 94 runs on a busy machine.
- **Apps that cancel calls themselves**: `RpcHandler.CancelSurfaceCalls` and `CancelAll` are public. If an app calls one of them and the surface renders again before the cleanup is done, that render does not send the call again. This was found by reading the code, not tried, and the fix proposed here does not change it.

## Related Findings

None of these is part of this bug.

- **An old CI failure is now explained.** Run 51952896182 (2026-12-26, `eea940f`) had one failed test each in `A2Ui.Core.Tests` and `A2Ui.Avalonia.Tests`, and its log does not name them. The reports of `avalonia-poster-test-race` and `core-scaling-test-flake` leave the cause open. Running that commit on Linux gives the same counts every time: `MediaUrlPolicy_AllowsSafeUrls("/images/logo.png")` and `IsSafeMediaUrl_AllowedUrls_ReturnsTrue("/assets/logo.png")` fail. `6b4a347` fixed this on the same day. It was not a flaky test.
- **Another fixed wait**: `tests/A2Ui.Avalonia.Tests/Catalog/MarkdownAndMediaParityTests.cs:420` waits 25 ms and then checks that nothing has changed. If the wait is too short, the test does not fail, but it can miss a defect. Found by reading the code, not tried.

## Open Questions

- None.
