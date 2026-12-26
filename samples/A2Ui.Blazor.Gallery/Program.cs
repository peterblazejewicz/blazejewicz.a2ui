using Blazejewicz.A2Ui.Blazor.Gallery.Client.Services;
using Blazejewicz.A2Ui.Blazor.Gallery.Components;
using Blazejewicz.A2Ui.Blazor.Gallery.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddRazorComponents()
    .AddInteractiveServerComponents()
    .AddInteractiveWebAssemblyComponents();

builder.Services.AddA2UiBlazor();
builder.Services.AddSingleton<IGalleryExampleSource, FileGalleryExampleSource>();

var app = builder.Build();

app.Use(async (context, next) =>
{
    context.Response.Headers.ContentSecurityPolicy =
        "default-src 'self'; script-src 'self' 'wasm-unsafe-eval'; style-src 'self'; img-src 'self' https: data:; media-src 'self' https: data:; connect-src 'self' ws: wss:";
    await next().ConfigureAwait(false);
});

app.MapStaticAssets();
app.UseAntiforgery();

app.MapGet(
    "/api/examples",
    async (IGalleryExampleSource source, CancellationToken ct) =>
        Results.Ok(await source.LoadAsync(ct).ConfigureAwait(false))
);

app.MapPost(
    "/a2a",
    () =>
        Results.Ok(
            new
            {
                status = "ok",
                message = "A2UI Blazor Gallery demo A2A endpoint.",
            }
        )
);

app.MapGet(
    "/agui/sse",
    async (HttpResponse response, CancellationToken ct) =>
    {
        response.Headers.ContentType = "text/event-stream";
        response.Headers.CacheControl = "no-cache";
        await response.WriteAsync(
                "data: {\"version\":\"1.0\",\"createSurface\":{\"surfaceId\":\"sse-demo\",\"catalogId\":\"https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json\"}}\n\n"
                + "data: {\"version\":\"1.0\",\"updateComponents\":{\"surfaceId\":\"sse-demo\",\"components\":[{\"id\":\"root\",\"component\":\"Text\",\"text\":\"Streamed from /agui/sse\"}]}}\n\n",
                ct
            )
            .ConfigureAwait(false);
        await response.Body.FlushAsync(ct).ConfigureAwait(false);
    }
);

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(Blazejewicz.A2Ui.Blazor.Gallery.Client.Pages.WasmGallery).Assembly);

await app.RunAsync().ConfigureAwait(false);

/// <summary>Host entry point type exposed for <c>WebApplicationFactory&lt;Program&gt;</c> E2E tests.</summary>
public partial class Program;
