using System.Text.Json;

namespace Blazejewicz.A2Ui.TokenGen;

/// <summary>Identifies whether a canonical token file defines the base theme or a partial overlay.</summary>
public enum TokenDocumentRole
{
    /// <summary>Complete base theme token source (all semantic tokens required).</summary>
    Base,

    /// <summary>Partial overlay overriding a subset of base theme token paths.</summary>
    Overlay,
}

/// <summary>Closed set of supported W3C DTCG 2025.10 token types.</summary>
public enum TokenType
{
    /// <summary>sRGB hex color (<c>#rrggbb</c> or <c>#rrggbbaa</c>).</summary>
    Color,

    /// <summary>Length dimension (<c>px</c> or <c>rem</c>).</summary>
    Dimension,

    /// <summary>Ordered CSP-safe system font family stack.</summary>
    FontFamily,

    /// <summary>Numeric font weight (100..900, multiple of 100).</summary>
    FontWeight,

    /// <summary>Unitless finite numeric value.</summary>
    Number,
}

/// <summary>Parsed canonical design-token document before alias resolution.</summary>
/// <param name="Role">Whether the document is a base theme or an overlay.</param>
/// <param name="SourcePath">Repository-relative path to the JSON source file.</param>
/// <param name="Tokens">Token definitions in deterministic traversal order.</param>
public sealed record DesignTokenDocument(
    TokenDocumentRole Role,
    string SourcePath,
    IReadOnlyList<TokenDefinition> Tokens
);

/// <summary>Explicit light and dark mode token values from <c>$extensions["a2ui.modes"]</c>.</summary>
/// <param name="Light">Raw JSON literal or alias reference for light mode.</param>
/// <param name="Dark">Raw JSON literal or alias reference for dark mode.</param>
public sealed record ModeValues(JsonElement Light, JsonElement Dark);

/// <summary>Unresolved token definition extracted from a DTCG JSON document.</summary>
/// <param name="Path">Dot-separated canonical token path.</param>
/// <param name="Type">Declared or inherited DTCG token type.</param>
/// <param name="DefaultValue">Raw JSON value from <c>$value</c>.</param>
/// <param name="Modes">Optional light/dark mode values.</param>
/// <param name="Description">Optional human-readable description.</param>
public sealed record TokenDefinition(
    string Path,
    TokenType Type,
    JsonElement DefaultValue,
    ModeValues? Modes,
    string? Description
);

/// <summary>Base type for validated, concrete token values.</summary>
public abstract record ResolvedValue;

/// <summary>Validated sRGB color value.</summary>
/// <param name="Red">Red channel (0..255).</param>
/// <param name="Green">Green channel (0..255).</param>
/// <param name="Blue">Blue channel (0..255).</param>
/// <param name="Alpha">Alpha channel (0..255).</param>
public sealed record ColorValue(byte Red, byte Green, byte Blue, byte Alpha) : ResolvedValue;

/// <summary>Validated dimension value.</summary>
/// <param name="Value">Numeric magnitude.</param>
/// <param name="Unit">Unit string (<c>px</c> or <c>rem</c>).</param>
public sealed record DimensionValue(double Value, string Unit) : ResolvedValue;

/// <summary>Validated CSP-safe font family stack.</summary>
/// <param name="Families">Ordered list of font family names.</param>
public sealed record FontFamilyValue(IReadOnlyList<string> Families) : ResolvedValue
{
    /// <inheritdoc />
    public bool Equals(FontFamilyValue? other) =>
        other is not null && this.Families.SequenceEqual(other.Families, StringComparer.Ordinal);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        HashCode hash = new();
        foreach (string family in this.Families)
        {
            hash.Add(family, StringComparer.Ordinal);
        }

        return hash.ToHashCode();
    }
}

/// <summary>Validated font weight value.</summary>
/// <param name="Weight">Font weight multiple of 100 in 100..900.</param>
public sealed record FontWeightValue(int Weight) : ResolvedValue;

/// <summary>Validated unitless numeric value.</summary>
/// <param name="Value">Finite numeric value.</param>
public sealed record NumberValue(double Value) : ResolvedValue;

/// <summary>Resolved token ready for target CSS and Avalonia emitters.</summary>
/// <param name="Path">Canonical dot-separated DTCG path.</param>
/// <param name="Type">Token type.</param>
/// <param name="CssName">Target Blazor CSS custom property name.</param>
/// <param name="AvaloniaKey">Target Avalonia resource dictionary key.</param>
/// <param name="IsModeAware">Whether light and dark mode entries are emitted separately.</param>
/// <param name="LightValue">Concrete light-mode (or invariant) value.</param>
/// <param name="DarkValue">Concrete dark-mode value (equals <paramref name="LightValue"/> when invariant).</param>
public sealed record ResolvedToken(
    string Path,
    TokenType Type,
    string CssName,
    string AvaloniaKey,
    bool IsModeAware,
    ResolvedValue LightValue,
    ResolvedValue DarkValue
);

/// <summary>Deterministic output file produced in memory before verification or disk write.</summary>
/// <param name="RelativePath">Repository-relative output path using forward slashes.</param>
/// <param name="Content">UTF-8 (no BOM) encoded LF file bytes.</param>
public sealed record GeneratedArtifact(string RelativePath, byte[] Content);
