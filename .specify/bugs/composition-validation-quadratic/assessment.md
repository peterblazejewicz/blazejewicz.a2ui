# Bug Assessment: Composition validation walks the whole surface for every updateComponents message

- **Slug**: composition-validation-quadratic
- **Created**: 2026-12-31
- **Source**: follow-up from `../core-scaling-test-flake/assessment.md` (Related Findings); no URL supplied
- **Verdict**: valid
- **Severity**: low while composition constraints cannot be enabled in the product; it would be medium once they can

## Report (verbatim or summarized)

From the earlier assessment:

> **A real quadratic path exists, but no product code reaches it today.** With upstream's real fixture (`conformance/test_data/catalogs/composition_catalog_v1_0.json`), the skipped case `test_scaling_process_single_component_messages_composition_v10` failed with a ratio of 20.88: 0.33 s for 1,000 messages and 6.97 s for 4,000.

## Symptom

When a surface has composition constraints (`allowedParents`, `allowedChildren`), every `updateComponents` message copies and checks the whole surface. A surface that arrives in many small messages, as an agent streams it, therefore costs time and memory that grow with the square of its size.

Upstream expects linear growth: "A message that adds a child to a container checks the constraints the child changes, rather than every child of the container" (`conformance/core/message_processor_scaling.yaml`, composition case).

Severity rationale: no user is affected today, because only tests can set the constraints (see Related Findings). Small surfaces stay cheap even with constraints: 200 messages take about 20 ms in total.

## Reproduction

1. Save upstream's fixture as `conformance/test_data/catalogs/composition_catalog_v1_0.json` in a temporary copy of the repository. The file is the same at the last synced upstream commit (`dcc9f182`) and on upstream `main`.
2. Build `tests/A2Ui.Core.Tests` in Release.
3. Run the explicit test `ConformanceYaml_MessageProcessorScaling_MissingFixtures` (`--explicit only`).
4. It fails: `4000/1000 ratio=15.64 > max_ratio=8`. This happened in 3 of 3 runs, with 216 MB allocated for 1,000 messages and 3,375 MB for 4,000.

## Measurements

Windows, Release build, one component per message, a root `Column` that lists all children. "Prototype" is the preferred remediation below, tried in a temporary copy. The repository was not changed.

| Messages | No constraints | Constraints, current code | Constraints, prototype |
| --- | --- | --- | --- |
| 200 | 3 ms, 0.5 MB | 20 ms, 11 MB | 6 ms, 0.7 MB |
| 1,000 | 15 ms, 2.5 MB | 246 ms, 216 MB | 18 ms, 3.4 MB |
| 4,000 | 106 ms, 10.2 MB | 3,570 ms, 3,375 MB | 77 ms, 13.1 MB |
| Growth from 1,000 to 4,000 | 7.2x time, 4.0x memory | 14.5x time, 15.6x memory | 4.4x time, 3.9x memory |

Times are noisy because several measurements ran at once, and the 4,000 row is a single run. The memory figures are stable.

At 4,000 components, the copy takes 0.13 ms per message and the validation 0.67 ms, so removing only the copy does not solve the problem.

**Does the prototype decide the same as a full validation?** Yes, in every case tried. Random catalogs and random updates (`Column`, `Card`, `Tabs`, `Modal`, `Text`, and templates) were processed, and the result was compared with a full validation: accepted or rejected, error code, path, and message.

| Code | Updates | Rejected updates | Mismatches |
| --- | --- | --- | --- |
| Current code | 4,103,120 | 1,172,901 | 0 |
| Prototype | 3,649,240 | 1,042,491 | 0 |
| Prototype with the parent check removed on purpose | 3,623,240 | 1,199,005 | 307,574 |

With the prototype, the upstream case passed in 3 of 3 runs and `A2Ui.Core.Tests` had 0 failures.

## Suspected Code Paths

- `src/A2Ui.Core/Surfaces/SurfaceManager.cs:884-897` — `HandleUpdateComponents` copies `surface.Components` into a new dictionary and a new array, and validates all of it for each message.
- `src/A2Ui.Core/Validation/CompositionValidator.cs:142-236` — `Validate` builds another dictionary of all components and walks every parent-child edge.
- `src/A2Ui.Core/Validation/CompositionValidator.cs:240-270` — `ExtractChildEdges` allocates an object and a path string for every edge, although the path is needed only for an error.
- `src/A2Ui.Core/Surfaces/Surface.cs:63-76` — the surface stores components by id only. It has no index from a child to the components that reference it, so a changed component's parents can be found only by a full walk.

## Root Cause Hypothesis

Confidence: **high**.

The check is written for a complete surface and is run again from scratch for every message. An update can only change the edges of the components it carries: their own children, and the parents that reference them. All other edges were checked when they arrived and are unchanged, because components are init-only records that nothing in `src/` changes after parsing, and a rejected update is not applied. The full walk repeats that work for every message.

Dart and TypeScript had the same defect upstream (time ratios of 14.9 and 11.92, `a2ui-project/a2ui` pull request 3344; fixed in 3345 and 3327). Under a validation config that postpones the checks of the component graph, both now check only what a message changes, and run the full check when that finds a violation. Under other configs they still check the whole surface. `SurfaceManager` has no such graph checks, so the shorter check can always apply here.

## Proposed Remediation

**Preferred**: check only the edges that an update changes, and keep the full validation as the fallback that reports errors.

