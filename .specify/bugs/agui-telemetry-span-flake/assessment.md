# Bug Assessment: AG-UI telemetry test counts a span that belongs to the previous test

- **Slug**: agui-telemetry-span-flake
- **Created**: 2026-12-31
- **Source**: pasted text (failure in GitHub Actions run 53000352121, commit `5be7edb`); no URL supplied
- **Verdict**: valid (test defect; the bridge emits the correct spans)
- **Severity**: medium

## Report (verbatim or summarized)

Job "Tier 0/1 (Format, Build, Tests)" on Linux:

```text
AgentEventBridgeTests.cs(527): error test failed:
AgentEventBridgeTests.ProcessLoop_EmitsA2UiAgUiTelemetrySpansAsync (39ms):
Assert.Single() Failure: The collection contained 2 matching items
Collection: [EventBridge.ProcessLoop 0.339 ms, EventBridge.DispatchEvent 0.165 ms, EventBridge.ProcessLoop 0.697 ms]
Match indices: 0, 2
```

The collection line is shortened. The other 17 tests of the project passed.

## Symptom

The test starts one bridge and expects one `EventBridge.ProcessLoop` span. Sometimes it finds two, and the job fails.

Severity rationale: users are not affected. But the failure is random, it makes CI red for changes that have nothing to do with it, and the "Lockstep Pack" job is then skipped. It happened in 1 of the 10 CI runs that executed this test. The commits in the failed run do not touch `A2Ui.AgUi`, its tests, or the test helpers.

## Reproduction

Natural timing, on Linux:

1. Build `tests/A2Ui.AgUi.Tests` in Release.
2. Run the whole test project repeatedly, with 6 processes sharing 2 CPUs (`taskset -c 0,1`).
3. Use a folder where the test order puts `FlushAsync_WhenNotStartedOrAfterDispose_ThrowsInvalidOperationExceptionAsync` directly before the telemetry test. The order depends on the folder path. At CI's path (`/home/runner/work/blazejewicz.a2ui/blazejewicz.a2ui/`) it does.
4. The test fails in 19 of 72 runs, always in this test.

Every time: in a temporary copy, let each loop start 30 ms late (`Thread.Sleep(30)` at the start of the `Task.Run` delegate in `AgentEventBridge.Start`). The test then fails in 5 of 5 runs with the same match indices as in CI (0 and 2).

## Suspected Code Paths

- `tests/A2Ui.AgUi.Tests/AgentEventBridgeTests.cs:519-530`: the test counts spans by name only, so it also counts spans of other bridges.
- `tests/A2Ui.TestHelpers/TestActivityListener.cs`: the listener receives the spans of the whole process, not only those of the test that created it.
- `tests/A2Ui.AgUi.Tests/AgentEventBridgeTests.cs:323-324`: the test that runs just before calls `Start()` and then `Dispose()`, and does not wait for the loop.
- `src/A2Ui.AgUi/AgentEventBridge.cs:100`: `Start()` queues the loop on the thread pool, so it can begin later. `Dispose()` (`:107`) cancels the loop but does not wait for it. `DisposeAsync()` (`:125`) does wait.

## Root Cause Hypothesis

Confidence: **high**, reproduced in both ways above.

The previous test starts a loop and disposes the bridge at once. On a busy machine, the loop begins only after that test has ended and the telemetry test has registered its listener. The loop then opens its span (`AgentEventBridge.cs:225`), sees that it is cancelled, and ends. The listener records that span too.

The loop must *begin* after the listener is registered. A loop that began earlier has no span, because `StartActivity` returns null when nobody listens. That is why the other tests that do not wait for their loop cause no failure: they flush the bridge first, so their loop has already begun.

The two tests do not run in parallel. They are in the same class, and one simply leaves work behind.

## Proposed Remediation

**Preferred**: count only the spans that belong to the test. Start an `Activity` in the test before the bridge starts, and add its `TraceId` to both `Assert.Single` conditions. The loop's span gets the same trace id, because `Task.Run` carries the current activity along. Most other tests that search recorded spans already filter by the surface id, for a similar reason: "filter by surface id to stay isolated from any cross-test-class parallelism" (`tests/A2Ui.Core.Tests/TelemetryScenarioTests.cs:107-108`). The A2A client tests filter by `http.url` (`tests/A2Ui.Avalonia.Tests/ShellParityTests.cs:149`, `:251`). The spans of the bridge have no such tag, so the trace id takes its place.

**Alternatives**:

- *Wait for the loop in the previous test* (`await bridge.Completion` after `Dispose()`). One line, and it also works. But it protects only against this one test. A later test that leaves a loop behind would bring the failure back.
- *Pass the token to `Task.Run`, so that a cancelled loop never begins.* This changes the product for a test problem: `Completion` would end as cancelled instead of completed.
- *Expect at least one span.* The test would then no longer notice a bridge that emits its span twice.

Both the preferred fix and the first alternative were tried in temporary copies, at CI's path and with the same test order:

| Variant | Natural timing, failed runs | Loops start 30 ms late, failed runs |
| --- | --- | --- |
| Current code | 19 of 72 | 5 of 5 |
| Preferred: filter by trace id | 0 of 77 | 0 of 5 |
| Alternative: wait in the previous test | 0 of 70 | 0 of 5 |

**Files likely to change**:

- `tests/A2Ui.AgUi.Tests/AgentEventBridgeTests.cs`

**Tests to add or update**:

- `ProcessLoop_EmitsA2UiAgUiTelemetrySpansAsync`, as described above. No new test is needed.
- Check the fix with both reproductions above, and check that the test still fails when the bridge emits a second `EventBridge.ProcessLoop` span of its own.

## Risks & Considerations

- **Test strength**: the test still checks for exactly one span of each kind, with the same tags and status. It would also fail if the bridge stopped passing on the caller's trace, which is reasonable to expect from it.
- **Path-dependent order**: a passing run in another folder proves little, because the order can differ there. Compare variants at the same path.
- **Product code**: no change. A bridge that is disposed right after `Start()` can still emit one short span afterwards. That is harmless.

## Open Questions

- None.
