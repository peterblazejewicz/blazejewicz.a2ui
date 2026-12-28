# Bug Assessment: Avalonia Composer host SURFACE_RESIZE height ratchets and never shrinks

- **Slug**: avalonia-composer-host-resize-ratchet
- **Created**: 2026-12-28
- **Source**: pasted text (visual audit AVR-6 / W-21 in `docs/ideas/post-0.7-visual-parity-roadmap.md`)
- **Verdict**: valid
- **Severity**: high

## Report (verbatim or summarized)

From `docs/ideas/post-0.7-visual-parity-roadmap.md` (`AVR-6`, `W-21`) and `.visual-cache/audit/manifest.json`:

> `SURFACE_RESIZE` ratchets monotonically (`700 → 736 → 772 → 808 → 844`) and never shrinks to content height. Root cause: `src/A2Ui.Composer.Avalonia/Controls/A2UiComposerHost.cs:380` computes `Math.Max(DesiredSize.Height, Bounds.Height)`, where `Bounds.Height` is the stretched iframe viewport.

Observed in `.visual-cache/audit/manifest.json` (`avalonia`, `fluent2`, `light`): compact scenarios (`02-button`, `04-checkbox`, `07-slider`, `13-divider`, `14-icon`, `01-interactive-button`) report `ReportedHeight = 700` (`FrameHeight = 736`) instead of their content height, and scenarios rendered after a resize (`11-list`, `02-profile-form`, `02-markdown-text`) report `ReportedHeight = 736` (`FrameHeight = 772`).

## Symptom

`A2UiComposerHost` (`Blazejewicz.A2Ui.Composer.Avalonia`) reports `SURFACE_RESIZE.payload.height` as at least the current viewport or previous arranged height instead of the measured content height. As a result, compact cards inflate to fill the iframe viewport height, tall-to-short payload transitions never shrink, and parent hosts that add padding/buffer on each resize trigger monotonic vertical ratcheting.

## Reproduction

1. Host `samples/A2Ui.Avalonia.Composer.Host` in an iframe (e.g., initial height `700px`) or mount `Blazejewicz.A2Ui.Composer.Avalonia.A2UiComposerHost` inside a `Window` with explicit `Width = 760, Height = 700` (e.g., in headless `tests/A2Ui.Composer.Tests/`).
2. Send a compact `RENDER_A2UI` payload (e.g., a single `Button` or `Text` component whose natural height is well under `220px`) and inspect the emitted `SURFACE_RESIZE` payload height: it reports `700` (the host window/iframe height) instead of the measured content height.
3. Alternatively, send a tall `RENDER_A2UI` payload (e.g., many `Text` items totaling `> 500px`), allow layout to arrange, then send a compact `RENDER_A2UI` payload: `SURFACE_RESIZE` still reports the tall previous height instead of shrinking.
4. When a parent host applies padding/buffer to the iframe height on each `SURFACE_RESIZE` (e.g., `height + 36`), each subsequent render reads the larger `Bounds.Height` and ratchets upward (`700 → 736 → 772 → ...`).

## Suspected Code Paths

