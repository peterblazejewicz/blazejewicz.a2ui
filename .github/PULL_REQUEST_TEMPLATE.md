## Summary

Describe what this pull request changes and why.

## Related Issue / Spec

Link the issue, bug assessment, or spec directory (if applicable).

## Verification

List the verification commands run and their results:

- [ ] `tools/verify.ps1` / `tools/verify.sh` (format, Release build, Tier 0/1)
- [ ] `-Visual` / `--visual` (if Avalonia visuals, styles, or tokens changed)
- [ ] `-E2E` / `--e2e` (if Blazor UI, interop, or gallery changed)
- [ ] `-Wasm` / `--wasm` (if WASM hosts, Composer bridge, or `site/` changed)

## Checklist

- [ ] No changes to read-only upstream trees (`specification/`, `catalogs/basic/v1/`, `conformance/`) or root `LICENSE`
- [ ] Zero decorative emojis in docs, HTML, templates, or source comments
- [ ] Strict Blazor CSP preserved (zero `MarkupString`, zero inline styles)
- [ ] Docs updated where user-visible behavior, versions, or APIs changed
