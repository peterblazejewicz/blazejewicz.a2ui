# A2UI Local Gallery — Avalonia Desktop

A native Avalonia `12.2.2` desktop application rendering 79 golden A2UI specification examples (`v0.9`, `v0.9.1`, and `v1.0`) plus the Kitchen Sink and optional sample custom catalog using `Blazejewicz.A2Ui.Avalonia`.

## Features

* Loads 79 golden JSON examples (7 minimal `v0.9`, 36 basic `v0.9.1`, and 36 `v1.0` Basic Catalog `v1` examples) via shared `A2Ui.Gallery.Shared` (`GalleryCorpusLoader`).
* Header toggles: **Fluent 2 / Composer** theme preset, **Fluent 2 / classic Fluent** host theme (`<Fluent2Theme />` default, `<FluentTheme />` toggle), **Custom Catalog** (`MetricCard`, `RatingBar`), and **Light / Dark** theme mode.
* Sidebar with **Kitchen Sink (All Basic Components)**, protocol version filter, and search box (`Filter examples...`).
* Three-pane workbench with message stepper and 4 inspector tabs: `Events & Data`, `Live JSON` (with `#payload=` share links), `Telemetry`, and `Host Code`.
* Purely local and filesystem-based (no agent or network required).

## Build and Run

```powershell
# PowerShell (pwsh or Windows PowerShell 5.1+) or Bash
dotnet build samples/A2Ui.Avalonia.Gallery/A2Ui.Avalonia.Gallery.csproj --configuration Release
dotnet run --project samples/A2Ui.Avalonia.Gallery/A2Ui.Avalonia.Gallery.csproj --configuration Release
```

## Adding Custom Examples

Place valid A2UI JSON files under `Specs/minimal/`, `Specs/basic/`, or `Specs/v1_0/basic/` next to the built executable (`bin/Release/net10.0/Specs/...`). `GalleryCorpusLoader` derives each item's title from its filename and accepts either:

* A JSON object `{ "description": "...", "messages": [...] }` (optional `"description"`), or
* A top-level JSON array `[...]` of A2UI message envelopes.
