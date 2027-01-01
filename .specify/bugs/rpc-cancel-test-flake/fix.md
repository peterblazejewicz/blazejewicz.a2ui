# Bug Fix: The remote call cancel test repeats the call until it is sent

- **Slug**: rpc-cancel-test-flake
- **Fixed**: 2027-01-01
- **Assessment**: ./assessment.md
- **Status**: applied

## Summary

After it cancels a remote call, the test no longer waits a fixed 50 ms for the cleanup. It repeats the call until it is sent, so a slow cleanup on a busy machine cannot fail the test any more.

## Changes

| File | Change | Notes |
|------|--------|-------|
| `tests/A2Ui.Core.Tests/Rendering/SurfaceEvaluationSessionTests.cs` | modified | A loop with a limit replaces the fixed wait; the check for new warnings moved behind the loop |

No product code changed.

## Diff Highlights

```diff
         await cancelCts.CancelAsync().ConfigureAwait(true);
-        await Task.Delay(50, TestContext.Current.CancellationToken).ConfigureAwait(true);
-
-        Assert.Equal(warningCountBeforeCancel, logProvider.Entries.Count);
```

```diff
-        Assert.Null(retrySession.Resolve(cancelCallDv));
+
+        // The in-flight key is cleared on another thread after CancelAsync returns, and a wrong warning
+        // would be logged after that, so retry until a call is sent and wait once more after it.
+        for (int i = 0; i < 500 && cancelCalls.Count < 2; i++)
+        {
+            Assert.Null(retrySession.Resolve(cancelCallDv));
+            await Task.Delay(10, TestContext.Current.CancellationToken).ConfigureAwait(true);
+        }
+
         Assert.Equal(2, cancelCalls.Count);
+        Assert.Equal(warningCountBeforeCancel, logProvider.Entries.Count);
```

## Tests Added or Updated

- `SurfaceEvaluationSessionTests.ObserveRpcTaskAsync_LogsWarningOnFaultAndClearsInFlightSilentlyOnCancelAsync`: still pins that a cancelled call can be sent again and that a cancellation logs no warning. It no longer depends on how fast the cleanup is.

## Local Verification

The old test is the version from `cbca4b8`. It was added to a temporary copy, next to the changed test.

**Deliberate changes in the product**, 3 runs each:

| Product | Old test | Changed test |
| --- | --- | --- |
| As committed | passed | passed |
| Cleanup delayed by 200 ms | failed | passed |
| Cleanup does not remove the "in flight" mark | failed | failed |
| Cancellation is logged as a warning | failed | failed |
| Cancellation does not reach the call | failed | failed |
| Cancelled call is stored as failed | failed | failed |

The second row is the bug. The last four rows are real defects, which the test must find.

**On a busy machine**:

| Check | Old test | Changed test |
| --- | --- | --- |
| Linux (WSL), 48 processes on 6 CPUs for each version | 0 of 188 runs failed | 0 of 191 |
| Linux (WSL), 96 processes on 6 CPUs for each version | 1 of 289 runs failed | 0 of 309 |
| Windows, 16 processes on 2 CPUs | not run | 0 of 52 |
| Windows, the same, cleanup delayed by 200 ms | not run | 0 of 53 |
| Windows, 20 processes on 3 CPUs, cancellation logged as a warning | not run | 82 of 82, as it should |
| Windows, whole `A2Ui.Core.Tests`, 5 processes on 3 CPUs | not run | 0 of 31 |

The old test failed at the check from the report. That failure is too rare to prove the fix by counting runs. The proof is the delayed cleanup: the old test fails every time, and the changed test passes every time.

**Full gate**:

- Windows: `tools/verify.ps1` passed. Format clean, 0 warnings, and every test project passed (`A2Ui.Core.Tests`: 1,919 passed, 386 skipped).
- Linux (WSL): the format, build and test commands of the Tier 0/1 CI job passed, with 0 warnings (`A2Ui.Core.Tests`: 1,918 passed, 387 skipped).

## Deviations from Assessment

- None.

## Follow-ups

- Apps that call `RpcHandler.CancelSurfaceCalls` or `CancelAll` themselves can still meet the short gap before the cleanup is done (see Risks in the assessment). Not part of this fix.
- `tests/A2Ui.Avalonia.Tests/Catalog/MarkdownAndMediaParityTests.cs:420` has a fixed 25 ms wait that could hide a defect (see Related Findings in the assessment). Not part of this fix.
