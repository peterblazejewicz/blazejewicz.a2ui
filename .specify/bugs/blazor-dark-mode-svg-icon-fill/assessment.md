# Bug Assessment: Blazor dark-mode SVG icons render solid black

- **Slug**: blazor-dark-mode-svg-icon-fill
- **Created**: 2026-12-28
- **Source**: pasted text (visual audit BLZ-1 + user-uploaded dark-mode `flight-status` screenshot)
- **Verdict**: valid
- **Severity**: critical

## Report (verbatim or summarized)

From the user-uploaded dark-mode `flight-status` screenshot (`OS 87` card) and the 4-way visual audit (`docs/ideas/post-0.7-visual-parity-roadmap.md`, `BLZ-1`):

> All SVG icons rendered by `Blazejewicz.A2Ui.Blazor` appear solid black (`#000000`) in dark mode under both Fluent 2 and Composer presets — including the `OS 87` airplane (`send`) icon in `examples/flight-status`, all 12 catalog icons in the Icon showcase, the 3 playback icons in `music-player`, the warning icon in `task-card`, the gear icon in `workspace-tabs-and-modal`, and the payment icon in `account-balance`.

## Symptom

In dark mode (both Fluent 2 and Composer presets), every SVG icon rendered by `A2UiIcon` paints with solid `#000000` fill on dark `#292929` / `#1C1E22` surfaces and dark buttons, making icons nearly invisible and failing contrast. Expected behavior: SVG icons inherit `currentColor` (`--_a2ui-text-color` / `--a2ui-color-fg-default`, e.g. `#FFFFFF` in Fluent 2 Dark, `#EEF0F3` in Composer Dark, or the active `Button` variant foreground color inside buttons).

## Reproduction

1. Launch `samples/A2Ui.Blazor.Gallery` or `samples/A2Ui.Blazor.Composer.Host` (e.g., inside local Composer or Playwright harness).
2. Switch to dark mode (`data-a2ui-theme="dark"` on `<html>` or Composer `SET_THEME` `"dark"`).
3. Render `catalogs/basic/v1/examples/flight-status.json` (or any Basic Catalog `v1` payload containing `{"component": "Icon", "name": "send"}` or `"star"`).
4. Observe the `<svg class="a2ui-icon">` icon renders solid `#000000` black instead of light foreground color; compare against `examples-01-flight-status__blazor__fluent2__dark.png` and `components-14-icon__blazor__fluent2__dark.png` in `.visual-cache/audit/browser/`.

## Suspected Code Paths

- `src/A2Ui.Blazor/Components/Catalog/A2UiIcon.razor:23-31` — emits `<svg class="a2ui-icon" viewBox="0 0 24 24" width="20" height="20" ...><path d="@svgPath" /></svg>` directly with `class="a2ui-icon"` on the `<svg>` element itself (not wrapped in a container element).
- `src/A2Ui.Blazor/wwwroot/css/a2ui-default.css:308-317` — `.a2ui-icon` sets `width: 24px; height: 24px;` and `color: var(--_a2ui-text-color, currentColor);`, but does **not** set `fill: currentColor;`.
- `src/A2Ui.Blazor/wwwroot/css/a2ui-default.css:319-324` — `.a2ui-icon svg` sets `display: block; width: 100%; height: 100%; fill: currentColor;`, which only matches an `<svg>` **descendant** of `.a2ui-icon` and never matches `<svg class="a2ui-icon">`.
- `src/A2Ui.Blazor/wwwroot/css/a2ui-default.css:797-798,813-846` — `.a2ui-button` variants set `--_a2ui-text-color`, which `.a2ui-icon` already consumes via `color: var(--_a2ui-text-color, currentColor);` once `fill: currentColor;` matches `svg.a2ui-icon`.

## Root Cause Hypothesis

