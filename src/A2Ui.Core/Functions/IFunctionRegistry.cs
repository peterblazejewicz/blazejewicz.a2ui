using System.Text.Json;

namespace Blazejewicz.A2Ui.Core.Functions;

/// <summary>
/// Evaluates named functions from A2UI catalog definitions.
/// Used by renderers, data-context resolvers, and <c>RpcHandler</c> to resolve <c>FunctionCall</c> values.
/// </summary>
public interface IFunctionRegistry
{
    /// <summary>
    /// Evaluate a function by name with pre-resolved string arguments.
    /// Returns null if the function is unknown or evaluation fails.
    /// </summary>
    string? Evaluate(string functionName, IReadOnlyDictionary<string, string?> resolvedArgs);

    /// <summary>
    /// Evaluate a function by name with pre-resolved string arguments and an optional evaluation context.
    /// </summary>
    string? Evaluate(
        string functionName,
        IReadOnlyDictionary<string, string?> resolvedArgs,
        FunctionEvaluationContext? context
    ) => this.Evaluate(functionName, resolvedArgs);

    /// <summary>
    /// Attempts to evaluate a function by name with pre-resolved JSON arguments and an optional evaluation context,
    /// distinguishing unknown functions or handled evaluation failures from a legitimate <see langword="null"/> return value.
    /// </summary>
    /// <param name="functionName">The registered function name to invoke.</param>
    /// <param name="resolvedArgs">Pre-resolved JSON arguments keyed by parameter name.</param>
    /// <param name="context">Optional evaluation context specifying caller role, culture, and host services.</param>
    /// <param name="result">
    /// When this method returns <see langword="true"/>, the serialized JSON return value, or
    /// <see langword="null"/> when the function legitimately returned <see langword="null"/> (for example, void functions such as <c>openUrl</c>).
    /// When this method returns <see langword="false"/>, always <see langword="null"/>.
    /// </param>
    /// <returns>
    /// <see langword="true"/> if the function was registered and completed evaluation without a handled error;
    /// <see langword="false"/> if the function is unknown or evaluation failed with a handled error.
    /// </returns>
    bool TryEvaluate(
        string functionName,
        IReadOnlyDictionary<string, JsonElement> resolvedArgs,
        FunctionEvaluationContext? context,
        out JsonElement? result
    )
    {
        ArgumentNullException.ThrowIfNull(functionName);
        ArgumentNullException.ThrowIfNull(resolvedArgs);

        if (!this.IsRegistered(functionName))
        {
            result = null;
            return false;
        }

        var stringArgs = new Dictionary<string, string?>(resolvedArgs.Count, StringComparer.Ordinal);
        foreach (var (key, value) in resolvedArgs)
        {
            stringArgs[key] = value.ValueKind switch
            {
                JsonValueKind.Null or JsonValueKind.Undefined => null,
                JsonValueKind.String => value.GetString(),
                JsonValueKind.True => "true",
                JsonValueKind.False => "false",
                _ => value.GetRawText(),
            };
        }

        string? raw = this.Evaluate(functionName, stringArgs, context);
        if (raw is null)
        {
            result = null;
            return true;
        }

        result = JsonSerializer.SerializeToElement(raw, A2UiJsonSerializerContext.Default.String);
        return true;
    }

    /// <summary>
    /// Checks whether a function with the specified name is registered in this registry.
    /// </summary>
    bool IsRegistered(string functionName) => false;
}
