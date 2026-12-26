using System.Text.Json;
using Blazejewicz.A2Ui.Core.Messages;

namespace Blazejewicz.A2Ui.Core.Rpc;

/// <summary>
/// Context passed to asynchronous catalog function implementations invoked through <see cref="RpcHandler"/>.
/// </summary>
/// <param name="Args">Pre-resolved string representations of the call arguments keyed by parameter name.</param>
/// <param name="RawArgs">Original JSON argument elements keyed by parameter name, when provided by the caller.</param>
/// <param name="SurfaceId">Surface identifier associated with the call, or <see langword="null"/> if omitted.</param>
/// <param name="UserActivationPresent">Whether a user activation gesture context is present for this invocation.</param>
public sealed record FunctionInvocationContext(
    IReadOnlyDictionary<string, string?> Args,
    IReadOnlyDictionary<string, JsonElement>? RawArgs = null,
    string? SurfaceId = null,
    bool UserActivationPresent = false
);

/// <summary>
/// Metadata and optional execution logic for a catalog function definition.
/// Maps to specification/v1_0/json/catalog_definition.json#/$defs/FunctionDefinition.
/// </summary>
public sealed class FunctionDefinition
{
    /// <summary>Function name conforming to UAX 31 identifier rules.</summary>
    public required string Name { get; init; }

    /// <summary>Catalog identifier declaring this function.</summary>
    public string? CatalogId { get; init; }

    /// <summary>Expected return type (e.g. "string", "number", "boolean", "array", "object", "validationResult", "any", "void").</summary>
    public string? ReturnType { get; init; }

    /// <summary>Allowed execution callers for this function.</summary>
    public AllowedCallers AllowedCallers { get; init; } = AllowedCallers.RendererOnly;

    /// <summary>
    /// Whether user activation/interaction is required to trigger this function (e.g., openUrl).
    /// If true, <see cref="AllowedCallers"/> must be <see cref="AllowedCallers.RendererOnly"/>.
    /// </summary>
    public bool RequiresUserActivation { get; init; }

    /// <summary>
    /// Optional local implementation delegate executing pre-resolved string arguments.
    /// </summary>
    public Func<IReadOnlyDictionary<string, string?>, string?>? Implementation { get; init; }

    /// <summary>
    /// Optional asynchronous local implementation delegate executing with resolved invocation context and cancellation support.
    /// </summary>
    public Func<FunctionInvocationContext, CancellationToken, ValueTask<JsonElement?>>? AsyncImplementation { get; init; }

    /// <summary>Validates function definition constraints.</summary>
    /// <exception cref="A2UiMessageValidationException">Thrown when constraints are violated.</exception>
    public void Validate()
    {
        if (this.RequiresUserActivation && this.AllowedCallers != AllowedCallers.RendererOnly)
        {
            throw new A2UiMessageValidationException(
                $"Function '{this.Name}': RequiresUserActivation can only be true when AllowedCallers is RendererOnly."
            );
        }
    }
}
