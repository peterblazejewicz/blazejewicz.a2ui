# A2UI Blazor Gallery

Interactive ASP.NET Core Blazor Web App demonstrating `Blazejewicz.A2Ui.Blazor` across all interactive render modes over the 79 golden A2UI specification examples (`v0.9`, `v0.9.1`, and `v1.0`) plus the Kitchen Sink and optional sample custom catalog.

## Run

```powershell
# PowerShell (pwsh or Windows PowerShell 5.1+) or Bash
dotnet run --project samples/A2Ui.Blazor.Gallery/A2Ui.Blazor.Gallery.csproj --configuration Release
```

`Properties/launchSettings.json` sets `ASPNETCORE_ENVIRONMENT=Development` on `http://localhost:5000`, and `Program.cs` calls `builder.WebHost.UseStaticWebAssets()` so static assets work without publishing. To run published output in `Production`:

```powershell
# PowerShell (pwsh or Windows PowerShell 5.1+) or Bash
dotnet publish samples/A2Ui.Blazor.Gallery/A2Ui.Blazor.Gallery.csproj --configuration Release -o artifacts/blazor-gallery
dotnet artifacts/blazor-gallery/A2Ui.Blazor.Gallery.dll
```

## Exporting Examples (CLI)

Pass `--export-examples <outputPath>` to write the normalized corpus JSON (`GalleryExampleItem[]`) atomically for static hosts such as `/playground/`:

```powershell
# PowerShell (pwsh or Windows PowerShell 5.1+) or Bash
dotnet run --no-build --configuration Release --project samples/A2Ui.Blazor.Gallery/A2Ui.Blazor.Gallery.csproj -- --export-examples _site/playground/examples.json
```

## Workbench Features & Routes

The workbench has three columns. They stack in this order on narrow screens:

- **Examples:** filter the 79 examples by name and protocol version. The Kitchen sink (every Basic Catalog component) and the custom catalog sample (`MetricCard`, `RatingBar`) come first in the list. The workbench opens on the v1.0 Flight Status example.
- **Surface:** choose a message to show the surface after exactly that many messages, or use **Next message** and **Reset**. A select switches the preset between **Fluent 2** and **Composer look**, and a button switches between light and dark.
- **Inspector**, with five tabs:
  - **JSON:** edit the messages and render them, or copy a `#payload=` link that opens them. JSON that cannot be shown leaves your text and the current surface in place.
  - **Data model:** the live values behind the surface.
  - **Events:** actions, data changes, and errors, newest first.
  - **Telemetry:** the recorded spans and counts.
  - **Host code:** the code that adds a surface to a Blazor app.

| Route | Render Mode | Purpose |
| :--- | :--- | :--- |
| `/` and `/server` | `InteractiveServer` | Runs A2UI surface state per SignalR circuit (scoped `SurfaceManager`). |
| `/wasm` | `InteractiveWebAssembly` | Runs A2UI rendering completely in the browser with zero `AGUI.Abstractions` dependency. |
| `/auto` | `InteractiveAuto` | Prerenders + starts on Server, then transitions to WebAssembly via `PersistentComponentState`. |
| `/wasm-stream` | `InteractiveWebAssembly` | Demonstrates progressive chunked SSE streaming (`SetBrowserResponseStreamingEnabled(true)`) from `/agui/sse` with `/a2a` action round-trip. |
| `/playground/` *(static Pages)* | Standalone Blazor WASM | Zero-install hosted build published by `tools/assemble-pages.{ps1,sh}` with static `examples.json` and `#payload=` share links. |

> Note: `/test-harness/{SessionId}` (`InteractiveServer`) is an inactive E2E test hook activated only when `IE2eHarnessStore` is registered by `A2Ui.Blazor.E2E.Tests`.

## Demo Endpoints

- `GET /api/examples` — Returns the normalized golden example catalog (`GalleryExampleItem[]`).
- `POST /a2a` — Lightweight demo A2A endpoint placeholder.
- `GET /agui/sse` — Chunked `text/event-stream` SSE demo endpoint emitting a `v1.0` `createSurface` payload followed by two chunked `updateComponents` payloads.

## Content Security Policy (CSP)

The host sets a strict CSP header with zero inline scripts and no `unsafe-eval`:

```text
default-src 'self'; script-src 'self' 'wasm-unsafe-eval'; style-src 'self'; img-src 'self' https: data:; media-src 'self' https: data:; connect-src 'self' ws: wss:
```

`Blazejewicz.A2Ui.Blazor` renders Markdown via pure-C# `RenderTreeBuilder` (zero `MarkupString`) and loads its standalone CSP-safe ES module (`_content/Blazejewicz.A2Ui.Blazor/js/a2ui-interop.js`) exclusively for native `<dialog>`, `openUrl`, and CSSOM `data-a2ui-weight` processing.
