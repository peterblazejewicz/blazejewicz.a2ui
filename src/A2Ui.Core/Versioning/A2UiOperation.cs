using System.Text.Json;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Messages;

namespace Blazejewicz.A2Ui.Core.Versioning;

/// <summary>
/// Closed discriminated union of protocol-version-neutral operations dispatched into
/// <see cref="Surfaces.SurfaceManager"/>.
/// </summary>
public abstract record A2UiOperation
{
    private A2UiOperation() { }

    /// <summary>Canonical operation type name (e.g. <c>"createSurface"</c>).</summary>
    public abstract string OperationType { get; }

    /// <summary>Target surface identifier, or <see langword="null"/> if surface-independent.</summary>
    public abstract string? TargetSurfaceId { get; }

    /// <summary>Protocol version of the wire message that produced this operation.</summary>
    public A2UiProtocolVersion Version { get; init; } = A2UiProtocolVersion.V10;

    /// <summary>Operation representing a surface creation request.</summary>
    public sealed record CreateSurface : A2UiOperation
    {
        /// <inheritdoc />
        public override string OperationType => "createSurface";

        /// <inheritdoc />
        public override string TargetSurfaceId => this.SurfaceId;

        /// <summary>Unique identifier of the surface.</summary>
        public required string SurfaceId { get; init; }

        /// <summary>Default catalog identifier for the surface.</summary>
        public string? CatalogId { get; init; }

        /// <summary>Initial inline components created with the surface.</summary>
        public IReadOnlyList<A2UiComponent>? Components { get; init; }

        /// <summary>Initial root data model snapshot.</summary>
        public JsonElement? DataModel { get; init; }

        /// <summary>Optional theme payload (v0.9 / v0.9.1 only).</summary>
        public JsonElement? Theme { get; init; }

        /// <summary>Whether the renderer should send back the data model.</summary>
        public bool SendDataModel { get; init; }

        /// <summary>Surface-level metadata.</summary>
        public ExtensionMetadata? Metadata { get; init; }

        /// <summary>Supported catalog identifiers for this surface.</summary>
        public IReadOnlyList<string>? SupportedCatalogIds { get; init; }

        /// <summary>Whether duplicate creation of an active surface ID must fail even in lenient mode (v1.0).</summary>
        public bool EnforceUniqueness { get; init; }
    }

    /// <summary>Operation representing a component tree update.</summary>
    public sealed record UpdateComponents : A2UiOperation
    {
        /// <inheritdoc />
        public override string OperationType => "updateComponents";

        /// <inheritdoc />
        public override string TargetSurfaceId => this.SurfaceId;

        /// <summary>Identifier of the surface to update.</summary>
        public required string SurfaceId { get; init; }

        /// <summary>Components to add or replace.</summary>
        public required IReadOnlyList<A2UiComponent> Components { get; init; }
    }

    /// <summary>Operation representing a data model update.</summary>
    public sealed record UpdateDataModel : A2UiOperation
    {
        /// <inheritdoc />
        public override string OperationType => "updateDataModel";

        /// <inheritdoc />
        public override string TargetSurfaceId => this.SurfaceId;

        /// <summary>Identifier of the surface to update.</summary>
        public required string SurfaceId { get; init; }

        /// <summary>RFC 6901 JSON Pointer path to update.</summary>
        public string? Path { get; init; }

        /// <summary>Value to set at the target path.</summary>
        public JsonElement? Value { get; init; }

        /// <summary>When <see langword="true"/>, <c>null</c> values delete the target path.</summary>
        public bool DeleteOnNull { get; init; }
    }

    /// <summary>Operation representing a surface deletion request.</summary>
    public sealed record DeleteSurface : A2UiOperation
    {
        /// <inheritdoc />
        public override string OperationType => "deleteSurface";

        /// <inheritdoc />
        public override string TargetSurfaceId => this.SurfaceId;

        /// <summary>Identifier of the surface to delete.</summary>
        public required string SurfaceId { get; init; }
    }

    /// <summary>Operation representing a renderer-executed function call request.</summary>
    public sealed record CallRendererFunction : A2UiOperation
    {
        /// <inheritdoc />
        public override string OperationType => "callRendererFunction";

        /// <inheritdoc />
        public override string? TargetSurfaceId => this.SurfaceId;

        /// <summary>Optional surface ID whose data model provides the evaluation context.</summary>
        public string? SurfaceId { get; init; }

        /// <summary>Unique identifier for this function call instance.</summary>
        public required string FunctionCallId { get; init; }

        /// <summary>Function call payload to execute.</summary>
        public required FunctionCallValue CallFunction { get; init; }
    }

    /// <summary>Operation representing an agent's response to a renderer function call.</summary>
    public sealed record AgentFunctionResponse : A2UiOperation
    {
        /// <inheritdoc />
        public override string OperationType => "agentFunctionResponse";

        /// <inheritdoc />
        public override string? TargetSurfaceId => null;

        /// <summary>Unique identifier matching the initiating function call.</summary>
        public required string FunctionCallId { get; init; }

        /// <summary>Return value of the function call.</summary>
        public JsonElement? Value { get; init; }

        /// <summary>Error details when the agent-side function failed.</summary>
        public FunctionError? Error { get; init; }
    }
}
