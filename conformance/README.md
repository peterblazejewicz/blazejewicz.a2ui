# A2UI Conformance Suite

This directory contains a read-only subset of the language-agnostic A2UI conformance suite sourced from upstream [`a2ui-project/a2ui/conformance`](https://github.com/a2ui-project/a2ui/tree/main/conformance):

* `conformance_schema.json`: JSON Schema defining the structure of declarative conformance test suites.
* `core/`: Core protocol conformance fixtures and YAML test cases (`validator_v0_9.yaml`, `validator_v1_0.yaml`, `data_model.yaml`, `expressions.yaml`, `functions.yaml`, `rpc_functions.yaml`, `error_responses.yaml`, `accessibility.yaml`, `node_resolution.yaml`, `agent_function_routing.yaml`, and others).
* `e2e/`: End-to-end conformance scenarios shared across renderers.
* `adapter/markdown_subset.yaml`: Shared Markdown subset adapter conformance test cases.

## Purpose in This Repository

* Serves as the authoritative behavioral reference for `Blazejewicz.A2Ui.Core`, `Blazejewicz.A2Ui.Avalonia`, `Blazejewicz.A2Ui.Blazor`, and `A2Ui.Renderer.ContractTests` validation, data binding, expression evaluation, Markdown rendering, and RPC conformance.
* Synchronized from upstream via [`.agents/skills/sync-upstream-specs/SKILL.md`](../.agents/skills/sync-upstream-specs/SKILL.md). Do not modify `conformance_schema.json` or files under `core/`, `e2e/`, or `adapter/` directly.
