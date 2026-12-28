using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;

namespace Blazejewicz.A2Ui.Wasm.E2E.Tests.Fixtures;

/// <summary>
/// Starts three loopback Kestrel servers on ephemeral ports:
/// <list type="bullet">
/// <item><see cref="HarnessOrigin"/> (Port A): serves the embedded Composer test harness HTML.</item>
/// <item><see cref="HostOrigin"/> (Port B): serves a published WASM <c>wwwroot</c> under a subpath with Brotli <c>.br</c> precompression and strict CSP.</item>
/// <item><see cref="AttackerOrigin"/> (Port C): untrusted origin used to verify <c>frame-ancestors</c> and <c>postMessage</c> origin isolation.</item>
/// </list>
/// </summary>
public sealed class WasmStaticHostServer : IAsyncDisposable
{
    private readonly WebApplication _harnessApp;
    private readonly WebApplication _hostApp;
    private readonly WebApplication _attackerApp;

    private WasmStaticHostServer(
        WebApplication harnessApp,
        WebApplication hostApp,
        WebApplication attackerApp,
        string harnessOrigin,
        string hostOrigin,
        string attackerOrigin,
        string subPath
    )
    {
        this._harnessApp = harnessApp;
        this._hostApp = hostApp;
        this._attackerApp = attackerApp;
        this.HarnessOrigin = harnessOrigin;
        this.HostOrigin = hostOrigin;
        this.AttackerOrigin = attackerOrigin;
        this.SubPath = subPath;
    }

    public string HarnessOrigin { get; }

    public string HostOrigin { get; }

    public string AttackerOrigin { get; }

    public string SubPath { get; }

    public string RendererUrl => $"{this.HostOrigin}{this.SubPath}?origin={Uri.EscapeDataString(this.HarnessOrigin)}";

    public string HarnessUrl => $"{this.HarnessOrigin}/harness.html";

    public string GetHarnessUrl(string? preset = null, string? catalog = null)
    {
        var query = new List<string>();
        if (!string.IsNullOrEmpty(preset))
        {
            query.Add($"preset={Uri.EscapeDataString(preset)}");
        }

        if (!string.IsNullOrEmpty(catalog))
        {
            query.Add($"catalog={Uri.EscapeDataString(catalog)}");
        }

        return query.Count == 0
            ? this.HarnessUrl
            : $"{this.HarnessUrl}?{string.Join('&', query)}";
    }

    public string OffscreenHarnessUrl => $"{this.HarnessOrigin}/offscreen.html";

    public string AttackerUrl => $"{this.AttackerOrigin}/attack.html";

