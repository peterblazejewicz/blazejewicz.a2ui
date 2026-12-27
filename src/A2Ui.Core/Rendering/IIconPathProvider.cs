using System.Diagnostics.CodeAnalysis;

namespace Blazejewicz.A2Ui.Core.Rendering;

/// <summary>
/// Resolves named icons to validated 24x24 SVG path data strings.
/// </summary>
public interface IIconPathProvider
{
    /// <summary>
    /// Attempts to resolve a named icon to an SVG path <c>d</c> attribute string.
    /// </summary>
    /// <param name="iconName">The icon name to look up.</param>
    /// <param name="svgPath">
    /// When this method returns <see langword="true"/>, the SVG path data string;
    /// otherwise, <see langword="null"/>.
    /// </param>
    /// <returns><see langword="true"/> if a matching path was found; otherwise, <see langword="false"/>.</returns>
    bool TryGetSvgPath(string iconName, [NotNullWhen(true)] out string? svgPath);
}
