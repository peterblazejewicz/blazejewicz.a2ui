# Contract: Dual-Theme Headless Testing and Per-Sample Adoption Gate

**Feature**: `002-avalonia-12-2-and-fluent2-compat`  
**Date**: 2026-12-27

---

## 1. Dual-Theme Headless Matrix (`tests/A2Ui.Avalonia.Tests/Themes/DualThemeCompatibilityTests.cs`)

Because `tests/A2Ui.Avalonia.Tests/TestApp.cs` uses `[assembly: AvaloniaTestIsolation(AvaloniaTestIsolationLevel.PerAssembly)]` and installs `new FluentTheme()` in `TestApp.Styles`, tests MUST run in a non-parallel collection (`[CollectionDefinition("DualTheme", DisableParallelization = true)]`) and swap `Application.Current.Styles` inside a strict `try`/`finally` block:

1. Save existing `Styles` entries implementing `FluentTheme` (and `Fluent2Theme` if present) and previous `Application.Current.RequestedThemeVariant`.
2. When testing `Fluent2Theme`, remove `FluentTheme` from `Application.Current.Styles` and insert `new Fluent2Theme()` so `FluentTheme` resources cannot mask missing-brush defects.
3. Set `window.RequestedThemeVariant` to `ThemeVariant.Light` or `ThemeVariant.Dark`, call `window.Show()`, `Dispatcher.UIThread.RunJobs()`, and `window.UpdateLayout()`.
4. Assert zero thrown exceptions, expected control instantiation, resolved non-null brushes/resources on styled controls, and proper nested `Card` background/border separation.
5. In `finally`: close `window`, restore original `Application.Current.Styles` and `RequestedThemeVariant`.

### Coverage Matrix

| Dimension | Values |
|-----------|--------|
| Host Theme | `FluentTheme`, `Fluent2Theme` |
| Theme Variant | `ThemeVariant.Light`, `ThemeVariant.Dark` |
| Basic Catalog `v1` Controls (18/18) | `Text`, `Image`, `Icon`, `Video`, `AudioPlayer`, `Row`, `Column`, `List`, `Card` (1-, 2-, and 3-level nested), `Tabs` (`TabItem`), `Modal`, `Divider`, `Button`, `TextField` (`TextBox`), `CheckBox`, `ChoicePicker`, `Slider`, `DateTimeInput` |
| `Button.variant` Values | Upstream `default`, `primary`, `borderless` + local renderer styling extension `danger` |
| Host Customization Checks (under `Fluent2Theme`) | Per-surface `A2UiColorBrandBgBrush` / `A2UiRadiusCard` overrides win; `A2UiAvaloniaOptions.UseDefaultStyles = false` leaves controls functional without `A2UiDefaultStyles` |

---

## 2. Fallback Brush Override Gate (`src/A2Ui.Avalonia/Themes/A2UiDefaultStyles.axaml`)

Add a fallback brush override to `A2UiDefaultStyles.axaml` **only** when all four criteria hold:

1. A real missing brush or broken visual state is reproduced under Avalonia `12.2.2` + `<Fluent2Theme/>` (alone, without `<FluentTheme/>` present).
2. The override is placed in `src/A2Ui.Avalonia/Themes/A2UiDefaultStyles.axaml` (never in generated `A2UiTokens.axaml` or `A2UiComposerTokens.axaml`).
3. Consumer `ResourceDictionary` overrides continue to win via `{DynamicResource}` and `UseDefaultStyles = false` remains unaffected.
4. `tests/A2Ui.Core.Tests/DesignTokenTests.cs` and `dotnet run --project tools/A2Ui.TokenGen/A2Ui.TokenGen.csproj -- --check` pass with zero drift.

---

## 3. Per-Sample `<Fluent2Theme/>` Adoption Gate

Each sample is evaluated independently under Avalonia `12.2.2` + `<Fluent2Theme/>`:

| Sample | Primary Verification | Fallback Trigger |
|--------|----------------------|------------------|
| `samples/A2Ui.Avalonia.Gallery` | Release + Debug build (`AvaloniaUI.DiagnosticsSupport`), `AllExamplesSmokeTests` (79 golden examples), manual/headless visual check in Light & Dark modes (especially `Tabs`/`TabItem`, `TextBox`, `ComboBox`, `ListBox`, `Card`, `Divider`, `Modal`, `Button`) | Blocking upstream `12.2.2` template defect (e.g., `#22939`, `#23200`) |
| `samples/A2Ui.Avalonia.Shell` | Release + Debug build (`AvaloniaUI.DiagnosticsSupport`), `ShellParityTests`, headless render verification of shell layout & `A2UiSurface` | Blocking upstream `12.2.2` template defect |
| `samples/A2Ui.Avalonia.Composer.Host` | Full-trimmed `net10.0-browser` publish (`PublishTrimmed=true`, `TrimMode=full`, zero IL/trim warnings) + `tests/A2Ui.Wasm.E2E.Tests/Suites/AvaloniaWasmComposerHostE2eTests.cs` (all 18 components, `RENDER_SUCCESS`, canvas PNG, compressed size `< 5_423_711` bytes) | Blocking upstream `12.2.2` template defect, missing trimmed XAML resource, or unrecoverable WASM runtime error |

If triggered on sample `X`, revert **only** sample `X` to `<FluentTheme/>` (removing its `Avalonia.Themes.Fluent2` reference only if unused), add a comment citing the upstream Avalonia issue URL in `App.axaml` / `App.cs` (no SpecKit IDs), and record the decision in `CHANGELOG.md` `## [0.5.0]`.
