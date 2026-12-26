using System.Text.Json;
using Blazejewicz.A2Ui.Blazor.Composer.Host;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");

using var bootstrapClient = new HttpClient
{
    BaseAddress = new Uri(builder.HostEnvironment.BaseAddress),
};

string[] allowedOrigins = await ComposerHostCatalogData.LoadAllowedOriginsAsync(bootstrapClient).ConfigureAwait(false);
JsonElement? catalogSchema = await ComposerHostCatalogData.LoadCatalogSchemaAsync(bootstrapClient).ConfigureAwait(false);

builder.Services.AddA2UiComposerBlazor(options =>
    ComposerHostCatalogData.PopulateDefaults(options, allowedOrigins, catalogSchema)
);

await builder.Build().RunAsync().ConfigureAwait(false);
