# Getting Started with Blazejewicz.A2Ui

This tutorial walks through installing `Blazejewicz.A2Ui`, setting up host prerequisites, rendering your first [A2UI](https://github.com/a2ui-project/a2ui) `v1.0` surface, handling user actions and two-way data bindings, and streaming updates over AG-UI in **.NET 10** (`net10.0` LTS).

> **SDK requirement:** Package **consumers** need only the **.NET 10 SDK** (`net10.0`). Building this **repository** from source uses the pinned **.NET 11.0.101 SDK** via `global.json` (still targeting `net10.0` exclusively).

---

## 1. Choose & Install Packages

Packages are **not yet published on nuget.org**. Pre-1.0 (`0.x`) minor updates may include breaking API changes; use the local feed packing steps below until public releases start.

| Goal | Single Package to Install | Transitive Note | Version |
|---|---|---|---|
| Web UI (ASP.NET Core Blazor) | `Blazejewicz.A2Ui.Blazor` | Includes `Blazejewicz.A2Ui.Core` | `0.8.0` |
| Desktop UI (Avalonia 12) | `Blazejewicz.A2Ui.Avalonia` | Includes `Blazejewicz.A2Ui.Core` | `0.8.0` |
| AG-UI streaming bridge | `Blazejewicz.A2Ui.AgUi` | Includes `Blazejewicz.A2Ui.Core` & `Blazejewicz.AgUi.Protocol` | `0.8.0` |
| A2UI Composer iframe bridge | `Blazejewicz.A2Ui.Composer.Blazor` or `Blazejewicz.A2Ui.Composer.Avalonia` | Includes `Blazejewicz.A2Ui.Composer` & renderer | `0.2.0-preview.1` |

### Local Feed Packing (Until Public NuGet.org Publishing)

From a checkout of this repository, pack the 5 `lock-step:a2ui` packages into `artifacts/local-feed`:

```powershell
# PowerShell 7+ (pwsh)
pwsh -NoProfile -File tools/pack.ps1 -Local

# Windows PowerShell 5.1+
powershell -NoProfile -File tools/pack.ps1 -Local
```

```bash
# Bash (macOS / Linux)
bash tools/pack.sh --local
```

**Example output** (the timestamped `-local.<commits>.g<sha>.<ms>` suffix varies per run):

```text
==> Blazejewicz.AgUi.Protocol: 0.8.0-local.142.g4ca2cd2.1767042000000
==> Blazejewicz.A2Ui.Core: 0.8.0-local.142.g4ca2cd2.1767042000000
==> Blazejewicz.A2Ui.AgUi: 0.8.0-local.142.g4ca2cd2.1767042000000
==> Blazejewicz.A2Ui.Avalonia: 0.8.0-local.142.g4ca2cd2.1767042000000
==> Blazejewicz.A2Ui.Blazor: 0.8.0-local.142.g4ca2cd2.1767042000000
...
==> Add a nuget.config next to your .NET 10 project combining nuget.org and this local feed:
    <?xml version="1.0" encoding="utf-8"?>
    <configuration>
      <packageSources>
        <clear />
        <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
        <add key="a2ui-local" value="<PATH-TO-REPO>/artifacts/local-feed" />
      </packageSources>
    </configuration>

==> Then install packages (omit --source so transitive dependencies restore from nuget.org):
    dotnet add package Blazejewicz.A2Ui.Blazor --version 0.8.0-local.142.g4ca2cd2.1767042000000
```

Do **not** pass `--source <local-feed>` to `dotnet add package`: that restricts restore to the local folder alone and fails on a clean package cache when external transitive dependencies (`Avalonia`, `AGUI.Abstractions`, `Microsoft.Extensions.*`) need `nuget.org`.

To pack the 3 preview Composer bridge packages into the same feed:

```powershell
# PowerShell (pwsh or Windows PowerShell 5.1+) or Bash
dotnet pack src/A2Ui.Composer/A2Ui.Composer.csproj --configuration Release -o artifacts/local-feed
dotnet pack src/A2Ui.Composer.Blazor/A2Ui.Composer.Blazor.csproj --configuration Release -o artifacts/local-feed
dotnet pack src/A2Ui.Composer.Avalonia/A2Ui.Composer.Avalonia.csproj --configuration Release -o artifacts/local-feed
```

---

## 2. Blazor Onboarding

### 2.1 Add the Opt-In Stylesheet

`Blazejewicz.A2Ui.Blazor` ships an opt-in, CSP-safe `@layer a2ui.base, a2ui.composer;` stylesheet. Reference it inside `<head>` in `Components/App.razor` (Blazor Web App) or `wwwroot/index.html` (Blazor WebAssembly):

```html
<link href="_content/Blazejewicz.A2Ui.Blazor/css/a2ui-default.css" rel="stylesheet" />
```

To enable the optional A2UI Composer visual parity preset, append `a2ui-composer.css` right after `a2ui-default.css` (see [`theming.md`](theming.md)).

To keep a light-themed host page in light mode even when the operating system prefers dark mode, set `data-a2ui-theme="light"` on the root `<html>` element (the CSS selector targets `:root`, so placing it on an inner wrapper will not suppress OS dark mode):

```html
<html lang="en" data-a2ui-theme="light">
```

### 2.2 Register Services & Render Your First Surface

Register `AddA2UiBlazor()` in `Program.cs`:

```csharp
builder.Services.AddA2UiBlazor();
```

Add an interactive `@rendermode` (for example `@rendermode InteractiveServer`, `InteractiveWebAssembly`, or `InteractiveAuto`) on your page so button actions, modals, and two-way bindings run interactively. Static SSR renders initial markup safely, while interactive mode enables `a2ui-interop.js` (`<dialog>`, `openUrl`, CSSOM layout weights) and event callbacks.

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

### 2.3 Handle `UserAction` and `DataModel` Updates

Bind `OnUserAction` and `OnDataModelChanged` on `<A2UiSurface>` over an interactive `v1.0` Basic Catalog form (column, text field bound to `/name`, primary button emitting `submitted`, and button label text). Serialize actions back to your agent with `A2UiActionSerializer.Serialize(action, surface)` after guarding against a missing surface. Browse more payloads in [`catalogs/basic/v1/examples/`](../catalogs/basic/v1/examples/).

```razor
@rendermode InteractiveServer
@using Blazejewicz.A2Ui.Blazor.Components
@using Blazejewicz.A2Ui.Core.Actions
@using Blazejewicz.A2Ui.Core.Rendering
@using Blazejewicz.A2Ui.Core.Surfaces
@inject SurfaceManager Surfaces

<A2UiSurface SurfaceId="profile-form"
             OnUserAction="HandleActionAsync"
             OnDataModelChanged="HandleDataModelChanged" />

@code {
    protected override void OnInitialized()
    {
        if (Surfaces.GetSurface("profile-form") is not null) { return; }
        Surfaces.Process("""{"version":"1.0","createSurface":{"surfaceId":"profile-form","catalogId":"https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json"}}""");
        Surfaces.Process("""{"version":"1.0","updateDataModel":{"surfaceId":"profile-form","path":"/","value":{"name":""}}}""");
        Surfaces.Process("""{"version":"1.0","updateComponents":{"surfaceId":"profile-form","components":[{"id":"root","component":"Column","children":["name_field","submit_btn"]},{"id":"name_field","component":"TextField","label":"Name","value":{"@path":"/name"}},{"id":"submit_btn","component":"Button","child":"submit_label","variant":"primary","action":{"event":{"name":"submitted","context":{"name":{"@path":"/name"}}}}},{"id":"submit_label","component":"Text","text":"Submit"}]}}""");
    }

    private Task HandleActionAsync(UserActionEventArgs action)
    {
        if (Surfaces.GetSurface(action.SurfaceId) is { } surface)
        {
            string jsonEnvelope = A2UiActionSerializer.Serialize(action, surface);
            // Send jsonEnvelope back to your agent.
        }
        return Task.CompletedTask;
    }

    private void HandleDataModelChanged(DataModelChangedEventArgs change)
    {
        // Inspect change.SurfaceId, change.Path (RFC 6901 pointer), and change.Value.
    }
}
```

---

## 3. Avalonia Onboarding

### 3.1 Declare Host Theme & Package Prerequisites

`Blazejewicz.A2Ui.Avalonia` targets Avalonia `12.2.2` minimum and ships with **zero** `Avalonia.Themes.*` package dependencies so you control your host theme. In your desktop app project:

1. Install `Microsoft.Extensions.DependencyInjection` (for `ServiceCollection` / `BuildServiceProvider()`).
2. Install either `Avalonia.Themes.Fluent2` or `Avalonia.Themes.Fluent` and register it inside `App.axaml`:

```xml
<Application xmlns="https://github.com/avaloniaui"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
  <Application.Styles>
    <Fluent2Theme />
    <!-- Or: <FluentTheme /> -->
  </Application.Styles>
</Application>
```

### 3.2 Window Code-Behind: Register Services & Create a Surface

Replace `MyApp` with your application's root namespace. `A2UiSurface.SetHostServices(this, hostServices)` attaches the DI container to the window using an inherited Avalonia property so child `<a2ui:A2UiSurface>` controls receive services automatically:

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

### 3.3 Host `A2UiSurface` in Window AXAML

Host the control by `SurfaceId`. Because `HostServices` inherits down the logical tree from `A2UiSurface.SetHostServices(this, hostServices)`, no extra `DataContext` wrapper is required:

```xml
<Window xmlns="https://github.com/avaloniaui"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        xmlns:a2ui="using:Blazejewicz.A2Ui.Avalonia.Controls"
        x:Class="MyApp.MainWindow">
  <a2ui:A2UiSurface SurfaceId="hello" />
</Window>
```

### 3.4 Subscribe to `UserAction` and `DataModelChanged`

Populate the same `v1.0` Basic Catalog interactive form (`Column`, `TextField`, `Button`, `Text`), attach handlers directly on `A2UiSurface` (or bind `UserActionCommand`), and serialize actions with `A2UiActionSerializer.Serialize(action, surface)` after guarding against a missing surface. See [`catalogs/basic/v1/examples/`](../catalogs/basic/v1/examples/) for additional examples.

```csharp
using Blazejewicz.A2Ui.Avalonia.Controls;
using Blazejewicz.A2Ui.Core.Actions;
using Blazejewicz.A2Ui.Core.Rendering;
using Blazejewicz.A2Ui.Core.Surfaces;

surfaces.Process("""{"version":"1.0","createSurface":{"surfaceId":"profile-form","catalogId":"https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json"}}""");
surfaces.Process("""{"version":"1.0","updateDataModel":{"surfaceId":"profile-form","path":"/","value":{"name":""}}}""");
surfaces.Process("""{"version":"1.0","updateComponents":{"surfaceId":"profile-form","components":[{"id":"root","component":"Column","children":["name_field","submit_btn"]},{"id":"name_field","component":"TextField","label":"Name","value":{"@path":"/name"}},{"id":"submit_btn","component":"Button","child":"submit_label","variant":"primary","action":{"event":{"name":"submitted","context":{"name":{"@path":"/name"}}}}},{"id":"submit_label","component":"Text","text":"Submit"}]}}""");

surfaceControl.SurfaceId = "profile-form";
surfaceControl.UserAction += (_, action) =>
{
    if (surfaces.GetSurface(action.SurfaceId) is { } surface)
    {
        string jsonEnvelope = A2UiActionSerializer.Serialize(action, surface);
        // Send jsonEnvelope back to your agent.
    }
};

surfaceControl.DataModelChanged += (_, change) =>
{
    // Inspect change.SurfaceId, change.Path (RFC 6901 pointer), and change.Value.
};
```

---

## 4. Stream UI Updates with AG-UI

Install `Blazejewicz.A2Ui.AgUi` alongside your renderer package, register `AddA2UiAgUi()`, and pump events from `SseEventParser` into `AgentEventBridge`. `AgentEventBridge` reads events on a background channel loop and marshals mutations through the renderer's `IUiDispatcher` (`ServiceLifetime.Singleton` for desktop apps; pass `ServiceLifetime.Scoped` for Blazor Server circuits).

For multi-turn conversations, **start the shared bridge once**, call `await bridge.FlushAsync(ct)` after each SSE stream turn (so all queued events finish dispatching without closing the channel), and call `await bridge.DisposeAsync()` only at application or circuit shutdown:

```csharp
using AGUI.Abstractions;
using Blazejewicz.A2Ui.AgUi;
using Blazejewicz.AgUi.Protocol.Transport;
using Microsoft.Extensions.DependencyInjection;

services.AddA2UiAvalonia(); // Or: services.AddA2UiBlazor();
services.AddA2UiAgUi(
    // Defaults already include "render_ui" and "update_surface".
    options => options.A2UiToolNames.Add("my_ui_tool"),
    lifetime: ServiceLifetime.Singleton // Use ServiceLifetime.Scoped for Blazor Server
);

var bridge = provider.GetRequiredService<AgentEventBridge>();
bridge.Start();

async Task ProcessTurnAsync(Stream sseStream, CancellationToken ct)
{
    await foreach (BaseEvent evt in SseEventParser.ParseAsync(sseStream, cancellationToken: ct))
    {
        await bridge.WriteEventAsync(evt, ct);
    }

    await bridge.FlushAsync(ct);
}

// Call for turn 1, turn 2, ... without disposing between turns.
await ProcessTurnAsync(turn1Stream, ct);
await ProcessTurnAsync(turn2Stream, ct);

// Dispose once when shutting down the app or Blazor circuit.
await bridge.DisposeAsync();
```

### Expected SSE Tool-Call Wire Format

`AgentEventBridge` accumulates `TOOL_CALL_ARGS` deltas for any tool name listed in `A2UiToolNames` (`"render_ui"` and `"update_surface"` by default) and parses the completed payload as newline-delimited JSON (one A2UI message per line). Because each `delta` value is itself a JSON string, escape embedded double quotes (`\"`) and separate lines with `\n`:

```text
data: {"type":"TOOL_CALL_START","toolCallId":"call_1","toolCallName":"render_ui"}

data: {"type":"TOOL_CALL_ARGS","toolCallId":"call_1","delta":"{\"version\":\"1.0\",\"createSurface\":{\"surfaceId\":\"s1\",\"catalogId\":\"https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json\"}}\n"}

data: {"type":"TOOL_CALL_ARGS","toolCallId":"call_1","delta":"{\"version\":\"1.0\",\"updateComponents\":{\"surfaceId\":\"s1\",\"components\":[{\"id\":\"root\",\"component\":\"Text\",\"text\":\"Hello from AG-UI\"}]}}"}

data: {"type":"TOOL_CALL_END","toolCallId":"call_1"}
```

---

## 5. Next Steps

* Explore all 79 golden examples in the live [Blazor Playground](https://peterblazejewicz.github.io/blazejewicz.a2ui/playground/) and same-origin [A2UI Composer](https://peterblazejewicz.github.io/blazejewicz.a2ui/composer/).
* Review the architecture diagram, 18 Basic Catalog `v1` components, and 14+12 functions in [`architecture.md`](architecture.md).
* Customize Fluent 2 tokens or enable the Composer parity overlay in [`theming.md`](theming.md).
* Build domain-specific `@catalogId` components using [`custom-catalogs.md`](custom-catalogs.md).
* Configure OpenTelemetry tracing, metrics, and structured logging with [`../TELEMETRY.md`](../TELEMETRY.md).
* Preview hosts inside A2UI Composer using [`composer-dx.md`](composer-dx.md).
* Contribute to the repository following [`../CONTRIBUTING.md`](../CONTRIBUTING.md).
