# Bug Fix: Composition validation checks only the edges that an update changes

- **Slug**: composition-validation-quadratic
- **Fixed**: 2026-12-31
- **Assessment**: ./assessment.md
- **Status**: applied

## Summary

On a surface with composition constraints, `updateComponents` copied and validated the whole surface for every message. It now checks only the parent-child edges that the message changes, and runs the full validation only when that check does not pass. Decisions and errors stay the same.

## Changes

| File | Change | Notes |
|------|--------|-------|
| `src/A2Ui.Core/Surfaces/Surface.cs` | modified | Keeps an index from each child to the components that reference it, only when constraints are set. New internal `KeepsValidComposition` checks the changed edges. Setting `ComponentConstraints` clears the index. |
| `src/A2Ui.Core/Surfaces/SurfaceManager.cs` | modified | `HandleUpdateComponents` skips the full validation when `KeepsValidComposition` returns true. |
| `src/A2Ui.Core/Validation/CompositionValidator.cs` | modified | New internal `IsAllowed` checks one parent-child pair. `ExtractChildEdges` is internal, and the full error path is built only for an error. |
| `tests/A2Ui.Core.Tests/ConformanceMessageProcessorTests.cs` | modified | Upstream's composition scaling case is active. The code for the missing fixture is removed. |
| `tests/A2Ui.Core.Tests/CompositionValidatorTests.cs` | added tests | Three tests, listed below. |

There is no change to the public API, to packages, or to the upstream files in `conformance/`.

## Diff Highlights

```csharp
if (surface.ComponentConstraints?.Count > 0 && !surface.KeepsValidComposition(uc.Components))
{
    // the full validation, unchanged
```

## Tests Added or Updated

- `ConformanceMessageProcessorTests.ConformanceYaml_MessageProcessorScaling_GrowthBound`, composition case: processing 4,000 messages allocates at most 8 times as much as processing 1,000. The payload, sizes, and limit come from upstream. The catalog is written in the test.
- `CompositionValidatorTests.UpdateComponents_ChildChangesTypeUnderParentOutsideTheMessage_IsRejected`: a parent that is not in the message is still checked.
- `CompositionValidatorTests.UpdateComponents_AfterConstraintsChange_ChecksComponentsAlreadyOnTheSurface`: new constraints lead to a full validation.
- `CompositionValidatorTests.UpdateComponents_RandomUpdates_MatchFullValidation`: 12,000 random updates with fixed seeds give the same decision, error code, path, and message as a full validation.

## Local Verification

- Before the fix, the composition scaling case failed with a ratio of 15.64 (limit 8). The three new behavior tests passed, so they describe what must not change.
- `tools/verify.ps1` on Windows: passed. Format is clean, the Release build has 0 warnings, and `A2Ui.Core.Tests` has 1,918 passed and 386 skipped.
- The new code was broken in ten different ways in temporary copies, such as removing the parent check, the root check, or the index reset. The new tests failed for each of them.
- A longer random comparison in a temporary copy: 3,807,640 updates, of which 1,088,227 were rejected, with 0 mismatches.
- Time measured by hand, because the scaling test measures only allocated bytes. Three runs on a quiet machine:

| Messages | No constraints | Constraints, after the fix | Constraints, full validation forced |
| --- | --- | --- | --- |
| 1,000 | 14 to 16 ms | 14 to 15 ms, 3.3 MB | 122 ms, 185 MB |
| 4,000 | 57 to 121 ms | 57 to 72 ms, 13 MB | 1,871 ms, 2,867 MB |

- Not run: Linux and GitHub Actions.
- `cupid:review` of the change: no defects, two optional suggestions. Both are correct and neither is applied; see Follow-ups.

## Deviations from Assessment

- The index is never cleaned when a component drops a child. This is less code than the prototype. An outdated entry can only cause a full validation, never a wrong decision, and components are never removed from a surface.
- `Surface.GetRootComponents` still reads child references itself. The new code uses `ExtractChildEdges`, so there is no third copy, and changing `GetRootComponents` was not needed.

## Follow-ups

- Rejected updates still run a full validation, so many rejected messages stay expensive: about 0.5 s for 4,000. The assessment accepted this.
- The composition rule is written twice: in `IsAllowed` and in `Validate` (`src/A2Ui.Core/Validation/CompositionValidator.cs:163-164`, `:199-201`, `:217-219`). The random comparison test fails if the two disagree on `allowedParents` or `allowedChildren`. If a new kind of rule is added, put it in both places and in that test.
- `ChildEdge` now has the same shape as `AdditionalChildReference`. Merging them, together with the child reading in `Surface.GetRootComponents`, would touch three component files outside this fix.
- The check assumes that a constraints dictionary is not changed after it is assigned to a surface. Nothing in the repository does that.
- The product still cannot enable composition constraints, and Core does not validate cycles. See Related Findings in the assessment.
- `DesignTokenTests.RunWatch_RegeneratesOnValidEdit_SurvivesMalformedJson_AndExitsZeroOnCancelAsync` failed in several temporary copies while 12 test processes ran at once, including in the copy with the correct code. It reads a CSS file while the watcher replaces it (`tests/A2Ui.Core.Tests/DesignTokenTests.cs:524`), which Windows can refuse. It is not related to this change, and it passed in the gate.
- `CHANGELOG.md` has no entry, because users cannot reach the changed path yet.