- `Surface` keeps an index from each child id to the ids of the components that reference it. `UpdateComponents` maintains it. It exists only for surfaces with constraints, so other surfaces pay nothing.
- Before an update is applied, check each component in the message: the root against `Surface`, the component against each of its children, and each parent outside the message against the component.
- If that finds nothing, accept the update. If it finds a violation, run today's full validation, so that the reported error code, path, and message stay the same.
- After the constraints are set or changed, run the full validation for each update until one passes, and build the index then. The shorter check is only correct if the surface was already checked with the same constraints.
- Read child references in one place. `ExtractChildEdges` and `Surface.GetRootComponents` already do this separately; do not add a third copy.

This is the approach of the upstream Dart core (`compositionHoldsAfter` in `dart/a2ui_core/lib/src/validation/component_graph.dart`).

**Alternatives**:

- *Remove only the copy.* Smaller, but the validation is most of the cost, so growth stays quadratic.
- *Find parents by scanning all components for each message.* It needs no index, but time stays quadratic. The scaling test would not notice, because it measures allocated bytes and a scan can avoid allocating.
- *Wait until the product can enable constraints.* Reasonable, because nobody is affected today. The risk is that constraints are enabled later without this fix.

**Files likely to change**:

- `src/A2Ui.Core/Surfaces/Surface.cs`
- `src/A2Ui.Core/Surfaces/SurfaceManager.cs`
- `src/A2Ui.Core/Validation/CompositionValidator.cs`
- `tests/A2Ui.Core.Tests/ConformanceMessageProcessorTests.cs`
- `tests/A2Ui.Core.Tests/CompositionValidatorTests.cs`

**Tests to add or update**:

- Move `test_scaling_process_single_component_messages_composition_v10` from the skipped cases (`s_scalingMissingFixtures`) to the active ones, and give it a catalog written inside the test that declares the same constraints as upstream's fixture. The payload, sizes, and limit still come from the upstream case, and the test helper uses only the constraints of the catalog (`ConformanceMessageProcessorTests.cs:1016`). It must fail before the fix and pass after it.
- Add a test with fixed random seeds that compares `SurfaceManager` with a full `CompositionValidator.Validate` of the merged surface, as in the table above. It must fail when the parent check is removed.
- Add two readable examples: a component changes its type under a parent that is not in the message, and an update is checked again after the constraints change.
- Measure time once by hand at 1,000 and 4,000 messages, because the scaling test cannot see a walk that does not allocate.
- Run `tools/verify.ps1` or `tools/verify.sh`.

## Risks & Considerations

- **Correctness**: a parent missing from the index would let an invalid surface through. The random comparison test covers this. An outdated extra entry is harmless, because it only triggers the full validation.
- **Rejected updates stay expensive**: each one still runs a full validation. In the measurements, 4,000 rejected messages took about 0.7 s with the current code and 0.8 s with the prototype. Upstream accepts the same cost.
- **Memory**: building the index allocated about 3 MB more for 4,000 messages than the same surface without constraints. How much of that stays in use was not measured.
- **Public API**: no change. `CompositionValidator.Validate` keeps its signature, and the setter of `Surface.ComponentConstraints` is internal.
- **Threading**: `UpdateComponents` already runs under the `SurfaceManager` lock, so the index needs no lock of its own.

## Related Findings (not part of this fix)

- **The product never enforces composition constraints.** The protocol says that "the renderer evaluates them against the component tree at runtime" (`specification/v1_0/docs/a2ui_protocol.md:819`). `Surface.ComponentConstraints` has an internal setter that only tests call, and there is no option to supply a catalog's constraints. The Basic Catalog declares none, so this concerns custom catalogs. It matters more to users than the cost described here.
- **The check in `createSurface` cannot run.** `SurfaceManager.cs:416` reads `ComponentConstraints` on a surface created at `:402`, before anything can set it. The conformance tests validate inline components themselves (`ConformanceCatalogAndTypesTests.cs:1144`), which hides this.
- **Error paths of `updateComponents` point into the stored surface, not into the message.** `/components/{index}` uses the position in the merged list (`SurfaceManager.cs:895`). The protocol describes `path` as the pointer to the field that failed validation, and upstream Dart points into the message. The synced `updateComponents` cases that expect such a path (`conformance/core/error_responses.yaml:293-434`) start from an empty surface, where both positions are the same, so they do not show the difference.
- **Core does not validate cycles.** The constitution (Principle IV, security and input safety) and `docs/architecture.md:75` assign cycle validation to `CompositionValidator`, which has none. Upstream expects `RECURSION_LIMIT_EXCEEDED` (`conformance/core/error_responses.yaml:437`), and that case is a listed gap (`ConformanceRpcAndRoutingTests.cs:60`). Both renderers guard against cycles while they render (`src/A2Ui.Avalonia/RenderContext.cs:61`, `src/A2Ui.Blazor/Components/A2UiNode.razor.cs:26`). Recommended: treat this as missing validation and keep the documents.

## Open Questions

- Fix this now, or together with the missing enforcement? Recommended: fix it first. The change is contained, and it removes the reason not to enable enforcement.
- Should the test use upstream's fixture file instead of a catalog inside the test? Recommended: no, not in this fix. `conformance/test_data/` is not in the lists of synced, read-only files in `AGENTS.md` and the constitution (Principle I, upstream protocol authority), so adding it is a policy change. Other skipped cases wait for the same folder, so it fits better in one separate fixture sync.
