namespace Blazejewicz.A2Ui.Core;

/// <summary>
/// Supported A2UI protocol versions.
/// </summary>
public enum A2UiProtocolVersion
{
    /// <summary>A2UI protocol version 0.9 (<c>"v0.9"</c>).</summary>
    V09,

    /// <summary>A2UI protocol version 0.9.1 (<c>"v0.9.1"</c>).</summary>
    V091,

    /// <summary>A2UI protocol version 1.0 (<c>"1.0"</c>).</summary>
    V10,
}

/// <summary>
/// Parsing and conversion helpers for <see cref="A2UiProtocolVersion"/>.
/// </summary>
public static class A2UiProtocolVersionExtensions
{
    /// <summary>
    /// Converts the protocol version to its canonical wire string (<c>"v0.9"</c>, <c>"v0.9.1"</c>, or <c>"1.0"</c>).
    /// </summary>
    public static string ToWireString(this A2UiProtocolVersion version)
    {
        return version switch
        {
            A2UiProtocolVersion.V09 => A2UiProtocol.Version09,
            A2UiProtocolVersion.V091 => A2UiProtocol.Version091,
            A2UiProtocolVersion.V10 => A2UiProtocol.Version10,
            _ => throw new ArgumentOutOfRangeException(nameof(version), version, "Unsupported A2UI protocol version."),
        };
    }

    /// <summary>
    /// Returns <see langword="true"/> when the version belongs to the v0.9 family (<see cref="A2UiProtocolVersion.V09"/> or <see cref="A2UiProtocolVersion.V091"/>).
    /// </summary>
    public static bool IsV09Family(this A2UiProtocolVersion version) =>
        version is A2UiProtocolVersion.V09 or A2UiProtocolVersion.V091;

    /// <summary>
    /// Attempts to parse a protocol version string or recognized alias into an <see cref="A2UiProtocolVersion"/>.
    /// </summary>
    /// <remarks>
    /// Accepts <c>"v0.9"</c>/<c>"0.9"</c>, <c>"v0.9.1"</c>/<c>"0.9.1"</c>, and <c>"1.0"</c>/<c>"v1.0"</c> using ordinal comparison.
    /// For strict wire validation, use <see cref="A2UiProtocol.IsSupportedV09Version"/> or <see cref="A2UiProtocol.IsSupportedVersion"/>.
    /// </remarks>
    public static bool TryParse(string? value, out A2UiProtocolVersion version)
    {
        switch (value)
        {
            case A2UiProtocol.Version09:
            case "0.9":
                version = A2UiProtocolVersion.V09;
                return true;
            case A2UiProtocol.Version091:
            case "0.9.1":
                version = A2UiProtocolVersion.V091;
                return true;
            case A2UiProtocol.Version10:
            case "v1.0":
                version = A2UiProtocolVersion.V10;
                return true;
            default:
                version = default;
                return false;
        }
    }

    /// <summary>
    /// Parses a protocol version string or recognized alias into an <see cref="A2UiProtocolVersion"/>.
    /// </summary>
    public static A2UiProtocolVersion Parse(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        if (TryParse(value, out A2UiProtocolVersion version))
        {
            return version;
        }

        throw new ArgumentException($"Unsupported A2UI protocol version '{value}'.", nameof(value));
    }
}
