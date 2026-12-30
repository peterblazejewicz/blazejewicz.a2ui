# Contract: Compiled Quick-Start Fixtures and Snippet Synchronization

**Feature**: `011-docs-onboarding-fixes` | **Date**: 2026-12-30

## 1. Fixture File Layout

- `tests/A2Ui.Avalonia.Tests/Fixtures/Quickstart/`
  - `.editorconfig` — folder-scoped, **no `root = true`**:
    ```ini
    [*.cs]
    generated_code = true
    ```
  - `MainWindow.axaml` — exact copy of `GalleryHostCodeSamples.AvaloniaQuickstartAxaml`
  - `MainWindow.axaml.cs` — exact copy of `GalleryHostCodeSamples.AvaloniaQuickstartCSharp`
- `tests/A2Ui.Blazor.Tests/Fixtures/Quickstart/`
  - `HelloQuickstartPage.razor` — exact copy of `GalleryHostCodeSamples.BlazorQuickstartRazor`

## 2. Canonical Snippet Contracts

### Avalonia (`xml` + `csharp`)

`MainWindow.axaml`:
```xml
<Window xmlns="https://github.com/avaloniaui"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        xmlns:a2ui="using:Blazejewicz.A2Ui.Avalonia.Controls"
        x:Class="MyApp.MainWindow">
  <a2ui:A2UiSurface SurfaceId="hello" />
</Window>
```

`MainWindow.axaml.cs`:
```csharp
using Avalonia.Controls;
using Blazejewicz.A2Ui.Avalonia.Controls;
using Blazejewicz.A2Ui.Core.Surfaces;
using Microsoft.Extensions.DependencyInjection;

namespace MyApp;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        var hostServices = new ServiceCollection().AddA2UiAvalonia().BuildServiceProvider();
        Closed += (_, _) => hostServices.Dispose();
        A2UiSurface.SetHostServices(this, hostServices);
        var surfaces = hostServices.GetRequiredService<SurfaceManager>();
        surfaces.Process("""{"version":"1.0","createSurface":{"surfaceId":"hello","catalogId":"https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json"}}""");
        surfaces.Process("""{"version":"1.0","updateComponents":{"surfaceId":"hello","components":[{"id":"root","component":"Text","text":"Hello A2UI!"}]}}""");
    }
}
```

### Blazor (`csharp` + `razor`)

DI registration (`csharp`):
```csharp
builder.Services.AddA2UiBlazor();
```

`HelloQuickstartPage.razor` (`razor`):
```razor
@using Blazejewicz.A2Ui.Blazor.Components
@using Blazejewicz.A2Ui.Core.Surfaces
@inject SurfaceManager Surfaces
<A2UiSurface SurfaceId="hello" />
@code {
    protected override void OnInitialized()
    {
        // The SurfaceManager outlives this page, so create the surface only once.
        if (Surfaces.GetSurface("hello") is not null) { return; }
        Surfaces.Process("""{"version":"1.0","createSurface":{"surfaceId":"hello","catalogId":"https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json"}}""");
        Surfaces.Process("""{"version":"1.0","updateComponents":{"surfaceId":"hello","components":[{"id":"root","component":"Text","text":"Hello A2UI!"}]}}""");
    }
}
```

## 3. Automated Test Contracts

1. **`tests/A2Ui.Avalonia.Tests/QuickstartSnippetTests.cs`**:
   - `[AvaloniaFact] AvaloniaQuickstartSnippet_CompilesAndRendersHelloSurface`: instantiates `new MyApp.MainWindow()`, calls `Show()`, asserts visual tree `TextBlock` descendants contain `"Hello A2UI!"`, closes the window.
   - `[Fact] AvaloniaQuickstartSnippets_MatchFixturesAndAllDocs`: normalizes line endings and verifies exact match of `GalleryHostCodeSamples.AvaloniaQuickstartAxaml` and `GalleryHostCodeSamples.AvaloniaQuickstartCSharp` against:
     - `tests/A2Ui.Avalonia.Tests/Fixtures/Quickstart/MainWindow.axaml`
     - `tests/A2Ui.Avalonia.Tests/Fixtures/Quickstart/MainWindow.axaml.cs`
     - `README.md` (`xml` and `csharp` fences)
     - `docs/getting-started.md` (`xml` and `csharp` fences)
     - `src/PackageReadme.md` (`xml` and `csharp` fences)
2. **`tests/A2Ui.Blazor.Tests/QuickstartSnippetTests.cs`**:
   - `[Fact] BlazorQuickstartSnippet_RendersAndRevisitsHelloSurface`: registers `AddA2UiBlazor()`, renders `HelloQuickstartPage`, asserts `"Hello A2UI!"`, disposes the rendered component, and renders `HelloQuickstartPage` a second time in the same `BunitContext` / scoped `SurfaceManager` asserting `"Hello A2UI!"` with zero exceptions.
   - `[Fact] BlazorQuickstartSnippets_MatchFixtureAndAllDocs`: normalizes line endings and verifies exact match of `GalleryHostCodeSamples.BlazorQuickstartCSharp` and `GalleryHostCodeSamples.BlazorQuickstartRazor` against:
     - `tests/A2Ui.Blazor.Tests/Fixtures/Quickstart/HelloQuickstartPage.razor`
     - `README.md`, `docs/getting-started.md`, and `src/PackageReadme.md`
3. **Existing smoke check preserved**: `tests/A2Ui.Core.Tests/GallerySharedServicesTests.cs` (`GalleryHostCodeSamples_ProvidesNonEmptyBlazorAndAvaloniaSnippets`) remains green without change.
4. **No planning IDs or decorative emojis**: comments in fixture `.cs`/`.razor` files describe behavior only (`ArchitectureInvariantTests`).
