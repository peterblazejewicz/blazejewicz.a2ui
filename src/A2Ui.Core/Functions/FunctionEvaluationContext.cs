using System.Globalization;

namespace Blazejewicz.A2Ui.Core.Functions;

/// <summary>
/// Identifies the caller role when evaluating an A2UI catalog function.
/// </summary>
public enum FunctionCallerRole
{
    /// <summary>Passive component property binding (e.g., Text.Text).</summary>
    RendererPropertyBinding,

    /// <summary>Validation check condition evaluation (<c>CheckRule.Condition</c>).</summary>
    RendererCheck,

    /// <summary>Active user-activated gesture (e.g., Button action).</summary>
    RendererAction,

    /// <summary>Remote agent invocation via <c>callRendererFunction</c>.</summary>
    AgentRpc,
}

/// <summary>
/// Contextual state and host services supplied during function evaluation.
/// </summary>
public sealed record FunctionEvaluationContext
{
    private readonly bool? _isUserActivated;

    /// <summary>Default evaluation context for passive property bindings.</summary>
    public static FunctionEvaluationContext Default { get; } = new();

    /// <summary>Role of the caller invoking the function.</summary>
    public FunctionCallerRole CallerRole { get; init; } = FunctionCallerRole.RendererPropertyBinding;

    /// <summary>Whether the invocation originated from an active user gesture.</summary>
    public bool IsUserActivated
    {
        get => this._isUserActivated ?? (this.CallerRole == FunctionCallerRole.RendererAction);
        init => this._isUserActivated = value;
    }

    /// <summary>Optional asynchronous URL launcher for <c>openUrl</c> invocations.</summary>
    public Rendering.IUrlLauncher? UrlLauncher { get; init; }

    /// <summary>Optional culture used for locale-sensitive formatting.</summary>
    public CultureInfo? Culture { get; init; }

    /// <summary>Optional 0-based collection template index.</summary>
    public int? CollectionIndex { get; init; }

    /// <summary>Optional protocol version (e.g. "1.0", "v0.9.1", "v0.9").</summary>
    public string? ProtocolVersion { get; init; }
}
