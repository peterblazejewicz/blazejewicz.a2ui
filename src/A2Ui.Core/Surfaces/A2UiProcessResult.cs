using Blazejewicz.A2Ui.Core.Messages;

namespace Blazejewicz.A2Ui.Core.Surfaces;

/// <summary>
/// Result of attempting to process an A2UI message without throwing protocol exceptions.
/// </summary>
public sealed record A2UiProcessResult
{
    /// <summary>Shared successful result instance containing no diagnostics.</summary>
    public static A2UiProcessResult Ok { get; } = new() { Diagnostics = [] };

    /// <summary>Diagnostics produced while parsing or processing the message.</summary>
    public required IReadOnlyList<A2UiDiagnostic> Diagnostics { get; init; }

    /// <summary>Returns <see langword="true"/> when processing produced no diagnostics.</summary>
    public bool Succeeded => this.Diagnostics.Count == 0;

    /// <summary>Creates a failed result containing a single diagnostic.</summary>
    /// <param name="diagnostic">The diagnostic describing the failure.</param>
    /// <returns>A failed <see cref="A2UiProcessResult"/>.</returns>
    public static A2UiProcessResult Fail(A2UiDiagnostic diagnostic)
    {
        ArgumentNullException.ThrowIfNull(diagnostic);
        return new A2UiProcessResult { Diagnostics = [diagnostic] };
    }

    /// <summary>Creates a failed result containing one or more diagnostics.</summary>
    /// <param name="diagnostics">The diagnostics describing the failures.</param>
    /// <returns>A failed <see cref="A2UiProcessResult"/>.</returns>
    public static A2UiProcessResult Fail(IReadOnlyList<A2UiDiagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        return diagnostics.Count == 0 ? Ok : new A2UiProcessResult { Diagnostics = diagnostics };
    }

    /// <summary>
    /// Converts the first diagnostic into a wire-format <see cref="RendererToAgentMessage"/> error envelope,
    /// or returns <see langword="null"/> when <see cref="Succeeded"/> is <see langword="true"/>.
    /// </summary>
    /// <param name="versionOverride">Optional protocol version override for the wire envelope.</param>
    /// <returns>The wire error envelope, or <see langword="null"/> on success.</returns>
    public RendererToAgentMessage? ToWireError(A2UiProtocolVersion? versionOverride = null) =>
        this.Diagnostics.Count > 0 ? this.Diagnostics[0].ToWireError(versionOverride) : null;
}
