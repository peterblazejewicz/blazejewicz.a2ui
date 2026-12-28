using System.Text.Json;
using Blazejewicz.A2Ui.Blazor;
using Blazejewicz.A2Ui.Blazor.Composer.Host;
using Blazejewicz.A2Ui.Composer;
using Blazejewicz.A2Ui.CustomCatalog.Sample;
using Blazejewicz.A2Ui.CustomCatalog.Sample.Blazor;
using Blazejewicz.A2Ui.CustomCatalog.Sample.Composer;
using Microsoft.AspNetCore.Components;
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

builder.Services.AddOptions<A2UiComposerOptions>()
    .Configure<NavigationManager>((options, navigation) =>
    {
        if (SampleCustomCatalog.IsSampleCatalogRequested(navigation.Uri))
        {
            options.MergeSampleCustomCatalog();
        }
    });

builder.Services.AddOptions<A2UiBlazorOptions>()
    .Configure<NavigationManager>((blazorOptions, navigation) =>
    {
        if (SampleCustomCatalog.IsSampleCatalogRequested(navigation.Uri))
        {
            blazorOptions.AddSampleCustomCatalog();
        }
    });

await builder.Build().RunAsync().ConfigureAwait(false);
