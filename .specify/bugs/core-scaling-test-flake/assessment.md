# Bug Assessment: Core message-processing scaling test fails intermittently because it compares wall-clock times

- **Slug**: core-scaling-test-flake
- **Created**: 2026-12-31
- **Source**: local evidence from the verification of `avalonia-poster-test-race` (see `../avalonia-poster-test-race/test.md`, Residual Risks); no URL supplied
- **Verdict**: valid (test defect; the code under test scales linearly for the failing cases)
- **Severity**: medium

## Report (verbatim or summarized)

The Tier 0/1 (browser-free tests) command from `.github/workflows/ci.yml:36`, run on 4 Linux cores, failed in 4 of 7 runs. Each time the only failure was `ConformanceMessageProcessorTests.ConformanceYaml_MessageProcessorScaling_GrowthBound`:

> `Scaling ratio for 'test_scaling_process_single_component_messages_v10' exceeded limit: 800/200 ratio=12.92 > max_ratio=8`
>
> `Scaling ratio for 'test_scaling_process_single_component_messages_relaxed_v10' exceeded limit: 800/200 ratio=17.03 > max_ratio=8`

The failing ratios were 8.07, 11.35, 12.92, and 17.03. An earlier fix report recorded the same failure (`ratio=8.26`) and called it "transient CPU-jitter" (`.specify/bugs/avalonia-timepicker-and-weather-icons/fix.md:53`).

## Symptom

The test processes 200 and then 800 `updateComponents` messages, and fails when the larger run takes more than 8 times as long. It fails intermittently although the code under test has not changed. It should fail only when processing really stops scaling linearly.

Severity rationale: it can turn the Tier 0/1 CI job red at any time, which also skips the "Lockstep Pack" job. The "Tier 0 (Windows Core Tests)" job (`ci.yml:88`) and the local gate (`tools/verify.{ps1,sh}`) run the same test. It has no effect on users. It may be rarer on the hosted runner: `A2Ui.Core.Tests` passed there in the last seven push runs and one pull request run, on Linux and Windows. The push run before those (51952896182, 2026-12-26) had one failed `A2Ui.Core.Tests` test, which its log does not name. [ASSUMPTION: timing noise on the hosted runner was not measured. *Verification*: the repeated `Category=Scaling` run described under Alternatives.]

## Reproduction

1. Build `A2Ui.slnx` in Release on Linux (used here: Ubuntu 24.04 on WSL, SDK `11.0.101`, runtime `10.0.16`).
2. Run the command from `.github/workflows/ci.yml:36`, pinned to 4 cores with `taskset`, several times.
3. Observe intermittent `Scaling ratio ... exceeded limit` failures (4 of 7 runs; 2 of 4 with nothing else running).

## Measurements

All measurements used temporary copies with added probes. The repository was not changed. The machine has a CPU with mixed core types and runs WSL, so its timing noise may be higher than on the hosted runner.

**Is processing linear?** Yes, for the failing cases. Allocated bytes grow 3.89 to 4.02 times for each fourfold size. Time per message shows noise but no quadratic trend, which would multiply it by about 4 at each step:

| Messages | Median time | Time per message | Allocation ratio to previous size |
| --- | --- | --- | --- |
| 200 | 1.5 ms | 7.7 us | |
| 800 | 12.8 ms | 16.0 us | 3.89 |
| 3,200 | 33.1 ms | 10.3 us | 4.01 |
| 12,800 | 279.0 ms | 21.8 us | 4.02 |

**Would better timing fix it?** Not reliably. The ratio was sampled inside the normal suite (22 samples per row: 10 from the CI command and 12 from `A2Ui.Core.Tests` alone):

