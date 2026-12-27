# Contract: Runtime Light/Dark Gallery Theme Toggles

**Feature**: `002-avalonia-12-2-and-fluent2-compat`  
**Date**: 2026-12-27

---

## 1. `samples/A2Ui.Avalonia.Gallery` (Desktop Gallery)

### `App.axaml` & `Themes/GalleryThemeResources.axaml`
- Change root attribute in `App.axaml` from `RequestedThemeVariant="Dark"` to `RequestedThemeVariant="Light"`.
- Extract hardcoded dark-only `Gallery*` brushes into a mergeable `samples/A2Ui.Avalonia.Gallery/Themes/GalleryThemeResources.axaml` (with code-behind `GalleryThemeResources.axaml.cs` calling `AvaloniaXamlLoader.Load(this)`) merged from `App.axaml` via `<ResourceDictionary.MergedDictionaries>`, defining `<ResourceDictionary.ThemeDictionaries>` with `x:Key="Light"` and `x:Key="Dark"` for all 9 shell keys:
  - `GalleryBackground`
  - `GalleryPanel`
  - `GalleryInspector`
  - `GalleryAccent`
  - `GalleryText`
  - `GallerySubtext`
  - `GallerySurface`
  - `GalleryBorder`
  - `GallerySelectedItemBackground` *(replaces hardcoded `#0E3856` in `ListBoxItem:selected /template/ ContentPresenter`)*
- Light and Dark shell palettes MUST provide clear foreground/background contrast for header, sidebar, selected list item, preview frame, Data Model inspector, and Action Logs.

### `ViewModels/GalleryViewModel.cs`
- Add `[ObservableProperty]` backing field `private bool _isDarkTheme;` (default `false` → `Light`).
- Notify `ThemeToggleLabel` on change (`IsDarkTheme ? "Light mode" : "Dark mode"`).
- Add `[RelayCommand] private void ToggleTheme()` toggling `this.IsDarkTheme = !this.IsDarkTheme;`.
- Optional helper property `public ThemeVariant ActiveThemeVariant => this.IsDarkTheme ? ThemeVariant.Dark : ThemeVariant.Light;`.

### `Views/GalleryWindow.axaml` & `Views/GalleryWindow.axaml.cs`
- Add a single-click header `<Button>` bound to `Command="{Binding ToggleThemeCommand}"` and `Content="{Binding ThemeToggleLabel}"` with `AutomationProperties.Name="Toggle light or dark theme"`.
- Subscribe `GalleryViewModel.PropertyChanged` (and unhook cleanly in `UnwireViewModel()` / `OnClosed`) so when `IsDarkTheme` changes (and on initial `OnDataContextChanged`), `window.RequestedThemeVariant` is set to `vm.ActiveThemeVariant`; if `Application.Current is App app`, also set `app.RequestedThemeVariant = vm.ActiveThemeVariant` so popups/modals adopt the matching theme variant.

### Verification
- Headless test in `tests/A2Ui.Avalonia.Tests/GalleryParityTests.cs` merging `GalleryThemeResources` onto the test `Window.Resources` (avoiding a second `Application` instance under `TestApp`) confirming initial `Light` mode, single command toggle switching window variant and shell brushes (`GalleryBackground`, `GalleryText`, `GallerySurface`, `GallerySelectedItemBackground`) plus `A2UiSurface` tokens to `Dark`, toggling back to `Light`, and rendering without error across all 79 golden examples.

---

## 2. `samples/A2Ui.Blazor.Gallery` (Web Gallery — `/server`, `/wasm`, `/auto`)

### `Components/App.razor`
- Set `<html lang="en" data-a2ui-theme="light">` so SSR/prerender starts deterministically in `Light` mode even when the browser prefers dark mode.

### `wwwroot/js/gallery-theme.js`
- Minimal standalone ES module (strict CSP `script-src 'self' 'wasm-unsafe-eval'`, zero inline `<script>`, zero `eval`, zero `localStorage`):
  ```js
  export function setGalleryTheme(theme) {
      const normalized = theme === "dark" ? "dark" : "light";
      document.documentElement.setAttribute("data-a2ui-theme", normalized);
  }
  ```

### `samples/A2Ui.Blazor.Gallery.Client/Components/GalleryWorkspace.razor`
- Implement `IAsyncDisposable` (keeping `IDisposable`) and inject `IJSRuntime`.
- Track `private bool _isDarkTheme;` in-memory per page session (default `false` → `Light`).
- Render `data-a2ui-theme="@(_isDarkTheme ? "dark" : "light")"` on `<div class="gallery-shell">`.
- Render a header toggle button:
  ```razor
  <button type="button"
          class="gallery-theme-toggle"
          aria-pressed="@(_isDarkTheme ? "true" : "false")"
          @onclick="ToggleThemeAsync">
      @(_isDarkTheme ? "Light mode" : "Dark mode")
  </button>
  ```
- In `OnAfterRenderAsync(bool firstRender)`: when `firstRender`, import `./js/gallery-theme.js` (guarding `JSDisconnectedException` on circuit teardown) and invoke `setGalleryTheme("light")` so Blazor Enhanced Navigation across `/server`, `/wasm`, and `/auto` resets `<html data-a2ui-theme="light">` (Clarification Q3).
- In `ToggleThemeAsync()`: flip `_isDarkTheme` and invoke `setGalleryTheme(_isDarkTheme ? "dark" : "light")`.
- In `DisposeAsync()`: dispose the `IJSObjectReference` if loaded (swallowing `JSDisconnectedException`).
- Strict CSP: zero `MarkupString`, zero inline `style="..."`, zero inline `<script>`.

### `wwwroot/css/gallery.css`
- Keep Light mode chrome styles as default and add dark-mode rules scoped to `:root[data-a2ui-theme="dark"]` and `.gallery-shell[data-a2ui-theme="dark"]` covering:
  - `body`, `.gallery-shell`
  - `.gallery-header`, `.gallery-nav a`, `.gallery-mode-badge`, `.gallery-theme-toggle`
  - `.gallery-sidebar`, `.gallery-filters`, filter `select`/`input`
  - `.gallery-example-list button`, `:hover`, `.selected`, `.example-version`
  - `.gallery-preview-header`, `.gallery-surface-frame`, `.gallery-log`
- Maintain WCAG 2.2 AA contrast for text, borders, and focus indicators in both modes.

### Verification
- `tests/A2Ui.Blazor.E2E.Tests/Suites/RenderModeAndHydrationE2eTests.cs` & `CspAndAccessibilityAxeE2eTests.cs`:
  - Verify initial `data-a2ui-theme="light"` on `/server`, `/wasm`, and `/auto`.
  - Click `.gallery-theme-toggle`, assert `<html data-a2ui-theme="dark">`, `aria-pressed="true"`, updated computed background/foreground on both `.gallery-shell`/`.gallery-surface-frame` and `.a2ui-surface`.
  - Run AxeCore WCAG 2.2 AA scan in both Light and Dark modes with 0 violations and 0 CSP/console/page errors.
  - Navigate between `/server` and `/wasm` (or reload) and verify reset back to `data-a2ui-theme="light"` and `aria-pressed="false"`.
