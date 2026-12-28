using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;

namespace Blazejewicz.A2Ui.Wasm.E2E.Tests.Fixtures;

/// <summary>
/// Simulates GitHub Pages static hosting across three loopback origins on ephemeral ports:
/// <list type="bullet">
/// <item><see cref="SiteOrigin"/>: mounts an assembled <c>_site/</c> directory under <c>/blazejewicz.a2ui/</c> using plain <c>UseFileServer</c> with zero custom HTTP headers and zero <c>.br</c> rewriting.</item>
/// <item><see cref="HarnessOrigin"/>: serves a parent Composer test harness HTML page.</item>
/// <item><see cref="AttackerOrigin"/>: untrusted parent origin used to verify runtime bridge origin isolation when HTTP <c>frame-ancestors</c> is absent.</item>
/// </list>
/// </summary>
public sealed class PlainStaticSiteServer : IAsyncDisposable
{
    public const string DefaultSiteBasePath = "/blazejewicz.a2ui/";

    private static readonly HashSet<string> s_allowedHosts = new(StringComparer.Ordinal)
    {
        "blazor-composer",
        "avalonia-composer",
    };

    private readonly WebApplication _siteApp;
    private readonly WebApplication _harnessApp;
    private readonly WebApplication _attackerApp;

    private PlainStaticSiteServer(
        WebApplication siteApp,
        WebApplication harnessApp,
        WebApplication attackerApp,
        string siteOrigin,
        string harnessOrigin,
        string attackerOrigin,
        string siteBasePath)
    {
        this._siteApp = siteApp;
        this._harnessApp = harnessApp;
        this._attackerApp = attackerApp;
        this.SiteOrigin = siteOrigin;
        this.HarnessOrigin = harnessOrigin;
        this.AttackerOrigin = attackerOrigin;
        this.SiteBasePath = siteBasePath;
    }

    public string SiteOrigin { get; }

    public string HarnessOrigin { get; }

    public string AttackerOrigin { get; }

    public string SiteBasePath { get; }

    public string LandingPageUrl => $"{this.SiteOrigin}{this.SiteBasePath}";

    public string GetHarnessUrl(string hostSlug, string? preset = null)
    {
        ValidateHostSlug(hostSlug);
        string baseQuery = $"?host={Uri.EscapeDataString(hostSlug)}";
        if (!string.IsNullOrEmpty(preset))
        {
            baseQuery += $"&preset={Uri.EscapeDataString(preset)}";
        }

        return $"{this.HarnessOrigin}/harness.html{baseQuery}";
    }

    public string GetAttackerUrl(string hostSlug)
    {
        ValidateHostSlug(hostSlug);
        return $"{this.AttackerOrigin}/attack.html?host={Uri.EscapeDataString(hostSlug)}";
    }

