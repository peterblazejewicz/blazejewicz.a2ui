using Blazejewicz.A2Ui.Blazor.Gallery.Client.Services;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.Services.AddScoped(_ => new HttpClient
{
    BaseAddress = new Uri(builder.HostEnvironment.BaseAddress),
});
builder.Services.AddScoped<IGalleryExampleSource, HttpGalleryExampleSource>();
builder.Services.AddA2UiBlazor();

await builder.Build().RunAsync().ConfigureAwait(false);