    public static async Task<WasmStaticHostServer> StartAsync(string wwwrootPath, string subPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(wwwrootPath);
        if (!Directory.Exists(wwwrootPath))
        {
            throw new DirectoryNotFoundException($"Published WASM wwwroot was not found: '{wwwrootPath}'");
        }

        string normalizedSubPath = subPath.StartsWith('/') ? subPath : "/" + subPath;
        if (!normalizedSubPath.EndsWith('/'))
        {
            normalizedSubPath += "/";
        }

        WebApplication harnessApp = CreateLoopbackApp();
        WebApplication hostApp = CreateLoopbackApp();
        WebApplication attackerApp = CreateLoopbackApp();

        string harnessOrigin = string.Empty;
        string hostOrigin = string.Empty;
        string attackerOrigin = string.Empty;

        harnessApp.MapGet("/harness.html", (HttpRequest req) =>
        {
            string presetQuery = req.Query.TryGetValue("preset", out Microsoft.Extensions.Primitives.StringValues presetValues)
                ? string.Concat(presetValues.Select(v => $"&preset={Uri.EscapeDataString(v ?? string.Empty)}"))
                : string.Empty;
            string catalogQuery = req.Query.TryGetValue("catalog", out Microsoft.Extensions.Primitives.StringValues catalogValues)
                ? string.Concat(catalogValues.Select(v => $"&catalog={Uri.EscapeDataString(v ?? string.Empty)}"))
                : string.Empty;
            return Results.Content(
                BuildHarnessHtml($"{hostOrigin}{normalizedSubPath}?origin={Uri.EscapeDataString(harnessOrigin)}{presetQuery}{catalogQuery}", offscreen: false),
                "text/html"
            );
        });
        harnessApp.MapGet("/offscreen.html", () => Results.Content(BuildHarnessHtml($"{hostOrigin}{normalizedSubPath}?origin={Uri.EscapeDataString(harnessOrigin)}", offscreen: true), "text/html"));

        attackerApp.MapGet("/attack.html", () => Results.Content(BuildAttackerHtml($"{hostOrigin}{normalizedSubPath}?origin={Uri.EscapeDataString(attackerOrigin)}"), "text/html"));

        var contentTypeProvider = new FileExtensionContentTypeProvider();
        contentTypeProvider.Mappings[".wasm"] = "application/wasm";
        contentTypeProvider.Mappings[".br"] = "application/octet-stream";
        contentTypeProvider.Mappings[".json"] = "application/json";
        contentTypeProvider.Mappings[".js"] = "text/javascript";
        contentTypeProvider.Mappings[".mjs"] = "text/javascript";
        contentTypeProvider.Mappings[".dat"] = "application/octet-stream";
        contentTypeProvider.Mappings[".pdb"] = "application/octet-stream";
        contentTypeProvider.Mappings[".blat"] = "application/octet-stream";
        contentTypeProvider.Mappings[".webcil"] = "application/octet-stream";

        string trimmedSubPath = normalizedSubPath.TrimEnd('/');
        hostApp.Use(async (context, next) =>
        {
            context.Response.Headers.ContentSecurityPolicy =
                $"default-src 'self'; script-src 'self' 'wasm-unsafe-eval'; style-src 'self'; img-src 'self' https: data:; media-src 'self' https: data:; connect-src 'self' https:; frame-ancestors 'self' {harnessOrigin}";
            context.Response.Headers["X-Content-Type-Options"] = "nosniff";
            await next().ConfigureAwait(false);
        });

        hostApp.MapGet($"{normalizedSubPath}composer-config.json", () =>
            Results.Content($$"""{"allowedOrigins":["{{harnessOrigin}}"]}""", "application/json")
        );

        // Precompressed Brotli sidecar middleware so Layer 3 measures real .br wire bytes (REQ-WEB-2).
        hostApp.Use(async (context, next) =>
        {
            string reqPath = context.Request.Path.Value ?? string.Empty;
            if (!reqPath.StartsWith(trimmedSubPath, StringComparison.Ordinal))
            {
                await next().ConfigureAwait(false);
                return;
            }

            if (string.Equals(reqPath, $"{normalizedSubPath}composer-config.json", StringComparison.Ordinal))
            {
                await next().ConfigureAwait(false);
                return;
            }

            string relative = reqPath[trimmedSubPath.Length..].TrimStart('/');
            if (string.IsNullOrEmpty(relative))
            {
                relative = "index.html";
            }

            string fullPath = Path.GetFullPath(Path.Combine(wwwrootPath, relative.Replace('/', Path.DirectorySeparatorChar)));
            string rootPrefix = Path.GetFullPath(wwwrootPath);
            if (!fullPath.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }

            string acceptEncoding = context.Request.Headers.AcceptEncoding.ToString();
            string brPath = fullPath + ".br";
            if (acceptEncoding.Contains("br", StringComparison.OrdinalIgnoreCase) && File.Exists(brPath))
            {
                if (!contentTypeProvider.TryGetContentType(fullPath, out string? mimeType))
                {
                    mimeType = "application/octet-stream";
                }

                context.Response.ContentType = mimeType;
                context.Response.Headers.ContentEncoding = "br";
                context.Response.Headers.Vary = "Accept-Encoding";
                await context.Response.SendFileAsync(brPath, context.RequestAborted).ConfigureAwait(false);
                return;
            }

            await next().ConfigureAwait(false);
        });

        hostApp.UseFileServer(new FileServerOptions
        {
            RequestPath = trimmedSubPath,
            FileProvider = new PhysicalFileProvider(wwwrootPath),
            EnableDefaultFiles = true,
            StaticFileOptions =
            {
                ContentTypeProvider = contentTypeProvider,
                ServeUnknownFileTypes = true,
                DefaultContentType = "application/octet-stream",
            },
        });

        await harnessApp.StartAsync().ConfigureAwait(false);
        await hostApp.StartAsync().ConfigureAwait(false);
        await attackerApp.StartAsync().ConfigureAwait(false);

        harnessOrigin = harnessApp.Urls.First();
        hostOrigin = hostApp.Urls.First();
        attackerOrigin = attackerApp.Urls.First();

        return new WasmStaticHostServer(harnessApp, hostApp, attackerApp, harnessOrigin, hostOrigin, attackerOrigin, normalizedSubPath);
    }

    public async ValueTask DisposeAsync()
    {
        await this._attackerApp.DisposeAsync().ConfigureAwait(false);
        await this._hostApp.DisposeAsync().ConfigureAwait(false);
        await this._harnessApp.DisposeAsync().ConfigureAwait(false);
    }

    private static WebApplication CreateLoopbackApp()
    {
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        return builder.Build();
    }

    private static string BuildHarnessHtml(string iframeSrc, bool offscreen)
    {
        string spacer = offscreen ? "<div style=\"height: 3200px;\"></div>" : "";
        return $$"""
            <!DOCTYPE html>
            <html lang="en">
            <head>
              <meta charset="utf-8" />
              <title>A2UI Composer Layer 3 Harness</title>
            </head>
            <body>
              {{spacer}}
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
    }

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
