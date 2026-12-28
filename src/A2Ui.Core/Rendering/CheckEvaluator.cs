using System.Text.Json;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Validation;
using Microsoft.Extensions.Logging;

namespace Blazejewicz.A2Ui.Core.Rendering;

/// <summary>Result of evaluating a single <see cref="CheckRule"/> condition.</summary>
/// <param name="IsValid"><see langword="true"/> when the check passed; otherwise, <see langword="false"/>.</param>
/// <param name="Message">Optional validation message associated with the check result.</param>
/// <param name="Severity">Severity level (for example, <c>"error"</c>, <c>"warning"</c>, or <c>"info"</c>).</param>
/// <param name="Code">Optional machine-readable validation code reported by a <c>ValidationResult</c> object.</param>
public readonly record struct CheckEvaluationResult(bool IsValid, string? Message, string Severity, string? Code = null)
{
    /// <summary>Initializes a <see cref="CheckEvaluationResult"/> without a machine-readable code.</summary>
    public CheckEvaluationResult(bool isValid, string? message, string severity)
        : this(isValid, message, severity, null) { }
}

/// <summary>
/// Evaluates <see cref="CheckRule"/> validation conditions on an <see cref="A2UiComponent"/>
/// using an <see cref="IA2UiEvaluationContext"/>.
/// </summary>
public static partial class CheckEvaluator
{
    /// <summary>
    /// Evaluates all checks on <paramref name="component"/>. Returns <see langword="true"/> when no checks
    /// are defined, or when every check passes or fails with a non-<c>"error"</c> severity
    /// (such as <c>"warning"</c> or <c>"info"</c>). Only <c>"error"</c> severity checks block validity.
    /// </summary>
    /// <param name="component">The component whose checks to evaluate.</param>
    /// <param name="context">The evaluation context used to resolve check conditions.</param>
    /// <returns><see langword="true"/> if no <c>"error"</c>-severity check failed; otherwise, <see langword="false"/>.</returns>
    public static bool AllChecksPassing(A2UiComponent component, IA2UiEvaluationContext context)
    {
        if (component.Checks is not { Length: > 0 })
        {
            return true;
        }

        foreach (CheckRule check in component.Checks)
        {
            CheckEvaluationResult result = EvaluateSingle(check, context);
            if (!result.IsValid && string.Equals(result.Severity, "error", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Returns the result of the first failing check on <paramref name="component"/> (regardless of severity),
    /// or <see langword="null"/> if no checks are defined or all checks pass.
    /// Short-circuits on the first failure without evaluating subsequent checks.
    /// </summary>
    /// <param name="component">The component whose checks to evaluate.</param>
    /// <param name="context">The evaluation context used to resolve check conditions.</param>
    /// <returns>The first failing <see cref="CheckEvaluationResult"/>, or <see langword="null"/> if all pass.</returns>
    public static CheckEvaluationResult? FirstFailingCheck(A2UiComponent component, IA2UiEvaluationContext context)
    {
        if (component.Checks is not { Length: > 0 })
        {
            return null;
        }

        foreach (CheckRule check in component.Checks)
        {
            CheckEvaluationResult result = EvaluateSingle(check, context);
            if (!result.IsValid)
            {
                return result;
            }
        }

        return null;
    }

    /// <summary>
    /// Returns the message of the first failing check on <paramref name="component"/>,
    /// or <see langword="null"/> if all checks pass or the failing check has no message.
    /// </summary>
    /// <param name="component">The component whose checks to evaluate.</param>
    /// <param name="context">The evaluation context used to resolve check conditions.</param>
    /// <returns>The first failing check's message, or <see langword="null"/>.</returns>
    public static string? FirstFailingMessage(A2UiComponent component, IA2UiEvaluationContext context) =>
        FirstFailingCheck(component, context)?.Message;

    /// <summary>
    /// Evaluates every check on <paramref name="component"/> and returns all results in declaration order.
    /// </summary>
    /// <param name="component">The component whose checks to evaluate.</param>
    /// <param name="context">The evaluation context used to resolve check conditions.</param>
    /// <returns>A read-only list containing one <see cref="CheckEvaluationResult"/> per check rule.</returns>
    public static IReadOnlyList<CheckEvaluationResult> EvaluateAll(
        A2UiComponent component,
        IA2UiEvaluationContext context
    )
    {
        if (component.Checks is not { Length: > 0 })
        {
            return [];
        }

        CheckEvaluationResult[] results = new CheckEvaluationResult[component.Checks.Length];
        for (int i = 0; i < component.Checks.Length; i++)
        {
            results[i] = EvaluateSingle(component.Checks[i], context);
        }

        return results;
    }

    private static CheckEvaluationResult EvaluateSingle(CheckRule check, IA2UiEvaluationContext context)
    {
        string? raw = EvaluateCondition(check, context);
        return ParseCheckResult(raw, check);
    }

    private static CheckEvaluationResult ParseCheckResult(string? raw, CheckRule check)
    {
        if (string.Equals(raw, "true", StringComparison.OrdinalIgnoreCase))
        {
            return new(true, null, "error");
        }

        if (raw is { Length: > 2 } && raw[0] == '{' && raw[^1] == '}')
        {
            try
            {
                using JsonDocument doc = JsonDocument.Parse(raw);
                JsonElement root = doc.RootElement;
                if (
                    root.TryGetProperty("valid", out JsonElement validEl)
                    && validEl.ValueKind is JsonValueKind.True or JsonValueKind.False
                )
                {
                    bool valid = validEl.GetBoolean();
                    string? resultMsg = root.TryGetProperty("message", out JsonElement mEl) ? mEl.GetString() : null;
                    (string? primary, string? fallback) = check.Condition.IsPath
                        ? (resultMsg, check.Message)
                        : (check.Message, resultMsg);
                    string? msg = string.IsNullOrEmpty(primary) ? fallback : primary;

                    string sev = root.TryGetProperty("severity", out JsonElement sEl)
                        ? sEl.GetString() ?? "error"
                        : "error";
                    string? code = root.TryGetProperty("code", out JsonElement cEl) && cEl.ValueKind == JsonValueKind.String
                        ? cEl.GetString()
                        : null;
                    return new(valid, msg, sev, code);
                }
            }
            catch (Exception ex) when (ex is JsonException or InvalidOperationException)
            {
                // Fall back to default failure handling if not valid JSON or unexpected property types.
            }
        }

        return new(false, check.Message, "error");
    }

    /// <summary>
    /// Safely evaluates a check condition, catching any resolution exceptions.
    /// Returns <see langword="null"/> (treated as failed) when evaluation throws.
    /// </summary>
    private static string? EvaluateCondition(CheckRule check, IA2UiEvaluationContext context)
    {
        try
        {
            return context.ResolveCheck(check.Condition);
        }
        catch (Exception ex)
        {
            if (context.Logger is not null)
            {
                ConditionFailed(context.Logger, ex);
            }

            return null;
        }
    }

    [LoggerMessage(EventId = 1, Level = LogLevel.Warning, Message = "Failed to evaluate check condition")]
    private static partial void ConditionFailed(ILogger logger, Exception exception);
}
