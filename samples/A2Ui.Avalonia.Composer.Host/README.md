# A2Ui.Avalonia.Composer.Host

Standalone trimmed Avalonia WebAssembly host (`net10.0-browser`) for embedding `Blazejewicz.A2Ui.Avalonia` inside A2UI Composer (`A2Ui.Wasm.slnx`).

Requires `dotnet workload install wasm-tools-net10`. Supports `?preset=fluent2|composer` and `?catalog=sample` query parameters.

- Publish: `dotnet publish samples/A2Ui.Avalonia.Composer.Host/A2Ui.Avalonia.Composer.Host.csproj --configuration Release`
- Guide: [`../../docs/composer-dx.md`](../../docs/composer-dx.md)
