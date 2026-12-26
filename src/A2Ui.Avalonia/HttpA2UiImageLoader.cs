using System.Net;
using Avalonia.Media.Imaging;
using Blazejewicz.A2Ui.Core.Rendering;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Blazejewicz.A2Ui.Avalonia;

/// <summary>
/// Default <see cref="IA2UiImageLoader"/> supporting inline <c>data:image/*</c> decoding
/// and lazy, platform-aware HTTP(S) downloads that avoid <see cref="SocketsHttpHandler"/> on browser WASM,
/// validate redirects against <see cref="MediaUrlPolicy"/>, buffer responses asynchronously for .NET 10 WASM
/// streaming compatibility, and strip query strings/fragments from diagnostic logs.
/// </summary>
/// <param name="httpClientFactory">
/// Optional factory returning the <see cref="HttpClient"/> to use for HTTP(S) downloads.
/// When <see langword="null"/>, a lazy platform-appropriate shared client is used
/// (<see cref="HttpClientHandler"/> on browser WASM, <see cref="SocketsHttpHandler"/> with
/// <c>AllowAutoRedirect = false</c> on desktop/server).
/// </param>
/// <param name="mediaUrlPolicy">
/// Optional <see cref="MediaUrlPolicy"/> used to re-validate HTTP redirect targets.
/// Defaults to <see cref="MediaUrlPolicy.Default"/>.
/// </param>
/// <param name="logger">Optional logger for image loading diagnostics.</param>
/// <param name="baseUri">
/// Optional absolute <c>http</c> or <c>https</c> base URI used to resolve relative image URLs
/// when the underlying <see cref="HttpClient.BaseAddress"/> is <see langword="null"/>.
/// </param>
public sealed partial class HttpA2UiImageLoader(
    Func<HttpClient>? httpClientFactory = null,
    MediaUrlPolicy? mediaUrlPolicy = null,
    ILogger? logger = null,
    Uri? baseUri = null
) : IA2UiImageLoader
{
    private const int MaxRedirects = 3;

    private static readonly Lazy<HttpClient> s_defaultClient = new(CreatePlatformHttpClient);

    private readonly Func<HttpClient> _httpClientFactory = httpClientFactory ?? (static () => s_defaultClient.Value);
    private readonly MediaUrlPolicy _mediaUrlPolicy = mediaUrlPolicy ?? MediaUrlPolicy.Default;
    private readonly ILogger _logger = logger ?? NullLogger.Instance;
    private readonly Uri? _baseUri = baseUri;

    /// <inheritdoc />
    public async ValueTask<Bitmap?> LoadAsync(Uri uri, int maxBytes, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(uri);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxBytes);

        if (uri.IsAbsoluteUri && string.Equals(uri.Scheme, "data", StringComparison.OrdinalIgnoreCase))
        {
            return this.LoadDataUri(uri, maxBytes);
        }

        return await this.LoadHttpUriAsync(uri, maxBytes, cancellationToken).ConfigureAwait(false);
    }

    private static HttpClient CreatePlatformHttpClient()
    {
        if (OperatingSystem.IsBrowser())
        {
            return new HttpClient(new HttpClientHandler())
            {
                Timeout = TimeSpan.FromSeconds(30),
            };
        }

        return new HttpClient(
            new SocketsHttpHandler
            {
                PooledConnectionLifetime = TimeSpan.FromMinutes(2),
                AllowAutoRedirect = false,
            }
        )
        {
            Timeout = TimeSpan.FromSeconds(30),
        };
    }

    private Bitmap? LoadDataUri(Uri uri, int maxBytes)
    {
        try
        {
            string raw = uri.OriginalString;
            if (!raw.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            ReadOnlySpan<char> rest = raw.AsSpan(5);
            int commaIdx = rest.IndexOf(',');
            if (commaIdx < 0)
            {
                return null;
            }

            ReadOnlySpan<char> header = rest[..commaIdx];
            ReadOnlySpan<char> payload = rest[(commaIdx + 1)..];
            bool isBase64 = header.EndsWith(";base64", StringComparison.OrdinalIgnoreCase);

            byte[] bytes;
            if (isBase64)
            {
                // Quick upper-bound check before allocating decoded buffer.
                int estimatedBytes = (int)((long)payload.Length * 3 / 4);
                if (estimatedBytes > maxBytes + 3)
                {
                    ImageLoaderLog.ImageExceedsSizeLimit(
                        this._logger,
                        "data:",
                        Math.Max(1, maxBytes / (1024 * 1024)),
                        estimatedBytes
                    );
                    return null;
                }

                bytes = Convert.FromBase64String(payload.ToString());
            }
            else
            {
                string decoded = Uri.UnescapeDataString(payload.ToString());
                if (System.Text.Encoding.UTF8.GetByteCount(decoded) > maxBytes)
                {
                    return null;
                }

                bytes = System.Text.Encoding.UTF8.GetBytes(decoded);
            }

            if (bytes.Length == 0 || bytes.Length > maxBytes)
            {
                return null;
            }

            using var ms = new MemoryStream(bytes, writable: false);
            return new Bitmap(ms);
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException or InvalidOperationException or IOException)
        {
            ImageLoaderLog.FailedToLoadImage(this._logger, "data:", ex);
            return null;
        }
    }

    private async Task<Bitmap?> LoadHttpUriAsync(Uri initialUri, int maxBytes, CancellationToken cancellationToken)
    {
        int maxMb = Math.Max(1, maxBytes / (1024 * 1024));
        Uri currentUri = initialUri;
        string logUrl = SanitizeUrlForLog(currentUri);

        try
        {
            HttpClient client = this._httpClientFactory();

            if (!currentUri.IsAbsoluteUri)
            {
                Uri? effectiveBase = this._baseUri ?? client.BaseAddress;
                if (effectiveBase is null || !Uri.TryCreate(effectiveBase, currentUri, out Uri? resolved))
                {
                    return null;
                }

                if (!this.TryValidateHttpTarget(resolved.OriginalString, previousUri: null, out Uri? safeResolved))
                {
                    ImageLoaderLog.BlockedRelativeUrl(this._logger, logUrl, SanitizeUrlForLog(resolved));
                    return null;
                }

                currentUri = safeResolved;
            }

            for (int redirectCount = 0; ; redirectCount++)
            {
                logUrl = SanitizeUrlForLog(currentUri);
                using HttpResponseMessage response = await client
                    .GetAsync(currentUri, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                    .ConfigureAwait(false);

                // On non-browser platforms, follow safe HTTP(S) redirects manually for any client that returns 3xx
                // and reject non-HTTP(S) schemes (including data:) as well as HTTPS->HTTP downgrades.
                if (!OperatingSystem.IsBrowser() && IsRedirectStatusCode(response.StatusCode))
                {
                    if (redirectCount >= MaxRedirects || response.Headers.Location is not { } location)
                    {
                        return null;
                    }

                    Uri nextUri = location.IsAbsoluteUri ? location : new Uri(currentUri, location);
                    if (!this.TryValidateHttpTarget(nextUri.OriginalString, currentUri, out Uri? safeNext))
                    {
                        ImageLoaderLog.BlockedRedirect(this._logger, logUrl, SanitizeUrlForLog(nextUri));
                        return null;
                    }

                    currentUri = safeNext;
                    continue;
                }

                response.EnsureSuccessStatusCode();

                if (response.Content.Headers.ContentLength is long contentLength && contentLength > maxBytes)
                {
                    ImageLoaderLog.ImageExceedsSizeLimit(
                        this._logger,
                        logUrl,
                        maxMb,
                        (int)Math.Min(contentLength, int.MaxValue)
                    );
                    return null;
                }

                // Always copy asynchronously into a MemoryStream before constructing Bitmap:
                // .NET 10 browser-wasm returns BrowserHttpReadStream, which throws on synchronous Read().
                using Stream contentStream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
                using var ms = new MemoryStream(
                    response.Content.Headers.ContentLength is long cl and > 0 and <= int.MaxValue ? (int)cl : 0
                );
                byte[] buffer = new byte[81920];
                int totalRead = 0;
                while (true)
                {
                    int read = await contentStream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
                    if (read == 0)
                    {
                        break;
                    }

                    totalRead += read;
                    if (totalRead > maxBytes)
                    {
                        ImageLoaderLog.ImageExceedsSizeLimit(this._logger, logUrl, maxMb, totalRead);
                        return null;
                    }

                    ms.Write(buffer, 0, read);
                }

                ms.Position = 0;
                return new Bitmap(ms);
            }
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (Exception ex)
        {
            ImageLoaderLog.FailedToLoadImage(this._logger, logUrl, ex);
            return null;
        }
    }

    internal bool TryValidateHttpTarget(
        string candidateUrl,
        Uri? previousUri,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Uri? safeUri
    )
    {
        safeUri = null;
        if (!this._mediaUrlPolicy.IsAllowed(candidateUrl, out Uri? validated) || !validated.IsAbsoluteUri)
        {
            return false;
        }

        string scheme = validated.Scheme.ToLowerInvariant();
        if (scheme is not ("http" or "https"))
        {
            return false;
        }

        if (
            previousUri?.IsAbsoluteUri == true
            && string.Equals(previousUri.Scheme, "https", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(scheme, "https", StringComparison.OrdinalIgnoreCase)
        )
        {
            return false;
        }

        safeUri = validated;
        return true;
    }

    private static bool IsRedirectStatusCode(HttpStatusCode statusCode) =>
        statusCode is HttpStatusCode.MovedPermanently
            or HttpStatusCode.Found
            or HttpStatusCode.SeeOther
            or HttpStatusCode.TemporaryRedirect
            or HttpStatusCode.PermanentRedirect;

    internal static string SanitizeUrlForLog(Uri uri)
    {
        if (!uri.IsAbsoluteUri)
        {
            string raw = uri.OriginalString;
            int cut = raw.IndexOfAny(['?', '#']);
            return cut >= 0 ? raw[..cut] : raw;
        }

        if (string.Equals(uri.Scheme, "data", StringComparison.OrdinalIgnoreCase))
        {
            return "data:";
        }

        return uri.GetComponents(UriComponents.SchemeAndServer | UriComponents.Path, UriFormat.UriEscaped);
    }
}

internal static partial class ImageLoaderLog
{
    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Warning,
        Message = "Image at '{Url}' exceeds {MaxMb} MB limit ({ActualBytes} bytes), skipping"
    )]
    public static partial void ImageExceedsSizeLimit(ILogger logger, string url, int maxMb, int actualBytes);

    [LoggerMessage(EventId = 2, Level = LogLevel.Warning, Message = "Failed to load image from '{Url}'")]
    public static partial void FailedToLoadImage(ILogger logger, string url, Exception exception);

    [LoggerMessage(
        EventId = 3,
        Level = LogLevel.Warning,
        Message = "Blocked image redirect from '{FromUrl}' to disallowed target '{ToUrl}'"
    )]
    public static partial void BlockedRedirect(ILogger logger, string fromUrl, string toUrl);

    [LoggerMessage(
        EventId = 4,
        Level = LogLevel.Warning,
        Message = "Blocked relative image URL '{RawUrl}' resolved to disallowed target '{ResolvedUrl}'"
    )]
    public static partial void BlockedRelativeUrl(ILogger logger, string rawUrl, string resolvedUrl);
}