Confidence: **high**. `A2UiIcon.razor` applies `class="a2ui-icon"` directly onto the `<svg>` element when rendering a valid SVG path, whereas `a2ui-default.css` defines `fill: currentColor;` only on the descendant selector `.a2ui-icon svg`. Because no rule sets `fill` on `svg.a2ui-icon` (or its `<path>`), browsers fall back to the SVG user-agent default `fill: black` (`#000000`), ignoring dark-mode text tokens (`--a2ui-color-fg-default`) and button foreground overrides (`--_a2ui-text-color`).

## Proposed Remediation

**Preferred**: Add a direct `fill: currentColor;` declaration on `svg.a2ui-icon` inside `@layer a2ui.base` in `src/A2Ui.Blazor/wwwroot/css/a2ui-default.css` (without copying `width: 100%; height: 100%;` from `.a2ui-icon svg` so the `24px × 24px` sizing from `.a2ui-icon` is preserved). Keep `.a2ui-icon svg` intact so consumers wrapping a custom `<svg>` inside an `.a2ui-icon` container also continue to work. No Razor markup changes are required.

**Alternatives**:
- Wrap `<svg>` inside `<span class="a2ui-icon">` in `src/A2Ui.Blazor/Components/Catalog/A2UiIcon.razor` — higher blast radius and unnecessary DOM nesting; `tests/A2Ui.Blazor.Tests/Contract/BlazorBunitTestDriver.cs:752` and `tests/A2Ui.Blazor.E2E.Tests/Drivers/PlaywrightRendererTestDriver.cs:276` query `span.a2ui-icon` specifically for fallback glyph text, so wrapping SVG icons in `<span>` risks breaking those selectors and tests.

**Files likely to change**:
- `src/A2Ui.Blazor/wwwroot/css/a2ui-default.css`
- `tests/A2Ui.Blazor.E2E.Tests/Suites/CspAndAccessibilityAxeE2eTests.cs`
- `tests/A2Ui.Blazor.Tests/BlazorSecurityAndDiTests.cs` (or a focused stylesheet/icon regression test in `tests/A2Ui.Blazor.Tests/`)

**Tests to add or update**:
- Tier 2 real-browser Playwright test in `tests/A2Ui.Blazor.E2E.Tests/Suites/CspAndAccessibilityAxeE2eTests.cs`: render an `Icon` (`send` / `star`) and an icon inside `Button` (`default`, `primary`, `borderless`, `danger`) in dark mode under both Fluent 2 and Composer presets; assert computed `fill` of `svg.a2ui-icon` matches the computed foreground color (not `rgb(0, 0, 0)`), computed `width`/`height` remain `24px`, `AxeCore` reports `0` WCAG 2.2 AA violations, and `0` CSP violations occur.
- Tier 0/1 stylesheet regression test in `tests/A2Ui.Blazor.Tests/` verifying `a2ui-default.css` sets `fill: currentColor` on `svg.a2ui-icon` inside `@layer a2ui.base`.

## Risks & Considerations

- **Sizing pitfall**: Do **not** merge `svg.a2ui-icon` into the `.a2ui-icon svg` block verbatim because `.a2ui-icon svg` declares `width: 100%; height: 100%;`, which would override `.a2ui-icon`'s `24px × 24px` size and stretch icons across flex/card containers.
- **Cascade layer ordering**: Keep the rule inside `@layer a2ui.base` in `src/A2Ui.Blazor/wwwroot/css/a2ui-default.css` so `@layer a2ui.base, a2ui.composer;` and unlayered host overrides remain unaffected.
- **Strict CSP compliance**: Pure CSS change under `style-src 'self'`; zero `MarkupString`, zero inline `style="..."`, and zero `.razor.css` additions.
- **Upstream / AOT / browser scope**: Zero changes to upstream read-only files (`specification/`, `catalogs/`, `conformance/`), zero C# or trimming changes, and zero impact on `A2Ui.Avalonia`.

## Open Questions

- None blocking the fix. (`A2UiIcon.razor:25-26` passes `width="20" height="20"` HTML attributes while CSS `.a2ui-icon` sets `24px`; leave attribute cleanup outside this minimal bugfix unless requested.)
