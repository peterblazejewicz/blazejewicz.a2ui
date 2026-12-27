# A2UI Basic Catalog (`v1.0`)

This directory contains a read-only copy of the official A2UI `v1.0` Basic Catalog (`basic/v1/`) sourced from upstream [`a2ui-project/a2ui/catalogs/basic/v1`](https://github.com/a2ui-project/a2ui/tree/main/catalogs/basic/v1):

* `basic/v1/catalog.json` and `basic/v1/common_types.json`: Authoritative `v1.0` Basic Catalog component and function schemas.
* `basic/v1/examples/*.json`: Golden `v1.0` Basic Catalog example payloads.

## Purpose in This Repository

* Linked into `tests/A2Ui.Avalonia.Tests`, `tests/A2Ui.Renderer.ContractTests`, `samples/A2Ui.Avalonia.Gallery`, `samples/A2Ui.Blazor.Gallery`, `samples/A2Ui.Blazor.Composer.Host`, and `samples/A2Ui.Avalonia.Composer.Host` at build time to verify and preview `v1.0` Basic Catalog components and functions.
* Synchronized from upstream via [`.agents/skills/sync-upstream-specs/SKILL.md`](../.agents/skills/sync-upstream-specs/SKILL.md). Do not modify files under `basic/v1/` directly.
