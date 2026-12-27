using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Blazejewicz.A2Ui.Core.Rendering;

namespace Blazejewicz.A2Ui.Composer;

/// <summary>
/// Host-supplied configuration for <see cref="ComposerBridgeSession"/>.
/// Nothing is hardcoded: callers supply allowed embedding origins, catalog schemas, demos, and component usages.
/// </summary>
public sealed class A2UiComposerOptions
{
    /// <summary>
    /// Gets the list of allowed parent embedding origins (for example, <c>"https://a2ui-project.github.io"</c>).
    /// Wildcards and opaque <c>"null"</c> origins are rejected.
    /// </summary>
    public IList<string> AllowedOrigins { get; } = [];

    /// <summary>
    /// Gets the ordered list of catalog schema JSON objects advertised in <see cref="ComposerMessageTypes.A2UiCatalog"/>.
    /// Place the primary (for example, v1.0) schema first followed by secondary (for example, v0.9) schemas.
    /// </summary>
    public IList<JsonElement> Catalogs { get; } = [];

    /// <summary>
    /// Gets the demo cards returned in response to <see cref="ComposerMessageTypes.GetDemos"/>.
    /// </summary>
    public IList<ComposerDemo> Demos { get; } = [];

    /// <summary>
    /// Gets the component usage snippets keyed by component type returned in response to
    /// <see cref="ComposerMessageTypes.GetComponentUsages"/>.
    /// </summary>
    public IDictionary<string, ComposerComponentUsage> ComponentUsages { get; } =
        new Dictionary<string, ComposerComponentUsage>(StringComparer.Ordinal);

    /// <summary>
    /// Gets or sets whether the host advertises <c>supportsHighlight: true</c> on
    /// <see cref="ComposerMessageTypes.RendererReady"/>.
    /// </summary>
    public bool SupportsHighlight { get; set; }

    /// <summary>
    /// Gets or sets the maximum UTF-8 byte length permitted for an inbound <c>postMessage</c> JSON string.
    /// Defaults to <see cref="ComposerProtocol.DefaultMaxInboundMessageBytes"/> (1 MiB).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="value"/> is less than or equal to zero.</exception>
    public int MaxInboundMessageBytes
    {
        get;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(value, 0);
            field = value;
        }
    } = ComposerProtocol.DefaultMaxInboundMessageBytes;

    /// <summary>
    /// Gets or sets the initial theme name (<c>"light"</c> or <c>"dark"</c>). Defaults to <c>"light"</c>.
    /// </summary>
    /// <exception cref="ArgumentException">Thrown when <paramref name="value"/> is not <c>"light"</c> or <c>"dark"</c>.</exception>
    public string DefaultTheme
    {
        get;
        set
        {
            if (value is not ("light" or "dark"))
            {
                throw new ArgumentException("Theme must be 'light' or 'dark'.", nameof(value));
            }

            field = value;
        }
    } = "light";

    /// <summary>
    /// Validates and normalizes an embedding origin string to <c>scheme://host[:non-default-port]</c>.
    /// </summary>
    /// <param name="rawOrigin">Candidate origin string from configuration or a browser message.</param>
    /// <param name="normalizedOrigin">Normalized lowercase origin string when valid.</param>
    /// <returns><see langword="true"/> when <paramref name="rawOrigin"/> is a valid HTTP(S) origin; otherwise <see langword="false"/>.</returns>
    public static bool TryNormalizeOrigin(
        string? rawOrigin,
        [NotNullWhen(true)] out string? normalizedOrigin
    )
    {
        normalizedOrigin = null;
        if (string.IsNullOrWhiteSpace(rawOrigin))
        {
            return false;
        }

        if (MediaUrlPolicy.ContainsControlCharacters(rawOrigin))
        {
            return false;
        }

        string trimmed = rawOrigin.Trim();
        if (
            string.Equals(trimmed, "null", StringComparison.OrdinalIgnoreCase)
            || trimmed.Contains('*', StringComparison.Ordinal)
        )
        {
            return false;
        }

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out Uri? uri))
        {
            return false;
        }

        string scheme = uri.Scheme.ToLowerInvariant();
        if (scheme is not ("http" or "https"))
        {
            return false;
        }

        if (MediaUrlPolicy.HasUserInfo(uri) || string.IsNullOrEmpty(uri.Host))
        {
            return false;
        }

        if (uri.AbsolutePath is not ("/" or "") || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
        {
            return false;
        }

        normalizedOrigin = uri.IsDefaultPort
            ? $"{scheme}://{uri.DnsSafeHost.ToLowerInvariant()}"
            : $"{scheme}://{uri.DnsSafeHost.ToLowerInvariant()}:{uri.Port}";
        return true;
    }

    internal IReadOnlyList<string> GetNormalizedAllowedOrigins()
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<string>(this.AllowedOrigins.Count);
        foreach (string raw in this.AllowedOrigins)
        {
            if (TryNormalizeOrigin(raw, out string? normalized) && seen.Add(normalized))
            {
                result.Add(normalized);
            }
        }

        return result;
    }
}
