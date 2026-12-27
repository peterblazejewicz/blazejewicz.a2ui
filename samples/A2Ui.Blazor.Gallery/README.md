# A2UI Blazor Gallery

Interactive ASP.NET Core Blazor Web App demonstrating `Blazejewicz.A2Ui.Blazor` across all three interactive render modes over the 79 golden A2UI specification examples (`v0.9`, `v0.9.1`, and `v1.0`).

## Run

```bash
dotnet run --project samples/A2Ui.Blazor.Gallery/A2Ui.Blazor.Gallery.csproj --configuration Release
```

`Properties/launchSettings.json` sets `ASPNETCORE_ENVIRONMENT=Development` on `http://localhost:5000`, and `Program.cs` calls `builder.WebHost.UseStaticWebAssets()` so static web assets (`_content/Blazejewicz.A2Ui.Blazor/...`, `_framework/blazor.web.js`) work across all shells and environments without needing a publish step. To run from published output in `Production`:

```bash
dotnet publish samples/A2Ui.Blazor.Gallery/A2Ui.Blazor.Gallery.csproj --configuration Release -o artifacts/blazor-gallery
cd artifacts/blazor-gallery
dotnet A2Ui.Blazor.Gallery.dll
```

## Routes

| Route | Render Mode | Purpose |
| :--- | :--- | :--- |
| `/` and `/server` | `InteractiveServer` | Runs A2UI surface state per SignalR circuit (scoped `SurfaceManager`). |
| `/wasm` | `InteractiveWebAssembly` | Runs A2UI rendering completely in the browser with zero `AGUI.Abstractions` dependency. |
| `/auto` | `InteractiveAuto` | Prerenders + starts on Server, then transitions seamlessly to WebAssembly using `PersistentComponentState`. |
| `/wasm-stream` | `InteractiveWebAssembly` | Demonstrates progressive chunked SSE streaming (`SetBrowserResponseStreamingEnabled(true)`) from `/agui/sse` with `/a2a` action round-trip. |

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

`Blazejewicz.A2Ui.Blazor` renders Markdown via pure-C# `RenderTreeBuilder` (zero `MarkupString`) and loads its standalone CSP-safe ES module (`_content/Blazejewicz.A2Ui.Blazor/js/a2ui-interop.js`) exclusively for native `<dialog>`, `openUrl`, and CSSOM `data-a2ui-weight` processing (zero inline scripts or inline styles).
