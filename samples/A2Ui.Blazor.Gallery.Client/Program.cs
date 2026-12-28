using Blazejewicz.A2Ui.Blazor.Gallery.Client;
using Blazejewicz.A2Ui.Blazor.Gallery.Client.Services;
using Blazejewicz.A2Ui.CustomCatalog.Sample.Blazor;
using Blazejewicz.A2Ui.Gallery.Shared.Telemetry;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
if (string.Equals(builder.HostEnvironment.Environment, "StandalonePlayground", StringComparison.Ordinal))
{
    builder.RootComponents.Add<PlaygroundApp>("#a2ui-playground-app");
}

builder.Services.AddScoped(_ => new HttpClient
{
    BaseAddress = new Uri(builder.HostEnvironment.BaseAddress),
});
builder.Services.AddScoped<IGalleryExampleSource, HttpGalleryExampleSource>();
builder.Services.AddSingleton<GalleryTelemetryCollector>();
builder.Services.AddA2UiBlazor(static options => options.AddSampleCustomCatalog());

await builder.Build().RunAsync().ConfigureAwait(false);
