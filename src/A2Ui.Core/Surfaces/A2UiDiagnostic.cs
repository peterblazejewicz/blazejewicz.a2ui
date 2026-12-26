using Blazejewicz.A2Ui.Core.Messages;

namespace Blazejewicz.A2Ui.Core.Surfaces;

/// <summary>
/// Version-neutral diagnostic emitted when parsing or processing an A2UI message fails.
/// </summary>
public sealed record A2UiDiagnostic
{
    /// <summary>Machine-readable error code (see <see cref="A2UiErrorCodes"/>).</summary>
    public required string Code { get; init; }

    /// <summary>Human-readable description of the diagnostic.</summary>
    public required string Message { get; init; }

    /// <summary>Protocol version associated with the message that produced this diagnostic.</summary>
    public A2UiProtocolVersion Version { get; init; } = A2UiProtocolVersion.V10;

    /// <summary>
    /// Surface identifier associated with the error, or <see cref="string.Empty"/> for envelope-level errors.
    /// Mutually exclusive with <see cref="FunctionCallId"/> on the wire.
    /// </summary>
    public string? SurfaceId { get; init; }

    /// <summary>
    /// Function call identifier associated with the error.
    /// Mutually exclusive with <see cref="SurfaceId"/> on the wire.
    /// </summary>
    public string? FunctionCallId { get; init; }

    /// <summary>Optional RFC 6901 JSON Pointer path to the offending field.</summary>
    public string? Path { get; init; }

    /// <summary>Optional underlying exception that caused this diagnostic.</summary>
    public Exception? Cause { get; init; }

    /// <summary>
    /// Converts this diagnostic into a wire-format <see cref="RendererToAgentMessage"/> error envelope.
    /// </summary>
    /// <param name="versionOverride">Optional protocol version override for the wire envelope.</param>
    /// <returns>A validated-shape <see cref="RendererToAgentMessage"/> containing the error payload.</returns>
    public RendererToAgentMessage ToWireError(A2UiProtocolVersion? versionOverride = null)
    {
        string? surfaceId = !string.IsNullOrEmpty(this.FunctionCallId)
            ? null
            : this.SurfaceId;

        return new RendererToAgentMessage
        {
            Version = (versionOverride ?? this.Version).ToWireString(),
            Error = new RendererError
            {
                Code = this.Code,
                Message = this.Message,
                SurfaceId = surfaceId,
                FunctionCallId = !string.IsNullOrEmpty(this.FunctionCallId) ? this.FunctionCallId : null,
                Path = this.Path,
            },
        };
    }
}