    public static async Task<PlainStaticSiteServer> StartAsync(string siteDirectory, string siteBasePath = DefaultSiteBasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(siteDirectory);
        if (!Directory.Exists(siteDirectory))
        {
            throw new DirectoryNotFoundException($"Assembled static site directory was not found: '{siteDirectory}'");
        }

        string normalizedBasePath = siteBasePath.StartsWith('/') ? siteBasePath : "/" + siteBasePath;
        if (!normalizedBasePath.EndsWith('/'))
        {
            normalizedBasePath += "/";
        }

        WebApplication siteApp = CreateLoopbackApp();
        WebApplication harnessApp = CreateLoopbackApp();
        WebApplication attackerApp = CreateLoopbackApp();

        string siteOrigin = string.Empty;
        string harnessOrigin = string.Empty;
        string attackerOrigin = string.Empty;

        var contentTypeProvider = new FileExtensionContentTypeProvider();
        contentTypeProvider.Mappings[".wasm"] = "application/wasm";
        contentTypeProvider.Mappings[".json"] = "application/json";
        contentTypeProvider.Mappings[".js"] = "text/javascript";
        contentTypeProvider.Mappings[".mjs"] = "text/javascript";
        contentTypeProvider.Mappings[".css"] = "text/css";
        contentTypeProvider.Mappings[".html"] = "text/html";
        contentTypeProvider.Mappings[".webcil"] = "application/octet-stream";
        contentTypeProvider.Mappings[".dat"] = "application/octet-stream";
        contentTypeProvider.Mappings[".blat"] = "application/octet-stream";
        contentTypeProvider.Mappings[".pdb"] = "application/octet-stream";

        // Intentionally plain UseFileServer: no custom CSP, frame-ancestors, COOP/COEP, or .br sidecar middleware.
        siteApp.UseFileServer(new FileServerOptions
        {
            RequestPath = normalizedBasePath.TrimEnd('/'),
            FileProvider = new PhysicalFileProvider(siteDirectory),
            EnableDefaultFiles = true,
            StaticFileOptions =
            {
                ContentTypeProvider = contentTypeProvider,
                ServeUnknownFileTypes = true,
                DefaultContentType = "application/octet-stream",
            },
        });

        string composerPrefix = $"{normalizedBasePath}composer/";
        string composerFallbackPath = Path.Combine(siteDirectory, "composer", "404.html");
        siteApp.Use(async (context, next) =>
        {
            await next().ConfigureAwait(false);
            if (context.Response.StatusCode == StatusCodes.Status404NotFound
                && !context.Response.HasStarted
                && context.Request.Path.StartsWithSegments(composerPrefix.TrimEnd('/'), StringComparison.Ordinal)
                && File.Exists(composerFallbackPath))
            {
                context.Response.StatusCode = StatusCodes.Status200OK;
                context.Response.ContentType = "text/html; charset=utf-8";
                await context.Response.SendFileAsync(composerFallbackPath, context.RequestAborted).ConfigureAwait(false);
            }
        });

        harnessApp.MapGet("/harness.html", (HttpRequest req) =>
        {
            string hostSlug = req.Query["host"].ToString();
            if (!s_allowedHosts.Contains(hostSlug))
            {
                return Results.BadRequest("Invalid host slug.");
            }

            string presetQuery = req.Query.TryGetValue("preset", out Microsoft.Extensions.Primitives.StringValues presetValues)
                ? string.Concat(presetValues.Select(v => $"&preset={Uri.EscapeDataString(v ?? string.Empty)}"))
                : string.Empty;
            string iframeSrc = $"{siteOrigin}{normalizedBasePath}{hostSlug}/?origin={Uri.EscapeDataString(harnessOrigin)}{presetQuery}";
            return Results.Content(BuildHarnessHtml(iframeSrc), "text/html");
        });

        attackerApp.MapGet("/attack.html", (HttpRequest req) =>
        {
            string hostSlug = req.Query["host"].ToString();
            if (!s_allowedHosts.Contains(hostSlug))
            {
                return Results.BadRequest("Invalid host slug.");
            }

            string iframeSrc = $"{siteOrigin}{normalizedBasePath}{hostSlug}/?origin={Uri.EscapeDataString(attackerOrigin)}";
            return Results.Content(BuildAttackerHtml(iframeSrc), "text/html");
        });

        await siteApp.StartAsync().ConfigureAwait(false);
        await harnessApp.StartAsync().ConfigureAwait(false);
        await attackerApp.StartAsync().ConfigureAwait(false);

        siteOrigin = siteApp.Urls.First();
        harnessOrigin = harnessApp.Urls.First();
        attackerOrigin = attackerApp.Urls.First();

        return new PlainStaticSiteServer(
            siteApp,
            harnessApp,
            attackerApp,
            siteOrigin,
            harnessOrigin,
            attackerOrigin,
            normalizedBasePath);
    }

    public async ValueTask DisposeAsync()
    {
        await this._attackerApp.DisposeAsync().ConfigureAwait(false);
        await this._harnessApp.DisposeAsync().ConfigureAwait(false);
        await this._siteApp.DisposeAsync().ConfigureAwait(false);
    }

    private static void ValidateHostSlug(string hostSlug)
    {
        if (!s_allowedHosts.Contains(hostSlug))
        {
            throw new ArgumentException($"Unsupported host slug '{hostSlug}'.", nameof(hostSlug));
        }
    }

    private static WebApplication CreateLoopbackApp()
    {
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        return builder.Build();
    }

    private static string BuildHarnessHtml(string iframeSrc) => $$"""
        <!DOCTYPE html>
        <html lang="en">
        <head>
          <meta charset="utf-8" />
          <title>A2UI Composer Plain Static Harness</title>
        </head>
        <body>
          <iframe id="renderer"
                  src="{{iframeSrc}}"
                  sandbox="allow-scripts allow-same-origin allow-forms"
                  style="width: 1024px; height: 768px; border: 1px solid #ccc;"></iframe>
          <script>
            window.__composerMessages = [];
            window.__composerHarness = {
              send(msg) {
                const frame = document.getElementById("renderer");
                frame.contentWindow.postMessage(msg, new URL(frame.src).origin);
              },
              clear() {
                window.__composerMessages = [];
              },
              getMessages() {
                return window.__composerMessages.slice();
              }
            };
            window.addEventListener("message", (event) => {
              const frame = document.getElementById("renderer");
              if (event.source !== frame.contentWindow) return;
              if (event.origin !== new URL(frame.src).origin) return;
              window.__composerMessages.push(event.data);
            });
          </script>
        </body>
        </html>
        """;

    private static string BuildAttackerHtml(string iframeSrc) => $$"""
        <!DOCTYPE html>
        <html lang="en">
        <head>
          <meta charset="utf-8" />
          <title>Untrusted Attacker Origin</title>
        </head>
        <body>
          <iframe id="victim" src="{{iframeSrc}}" sandbox="allow-scripts allow-same-origin allow-forms"></iframe>
          <script>
            window.__receivedFromVictim = [];
            window.addEventListener("message", (e) => {
              window.__receivedFromVictim.push({ origin: e.origin, data: e.data });
            });
            window.__trySpoof = () => {
              const f = document.getElementById("victim");
              f.contentWindow.postMessage({ type: "GET_CATALOG" }, "*");
            };
          </script>
        </body>
        </html>
        """;
}