- `src/A2Ui.Composer.Avalonia/Controls/A2UiComposerHost.cs:31` — `private readonly StackPanel _surfacePanel = new() { Spacing = 8 };` leaves `VerticalAlignment` at Avalonia's default (`VerticalAlignment.Stretch`), so `_surfacePanel.Bounds.Height` stretches to the full host/iframe viewport height.
- `src/A2Ui.Composer.Avalonia/Controls/A2UiComposerHost.cs:51` — `this.Content = this._surfacePanel;` places `_surfacePanel` directly in the `UserControl` (whose `VerticalContentAlignment` defaults to `Stretch`).
- `src/A2Ui.Composer.Avalonia/Controls/A2UiComposerHost.cs:370-383` — `MeasureAndReportResize()` calls `this._surfacePanel.Measure(new Size(availableWidth, double.PositiveInfinity));` (`:379`), then computes `int height = Math.Max(1, (int)Math.Ceiling(Math.Max(this._surfacePanel.DesiredSize.Height, this._surfacePanel.Bounds.Height)));` (`:380`) and forwards it to `ReportLayoutReadyAsync(height, width)` (`:382`). Taking `Math.Max(..., this._surfacePanel.Bounds.Height)` causes both viewport-floor inflation and stale previous-payload height retention (because `MeasureAndReportResize` runs synchronously after `SyncSurfaces` before Avalonia's next `Arrange` updates `Bounds`).
- `samples/A2Ui.Avalonia.Composer.Host/App.cs:34-35` — sets `singleView.MainView = host;` inside `#out { width: 100%; height: 100%; }` (`samples/A2Ui.Avalonia.Composer.Host/wwwroot/css/host.css:20-23`), giving `A2UiComposerHost` the full iframe viewport height.
- `src/A2Ui.Composer/Js/a2ui-composer-bridge.js:94-95,197-205` — `measureContentSize(explicitHeight, explicitWidth)` forwards any finite `explicitHeight > 0` verbatim as `SURFACE_RESIZE.payload.height`; no JS change is required once `A2UiComposerHost` passes `DesiredSize.Height` only.

## Root Cause Hypothesis

Confidence: **high**. Two compounding behaviors in `A2UiComposerHost.cs` cause the defect: (1) `_surfacePanel` uses default `VerticalAlignment.Stretch`, stretching its `Bounds.Height` to the full iframe viewport height; (2) `MeasureAndReportResize()` computes `Math.Max(this._surfacePanel.DesiredSize.Height, this._surfacePanel.Bounds.Height)` (`:380`), which both floors reported height at the stretched viewport height and retains stale arranged `Bounds.Height` from the previous tall payload after `SyncSurfaces()` replaces it with a shorter payload.

## Proposed Remediation

**Preferred**:
1. In `src/A2Ui.Composer.Avalonia/Controls/A2UiComposerHost.cs:31`, initialize `_surfacePanel` with `VerticalAlignment = VerticalAlignment.Top` (`new() { Spacing = 8, VerticalAlignment = VerticalAlignment.Top }`) so the stack panel hugs its content at the top instead of stretching to the viewport height.
2. In `src/A2Ui.Composer.Avalonia/Controls/A2UiComposerHost.cs:380`, compute `height` from `this._surfacePanel.DesiredSize.Height` only (dropping `this._surfacePanel.Bounds.Height` from `Math.Max`, while keeping `Math.Max(1, (int)Math.Ceiling(...))` and guarding non-finite values if desired) so `SURFACE_RESIZE` always reflects the newly measured content height and shrinks cleanly on tall-to-short transitions.

**Alternatives**:
- Defer resize measurement via `LayoutUpdated` or `Dispatcher.UIThread.Post(..., DispatcherPriority.Render)` after `Arrange` completes — adds async latency/race risk in off-screen iframes where render ticks are throttled, and is unnecessary because `this._surfacePanel.Measure(new Size(availableWidth, double.PositiveInfinity))` already computes desired height synchronously on the UI thread (the same reason `a2ui-composer-bridge.js` uses timer-based resize reporting instead of `requestAnimationFrame`).

**Files likely to change**:
- `src/A2Ui.Composer.Avalonia/Controls/A2UiComposerHost.cs`
- `tests/A2Ui.Composer.Tests/ComposerHostIntegrationTests.cs`
- `tests/A2Ui.Wasm.E2E.Tests/Suites/AvaloniaWasmComposerHostE2eTests.cs` (optional WASM E2E shrink check when `wasm-tools-net10` publish is run)

**Tests to add or update**:
- Headless Avalonia test in `tests/A2Ui.Composer.Tests/ComposerHostIntegrationTests.cs`: host `A2UiComposerHost` inside a `Window` with explicit `Width = 760, Height = 700`; verify (a) rendering a compact single-button/text surface reports `SURFACE_RESIZE` height well below `700` (content-hugging, not `700`), (b) rendering a tall surface (`> 500px`) followed by `window.UpdateLayout()` increases reported height, (c) replacing with a compact surface shrinks reported height back down to match the compact content height, and (d) deleting all surfaces reports `height == 1` (minimum positive bound, preventing JS viewport fallback).
- Optional Tier 3 WASM E2E assertion in `tests/A2Ui.Wasm.E2E.Tests/Suites/AvaloniaWasmComposerHostE2eTests.cs`: render `av-all18` (tall), then render a compact single-button surface in the same iframe and assert the second `SURFACE_RESIZE.payload.height` is strictly smaller than the first (and `< 220px`).

## Risks & Considerations

- **First-render `availableWidth` before arrange** (assumption to verify in headless test with `Width = 760`): when `this.Bounds.Width <= 0` before initial arrange completes, `MeasureAndReportResize()` falls back to `availableWidth = double.PositiveInfinity` (`:378`), which can under-estimate wrapped text height on an unconstrained width (unchanged from current behavior).
- **Background painting below short content** (assumption to verify visually in light/dark Composer host): with `VerticalAlignment = VerticalAlignment.Top` on `_surfacePanel`, `A2UiSurface` only covers its content height; when the parent iframe is temporarily taller than the content, the remaining area shows Avalonia's `TopLevel` theme background (already switched via `Application.Current.RequestedThemeVariant` in `OnThemeChanged`, `A2UiComposerHost.cs:145-148`).
- **Empty/deleted surfaces**: keeping `Math.Max(1, ...)` ensures `explicitHeight` stays `> 0`, so `a2ui-composer-bridge.js:94-102` does not fall back to DOM `body.scrollHeight` / `docEl.offsetHeight` (`700px`).
- **AOT / browser / upstream scope**: pure C# layout fix in `Blazejewicz.A2Ui.Composer.Avalonia` (`0.2.0-preview.1`, outside `lock-step:a2ui`); zero upstream file edits, zero trimming/AOT impact, and zero `A2Ui.Blazor` impact.

## Open Questions

- None blocking the fix. (Whether `A2UiComposerHost` should also re-measure when `Bounds.Width` changes after initial layout, e.g., responsive iframe width resize, can be evaluated separately if needed.)
