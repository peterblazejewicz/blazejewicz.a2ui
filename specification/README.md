# A2UI Protocol Specifications

This directory contains a read-only subset of the official A2UI protocol specifications and JSON schemas sourced from upstream [`a2ui-project/a2ui/specification`](https://github.com/a2ui-project/a2ui/tree/main/specification):

* `versions.json`: Protocol version status index.
* `v0_9/`: A2UI `v0.9` JSON schemas and test cases.
* `v0_9_1/`: A2UI `v0.9.1` protocol documentation, JSON schemas, and test cases.
* `v1_0/`: A2UI `v1.0` protocol documentation, evolution guide, JSON schemas, and A2A extension specification.

## Purpose in This Repository

* Referenced by `Blazejewicz.A2Ui.Core`, `Blazejewicz.A2Ui.Avalonia`, and `Blazejewicz.A2Ui.Blazor` as the authoritative protocol contract.
* Legacy `v0.9` minimal and `v0.9.1` basic gallery examples are stored locally under `tests/fixtures/legacy-examples/` (not in `specification/`).
* Synchronized from upstream via [`.agents/skills/sync-upstream-specs/SKILL.md`](../.agents/skills/sync-upstream-specs/SKILL.md). Do not modify files under `v0_9/`, `v0_9_1/`, `v1_0/`, or `versions.json` directly.
