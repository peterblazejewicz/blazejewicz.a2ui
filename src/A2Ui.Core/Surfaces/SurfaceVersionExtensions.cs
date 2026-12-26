namespace Blazejewicz.A2Ui.Core.Surfaces;

/// <summary>
/// Helper extensions for inspecting a surface's protocol version across v0.9, v0.9.1, and v1.0.
/// </summary>
public static class SurfaceVersionExtensions
{
    /// <summary>
    /// Resolves the typed protocol version of the surface using <see cref="Surface.ProtocolVersion"/>,
    /// theme presence, and <see cref="Surface.CatalogId"/> heuristics.
    /// </summary>
    public static A2UiProtocolVersion GetVersion(this Surface surface)
    {
        if (
            !string.IsNullOrEmpty(surface.ProtocolVersion)
            && A2UiProtocolVersionExtensions.TryParse(surface.ProtocolVersion, out A2UiProtocolVersion parsed)
        )
        {
            return parsed;
        }

        if (surface.Theme is not null)
        {
            return A2UiProtocolVersion.V091;
        }

        if (surface.CatalogId is not null)
        {
            if (
                surface.CatalogId.Contains("v0_9", StringComparison.Ordinal)
                || surface.CatalogId.Contains("0.9", StringComparison.Ordinal)
                || surface.CatalogId.Contains("minimal", StringComparison.Ordinal)
            )
            {
                return A2UiProtocolVersion.V091;
            }

            if (
                surface.CatalogId.Contains("v1_0", StringComparison.Ordinal)
                || surface.CatalogId.Contains("1.0", StringComparison.Ordinal)
            )
            {
                return A2UiProtocolVersion.V10;
            }
        }

        return A2UiProtocolVersion.V091;
    }

    /// <summary>
    /// Gets the canonical wire protocol version string of the surface (<c>"v0.9"</c>, <c>"v0.9.1"</c>, or <c>"1.0"</c>).
    /// </summary>
    public static string GetProtocolVersion(this Surface surface) => surface.GetVersion().ToWireString();
}
