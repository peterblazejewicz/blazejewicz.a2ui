# Contract: Package Metadata, XML Docs, and DI Override Tests

**Feature**: `012-blazor-hybrid-docs` | **Date**: 2026-12-30 | **Spec**: [spec.md](../spec.md)

## 1. `src/A2Ui.Blazor/A2Ui.Blazor.csproj`

- Update `<Description>` to:
  ```xml
  <Description>A2UI renderer for ASP.NET Core Blazor (Server, WebAssembly, Auto, Static SSR) and Blazor Hybrid (MAUI, WPF, WinForms)</Description>
  ```
- Add `<PackageTags>` preserving inherited root tags (and letting `Directory.Build.targets` append `;lock-step:a2ui`):
  ```xml
  <PackageTags>$(PackageTags);blazor-hybrid;maui</PackageTags>
  ```
- Leave `<TargetFramework>net10.0</TargetFramework>`, `<LockStepTrain>a2ui</LockStepTrain>`, `<IsAotCompatible>true</IsAotCompatible>`, `<SupportedPlatform Include="browser" />`, and all `<PackageReference>` / `<ProjectReference>` elements unchanged.
- Do not modify `Directory.Build.props`, `Directory.Build.targets`, or `Directory.Packages.props`.

### Resulting `.nuspec` Invariant
When packed via `tools/pack.ps1 -Local` or `tools/pack.sh --local`:
- `<description>` contains `Blazor Hybrid` and `MAUI, WPF, WinForms`.
- `<tags>` contains inherited base tags (`a2ui`, `blazor`, etc.), `blazor-hybrid`, `maui`, and `lock-step:a2ui`.
- Exact `[version]` dependency pin on `Blazejewicz.A2Ui.Core` remains unchanged.

## 2. XML Documentation Comments (Zero Runtime Code Changes)

- `src/A2Ui.Blazor/DependencyInjection/A2UiBlazorServiceCollectionExtensions.cs`:
  - Update `<summary>` on `AddA2UiBlazor` to state that it registers services for ASP.NET Core Blazor (Server, WebAssembly, Auto, Static SSR) and Blazor Hybrid (MAUI, WPF, WinForms), noting that Hybrid hosts can register a custom `IUrlLauncher` before calling `AddA2UiBlazor()` to delegate external URLs to the operating system browser (uses `TryAddScoped<IUrlLauncher>`).
- `src/A2Ui.Blazor/Services/BlazorUrlLauncher.cs`:
  - Update class `<summary>` to clarify that the default launcher invokes browser `window.open` via the ES module interop helper, and that Blazor Hybrid hosts (MAUI, WPF, WinForms) can override it by registering a custom `IUrlLauncher` before `AddA2UiBlazor()`.
- No changes to method signatures, DI registrations, or executable statements in `src/A2Ui.Blazor/`.
- No changes whatsoever to `src/A2Ui.AgUi/`.
- Compiles with `GenerateDocumentationFile=true` and zero warnings under `TreatWarningsAsErrors=true` in `Release`.

## 3. Unit Test Contract (`tests/A2Ui.Blazor.Tests/BlazorSecurityAndDiTests.cs`)

Add two `[Fact]` methods in `public sealed class BlazorSecurityAndDiTests` matching repo naming (`Subject_Condition_Expected`) and formatting conventions:

1. **`AddA2UiBlazor_CustomIUrlLauncherRegisteredBefore_TakesPrecedenceOverDefault`**
   - Registers a test spy `IUrlLauncher` as `Scoped` **before** calling `services.AddA2UiBlazor()`.
   - Builds `ServiceProvider` with `new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true }`.
   - Creates a scope and asserts `scope.ServiceProvider.GetRequiredService<IUrlLauncher>()` is `Assert.Same` as the registered spy (and not `BlazorUrlLauncher`).

2. **`A2UiSurface_OpenUrlButton_DispatchesToCustomIUrlLauncherInWebViewHostAsync`**
   - Uses `BunitContext` with `JSInterop.Mode = JSRuntimeMode.Loose` and `Renderer.SetRendererInfo(new RendererInfo("WebView", isInteractive: true))`.
   - Registers a test spy `IUrlLauncher` as `Scoped` **before** calling `bunitContext.Services.AddA2UiBlazor()`.
   - Processes a v1.0 surface containing a `Button` whose `action.functionCall` uses `"@call": "openUrl"` and `"args": { "url": "https://github.com/a2ui-project/a2ui" }` (no `"returnType": "void"`).
   - Renders `<A2UiSurface SurfaceId="..." />` and invokes `cut.Find("button.a2ui-button").Click()`.
   - Asserts:
     - spy invocation count is `1`
     - received `Uri.AbsoluteUri` is `"https://github.com/a2ui-project/a2ui"`
     - received `hasUserActivation` is `true`
- Zero existing assertions in `BlazorSecurityAndDiTests.cs` or `QuickstartSnippetTests.cs` are altered or relaxed.
