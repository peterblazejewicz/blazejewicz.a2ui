# Contract: Avalonia Options, Theme Dictionaries, and Package Delta

**Feature**: `001-dtcg-fluent2-tokens-and-styling`  
**Date**: 2026-12-27  
**Branch**: `feat/milestone-001`  
**Related**: [spec.md](../spec.md) | [data-model.md](../data-model.md) | [token-taxonomy-and-migration.md](token-taxonomy-and-migration.md)

---

## 1. `Blazejewicz.A2Ui.Avalonia.A2UiAvaloniaOptions`

Additive public property (existing `UseComposerTheme` and `MonospaceFontFamily` remain):

```csharp
/// <summary>
/// Gets or sets whether <see cref="Controls.A2UiSurface"/> automatically attaches
/// <see cref="Themes.A2UiDefaultStyles"/>. Defaults to <see langword="true"/>.
/// Set to <see langword="false"/> to omit default A2UI styling or register
/// <see cref="Themes.A2UiDefaultStyles"/> once in <c>Application.Styles</c>
/// for app-wide resource overrides.
/// </summary>
public bool UseDefaultStyles { get; set; } = true;
```

Also update the XML doc comment on `A2UiAvaloniaOptions.MonospaceFontFamily` to reference `A2UiFontFamilyMono` instead of retired `A2UiMonospaceFontFamily`.

---

## 2. Generated Compiled `ResourceDictionary` Types

Both types live in namespace `Blazejewicz.A2Ui.Avalonia.Themes` and follow the same trim-safe, NativeAOT-safe compiled XAML pattern as `A2UiDefaultStyles` and `A2UiComposerStyles`:

- `Blazejewicz.A2Ui.Avalonia.Themes.A2UiTokens : ResourceDictionary`
  - XAML: `src/A2Ui.Avalonia/Themes/A2UiTokens.axaml` *(generated — do not hand-edit)*
  - Code-behind: `src/A2Ui.Avalonia/Themes/A2UiTokens.axaml.cs` *(hand-authored, calls `AvaloniaXamlLoader.Load(this)`)*
  - Merged inside `src/A2Ui.Avalonia/Themes/A2UiDefaultStyles.axaml` via `<ResourceDictionary.MergedDictionaries>`.
- `Blazejewicz.A2Ui.Avalonia.Themes.A2UiComposerTokens : ResourceDictionary`
  - XAML: `src/A2Ui.Avalonia/Themes/A2UiComposerTokens.axaml` *(generated — do not hand-edit)*
  - Code-behind: `src/A2Ui.Avalonia/Themes/A2UiComposerTokens.axaml.cs` *(hand-authored, calls `AvaloniaXamlLoader.Load(this)`)*
  - Merged inside `src/A2Ui.Avalonia/Themes/A2UiComposerStyles.axaml` via `<ResourceDictionary.MergedDictionaries>`.

---

## 3. `Blazejewicz.A2Ui.Avalonia.Controls.A2UiSurface` Style Attachment Contract

Existing verified members preserved: `HostServicesProperty`, `GetHostServices`, `SetHostServices` (referencing theme types `Themes.A2UiDefaultStyles` and `Themes.A2UiComposerStyles`).

Behavior:
1. Both constructors (`A2UiSurface()` and `A2UiSurface(CatalogRegistry, IFunctionRegistry?, ILoggerFactory?)`) attach a tracked `_appliedDefaultStyles = new A2UiDefaultStyles()` instance to `this.Styles` so default behavior before `HostServices` attachment is unchanged.
2. When `ApplyHostServices(IServiceProvider?)` resolves `IOptions<A2UiAvaloniaOptions>`:
   - `UseDefaultStyles == false`: removes `_appliedDefaultStyles` (if present) and sets `_appliedDefaultStyles = null`. Manually added `A2UiDefaultStyles` instances are never removed.
   - `UseDefaultStyles == true`: if `_appliedDefaultStyles is null` and no `A2UiDefaultStyles` is already present in `this.Styles`, creates one and inserts it at index `0` so it stays beneath `A2UiComposerStyles` and consumer overrides.
   - `UseComposerTheme`: existing toggle behavior preserved.

---

## 4. `AvaloniaMarkdownHelper.ResolveMonospaceFont`

Update the resource lookup in `AvaloniaMarkdownHelper.ResolveMonospaceFont` (private helper called by `ApplyText` in `src/A2Ui.Avalonia/Catalog/Entries/AvaloniaMarkdownHelper.cs`) from `"A2UiMonospaceFontFamily"` to `"A2UiFontFamilyMono"`.

---

## 5. `.csproj` Theme Package Reference Delta (Clarification Q1)

All Avalonia packages remain pinned at **`12.1.5`** in `Directory.Packages.props` (upgrade to `12.2.x` is isolated in Milestone `002`).

| Project | Change |
|---------|--------|
| `src/A2Ui.Avalonia/A2Ui.Avalonia.csproj` | **Remove** `<PackageReference Include="Avalonia.Themes.Fluent" />` |
| `tests/A2Ui.Avalonia.Tests/A2Ui.Avalonia.Tests.csproj` | **Add** direct `<PackageReference Include="Avalonia.Themes.Fluent" />` |
| `tests/A2Ui.Composer.Tests/A2Ui.Composer.Tests.csproj` | **Add** direct `<PackageReference Include="Avalonia.Themes.Fluent" />` |
| `samples/A2Ui.Avalonia.{Gallery,Shell,Composer.Host}/*.csproj` | No change (already declare `Avalonia.Themes.Fluent`) |
