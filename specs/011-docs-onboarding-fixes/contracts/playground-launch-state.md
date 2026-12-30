# Contract: Playground Launch State and Default Selection

**Feature**: `011-docs-onboarding-fixes` | **Date**: 2026-12-30

## 1. `samples/A2Ui.Blazor.Gallery.Client/Components/GalleryWorkspace.razor`

1. **Page heading (line 21)**:
   ```razor
   <h1>@(IsStandalonePlayground ? "A2UI Blazor Playground" : "A2UI Blazor Gallery")</h1>
   ```
   - Standalone `/playground/` (`PlaygroundApp.razor`, `IsStandalonePlayground="true"`): renders `<h1>A2UI Blazor Playground</h1>`.
   - Hosted `/server`, `/wasm`, `/auto` routes (`IsStandalonePlayground="false"`): render `<h1>A2UI Blazor Gallery</h1>`.

2. **Default example resolution (lines 325–327)**:
   - Prefer persisted `this._selectedKey` when present.
   - Otherwise prefer `this._examples.FirstOrDefault(e => string.Equals(e.Name, "v1_0/basic/login-form.json", StringComparison.OrdinalIgnoreCase))`.
   - Otherwise fall back to `this._examples.FirstOrDefault()` (preserves single-item test doubles).
   - `GalleryCorpusLoader.DeriveTitleFromFilename` is unchanged, so `login-form.json` yields gallery heading `<h2>Login Form</h2>` and rendered card heading `"Welcome back"`.

3. **Async `#payload=` preservation guard (line 329)**:
   ```csharp
   if (initial is not null && !this._isCustomPayloadActive && this._payloadError is null)
   {
       this.SelectExample(initial);
   }
   ```
   - When `ExampleSource.LoadAsync()` completes after `OnAfterRenderAsync` has processed a valid `#payload=`, `_isCustomPayloadActive` is `true` -> custom surface stays intact.
   - When `ExampleSource.LoadAsync()` completes after `OnAfterRenderAsync` has rejected an invalid or oversized `#payload=`, `_payloadError` is non-null -> error banner stays intact.
   - When no `#payload=` fragment was present, `_isCustomPayloadActive` is `false` and `_payloadError` is `null` -> `SelectExample(initial)` loads `login-form.json`.

## 2. Test Contracts

### bUnit (`tests/A2Ui.Blazor.Tests/GalleryWorkspaceTests.cs`)

1. **Valid `#payload=` async race**: use a `TaskCompletionSource<IReadOnlyList<GalleryExampleItem>>`-backed `IGalleryExampleSource`; render `GalleryWorkspace`, invoke `OnHashChangedAsync` with a valid `#payload=` fragment before completing the TCS, then complete the TCS -> assert custom payload surface remains rendered and no error banner appears.
2. **Invalid/oversized `#payload=` async race**: same deferred TCS setup; invoke `OnHashChangedAsync` with an invalid or oversized `#payload=` fragment, then complete the TCS -> assert `.gallery-payload-error` remains visible.
3. **Heading split**: assert `<h1>` equals `"A2UI Blazor Playground"` when `IsStandalonePlayground = true` and `"A2UI Blazor Gallery"` when `false`.
4. **Default selection**: supply multiple examples including `v1_0/basic/login-form.json` alongside a legacy `minimal/1_simple_text.json` -> assert `"Login Form"` and `"Welcome back"` render by default.

### Playwright Static-Site E2E (`tests/A2Ui.Wasm.E2E.Tests/Suites/GitHubPagesStaticSiteE2eTests.cs`)

In `VerifyPlaygroundAsync`:
1. Assert heading `"A2UI Blazor Playground"` is visible.
2. Assert heading `"Login Form"` and rendered card heading `"Welcome back"` are visible (replacing `"Hello, Minimal Catalog!"`).
3. Assert option `"All (79)"` remains attached, zero external requests, zero CSP violations, zero console/page errors.
4. Navigate to `/playground/#payload=<valid-token>` in a fresh context and assert the custom payload text remains visible after `NetworkIdle` (proving the race fix on the real static WASM Playground).