| Where and how it was timed | Samples above 8 |
| --- | --- |
| In parallel with other tests, all small runs first (today's design) | 6 of 22 |
| In a non-parallel collection, sizes alternating (closest to upstream's rules) | 4 of 22 |

**Which measure separates linear from quadratic?** Each sample ran in its own process with only this test, sizes alternating. "Quadratic" is the real copy in `SurfaceManager.HandleUpdateComponents`, switched on by setting composition constraints:

| Code | Warm-up runs | Samples | Time ratio, min to max | Time ratio above 8 | Allocation ratio |
| --- | --- | --- | --- | --- | --- |
| Linear (as is) | 1 | 11 | 1.71 to 11.45 | 36% | 3.895 in every sample |
| Linear (as is) | 30 | 6 | 1.99 to 9.15 | 17% | 3.895 in every sample |
| Quadratic copy | 1 | 9 | 10.27 to 21.60 | 100% | 15.413 in every sample |
| Quadratic copy | 30 | 6 | 8.47 to 42.70 | 100% | 15.413 in every sample |
| Simulated walk of the surface, no allocation | 1 | 6 | 5.25 to 18.25 | 50% | 3.893 in every sample |
| Simulated walk of the surface, no allocation | 30 | 6 | 12.84 to 22.94 | 100% | 3.893 in every sample |

Inside the normal suite, with other tests running, the allocation ratio of the linear code stayed between 2.93 and 3.90 (44 samples) while it ran in parallel with other tests, and between 3.892 and 3.895 (44 samples) in a non-parallel collection.

## Suspected Code Paths

- `tests/A2Ui.Core.Tests/ConformanceMessageProcessorTests.cs:296-351` — `ExecuteScalingCase` warms up once, times five small runs, then five large runs, and asserts on the ratio of the medians (`:342-350`).
- `tests/A2Ui.Core.Tests/ConformanceMessageProcessorTests.cs:988-1005` — `MeasureMedianTicks` uses `Stopwatch`. It is the only use of `Stopwatch` in `tests/`.
- `tests/A2Ui.Core.Tests/ConformanceMessageProcessorTests.cs:276-283` — the theory has a `Category=Scaling` trait, but nothing filters on it, and the class runs in parallel with the other test classes.
- `conformance/core/message_processor_scaling.yaml:16-28` — the upstream suite (read-only). It says the cases "run apart from the other tests" and refers to `agent/direct_json/scaling.yaml`, which is not synced here.
- `src/A2Ui.Core/Surfaces/SurfaceManager.cs:884-897` — `HandleUpdateComponents` copies the whole surface for each message, but only when `Surface.ComponentConstraints` is set. The failing cases do not set it.

## Root Cause Hypothesis

Confidence: **high** that this is a test defect, **medium** on the exact mix of noise sources.

The test asserts on a ratio of wall-clock times of a few milliseconds, in a process that is running other tests in parallel. At this scale the measured time depends on thread scheduling, just-in-time compilation, and garbage collection as much as on the code. The larger run lasts longer, so it is more exposed to interruptions, which pushes the ratio up. Linear code gives an expected ratio of about 4, but samples ranged from 1.71 to 17.03, which overlaps the range of really quadratic code (from 8.47).

The test also departs from upstream's timing rules (`conformance/agent/direct_json/scaling.yaml` in `a2ui-project/a2ui`), which say that a harness "runs the sizes in turn" and "runs them apart from its other tests and one at a time". Following those rules helped little here, so the departure is not the main cause.

A wall-clock assertion also conflicts with the constitution: Tier 0 and Tier 1 tests MUST run deterministically (Principle III).

## Proposed Remediation

**Preferred**: in `ExecuteScalingCase`, compare allocated bytes instead of time.

- Keep the payload expansion, the warm-up run, the sizes, and `max_ratio` from the upstream YAML.
- Replace the timed medians with one measured run per size, using `GC.GetAllocatedBytesForCurrentThread()` before and after `RunScalingIteration`. Processing is synchronous on the calling thread, so the counter covers all of it.
- Remove `MeasureMedianTicks`, and change the failure message to report bytes.
- Add a short comment that says why the test measures allocation, and what it cannot see.

This removes wall-clock time from the assertion (trace listeners in parallel tests can still cause some variation, see Risks), runs fewer iterations, and separates the two cases clearly: 3.895 for the current code and 15.413 for the existing per-message copy, against a limit of 8.

Known limit: it does not notice code that walks the whole surface for every message without allocating (3.893 in the table above). Copying a dictionary or list per message, which is what this code base does today on its constrained path, is detected.

**Alternatives**:

- *Keep timing, and fail only when several attempts in a row exceed 8.* It keeps upstream's measure and can notice a walk that does not allocate. It stays probabilistic, and on a cold process half of the simulated walks were below 8 anyway.
- *Follow upstream fully: run the timing cases in a separate CI job.* It isolates them from other tests, but 17% to 36% of samples failed here even alone in their own process. It could work as an informational or nightly job, not as a gate, unless the hosted runner proves much quieter. [ASSUMPTION: not measured on GitHub Actions. *Verification*: run only `--filter-trait Category=Scaling` repeatedly in a scheduled workflow.]
- *Raise the limit.* Not recommended. Noise on linear code reached 17.03 and quadratic code went as low as 8.47, so no limit separates them. `max_ratio` also comes from a read-only upstream file.

**Files likely to change**:

- `tests/A2Ui.Core.Tests/ConformanceMessageProcessorTests.cs`

**Tests to add or update**:

- Update `ConformanceYaml_MessageProcessorScaling_GrowthBound` as described. No new test is needed.
- Prove that it can still fail: in a temporary copy, make `HandleUpdateComponents` copy the surface for every message, and confirm that both cases fail with a ratio of about 15.
- Run the Tier 0/1 command on 4 Linux cores at least 10 times. With the observed rate (4 of 7 failing), 10 clean runs are strong evidence.
- Run `tools/verify.ps1` or `tools/verify.sh`.

## Risks & Considerations

- No change to `src/`, public API, packages, or the read-only `conformance/` files.
- The upstream action is named `measure_growth` and speaks of time. Measuring allocation is a deliberate local proxy, so the comment and the failure message should say so.
- Parallel tests that listen to the `A2Ui.Core` activity source may add allocations to one of the two runs. This is the probable reason for the ratios below 3.89, which appeared only in the parallel samples. [ASSUMPTION: the exact cause was not isolated. *Verification*: the repeated Tier 0/1 runs listed above show whether the ratio stays below 8.] The largest effect seen was about one third, which would move linear code to about 5.2 at most and quadratic code to about 11.6 at least, still on the correct sides of 8. A non-parallel collection would remove this variation too, but the margin does not require it.
- The two failing cases do the same work here: `validation_config` `relaxed` and `none` both run with lenient error handling (`ConformanceMessageProcessorTests.cs:333-336`).

## Related Findings (not part of this fix)

- **A real quadratic path exists, but no product code reaches it today.** With upstream's real fixture (`conformance/test_data/catalogs/composition_catalog_v1_0.json`), the skipped case `test_scaling_process_single_component_messages_composition_v10` failed with a ratio of 20.88: 0.33 s for 1,000 messages and 6.97 s for 4,000. `Surface.ComponentConstraints` has an internal setter, and only tests assign it. This must be fixed before composition constraints are enabled in the product.
- **Another test in the same assembly can race with parallel tests.** `GallerySharedServicesTests.GalleryTelemetryCollector_CapturesAll5SourcesMetricsAndCapsAt100Entries` failed once during these measurements. It compares process-wide counters that every parallel test increases, and the probes had multiplied that traffic. It was not seen failing in the unmodified code.

## Open Questions

- Is allocation acceptable as a documented local proxy for upstream's measure? Two rules of the constitution pull in different directions: Principle I (upstream protocol authority) asks for conformance to the upstream suites, which define `max_ratio` as a ratio of median times and target a processor that "walks the whole surface for every message". Principle III (test-first verification) requires Tier 0/1 tests to run deterministically, which the timing cannot do. Options:
  - (a) Allocation as the only check. Recommended: it is the smallest change and catches the kind of quadratic cost this code base has. It misses a per-message walk that does not allocate.
  - (b) Allocation as the gate, plus upstream's timing in a separate job that does not block. It closes that gap but adds a job to maintain, and its results will be noisy.
  - (c) Timing with repeated attempts. It stays probabilistic.
- Should the quadratic path for composition constraints get its own bug now, or wait until constraints are used by the product?
