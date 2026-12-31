# Bug Fix: AG-UI telemetry test counts only the spans of its own bridge

- **Slug**: agui-telemetry-span-flake
- **Fixed**: 2026-12-31
- **Assessment**: ./assessment.md
- **Status**: applied

## Summary

`ProcessLoop_EmitsA2UiAgUiTelemetrySpansAsync` now starts an `Activity` of its own and counts only the spans with that trace id. A loop that the previous test left behind has no such trace id, so it can no longer make the test fail. No product code changed.

## Changes

| File | Change | Notes |
|------|--------|-------|
| `tests/A2Ui.AgUi.Tests/AgentEventBridgeTests.cs` | modified | One test: starts an `Activity` before the bridge, and both `Assert.Single` conditions also compare the trace id |

## Diff Highlights

```csharp
using var listener = new TestActivityListener(A2UiAgUiTelemetry.ActivitySourceName);
// The listener records the spans of the whole process, and a bridge that another test did not wait for
// can still start its loop now. The spans of this bridge have the trace id of this activity.
using Activity testActivity = new Activity("test").Start();
```

```csharp
a => a.TraceId == testActivity.TraceId && a.OperationName == "EventBridge.ProcessLoop"
```

The condition for `EventBridge.DispatchEvent` changed in the same way.

## Tests Added or Updated

- `tests/A2Ui.AgUi.Tests/AgentEventBridgeTests.cs::ProcessLoop_EmitsA2UiAgUiTelemetrySpansAsync`: the bridge emits exactly one loop span and one dispatch span, whatever bridges of other tests do. The checks of kind, tags and status are unchanged.

## Local Verification

**Linux (WSL), at CI's exact path.** All variants ran the 18 tests of the project in the same order, with the `FlushAsync` test directly before the telemetry test.

| Reproduction | Committed test, failed runs | Edited test, failed runs |
| --- | --- | --- |
| Natural timing, 6 processes on 2 CPUs, 40 s | 41 of 132 | 0 of 133 |
| Every loop starts 30 ms late | 5 of 5 | 0 of 5 |

Every failure was in this test, with two loop spans found. In 6 of the 41 runs, and in all 5 late runs, the match indices were 0 and 2, as in CI. In the other 35 they were 1 and 2, because the leftover loop ended later.

**The test still finds a real defect.** With the edited test and a bridge that was changed, in temporary copies, to emit one span twice:

| Change in the bridge | Failed runs |
| --- | --- |
| Second `EventBridge.ProcessLoop` span | 5 of 5 |
| Second `EventBridge.DispatchEvent` span | 5 of 5 |

**Windows.** `tools/verify.ps1` passed: format clean, Release build with 0 warnings, all Tier 0/1 tests passed (`A2Ui.AgUi.Tests`: 18 of 18).

The temporary copies were deleted.

## Deviations from Assessment

None. The second check in the table above (`EventBridge.DispatchEvent`) goes beyond what the assessment asked for, because that condition changed too.

## Follow-ups

- CI on `main` stays red until the failed job of run 53000352121 is rerun or a new push passes.
- `FlushAsync_WhenNotStartedOrAfterDispose_ThrowsInvalidOperationExceptionAsync` still leaves its loop running when it ends. This is harmless now. A new test that counts bridge spans needs the same trace id filter.
