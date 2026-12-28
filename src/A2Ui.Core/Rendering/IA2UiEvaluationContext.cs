using System.Text.Json;
using Blazejewicz.A2Ui.Core.Actions;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Functions;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Surfaces;
using Microsoft.Extensions.Logging;

namespace Blazejewicz.A2Ui.Core.Rendering;

/// <summary>
/// Renderer-agnostic evaluation context supplying surface state, dynamic value resolution,
/// action dispatch, data-model mutation, and error reporting hooks to shared rendering helpers.
/// </summary>
public interface IA2UiEvaluationContext
{
    /// <summary>Gets the active surface being evaluated or rendered.</summary>
    Surface Surface { get; }

    /// <summary>Gets the optional zero-based collection index when evaluating inside a template scope.</summary>
    int? CollectionIndex => null;

    /// <summary>Gets the optional logger for diagnostic warnings during evaluation.</summary>
    ILogger? Logger => null;

    /// <summary>Resolves a <see cref="DynamicValue"/> to its string representation.</summary>
    /// <param name="value">The dynamic value to resolve.</param>
    /// <returns>The resolved string value, or <see langword="null"/> if unset or unresolved.</returns>
    string? Resolve(DynamicValue? value);

    /// <summary>
    /// Resolves a check condition <see cref="DynamicValue"/> under the
    /// <see cref="FunctionCallerRole.RendererCheck"/> role when supported by the host.
    /// Defaults to calling <see cref="Resolve(DynamicValue?)"/>.
    /// </summary>
    /// <param name="value">The check condition dynamic value.</param>
    /// <returns>The resolved string value, or <see langword="null"/> if unset or unresolved.</returns>
    string? ResolveCheck(DynamicValue? value) => this.Resolve(value);

    /// <summary>Resolves a <see cref="DynamicValue"/> to its native <see cref="JsonElement"/> representation.</summary>
    /// <param name="value">The dynamic value to resolve.</param>
    /// <param name="callerRole">The caller role under which any nested functions are evaluated.</param>
    /// <returns>The resolved JSON element, or <see langword="null"/> if unset or unresolved.</returns>
    JsonElement? ResolveJsonElement(
        DynamicValue? value,
        FunctionCallerRole callerRole = FunctionCallerRole.RendererPropertyBinding
    );

    /// <summary>Invokes a client-side function call triggered by a component action.</summary>
    /// <param name="functionCall">The function call descriptor to execute.</param>
    void InvokeActionFunction(FunctionCallValue functionCall);

    /// <summary>Invokes a client-side function call triggered by a component action with explicit user-activation state.</summary>
    /// <param name="functionCall">The function call descriptor to execute.</param>
    /// <param name="userActivation">
    /// <see langword="true"/> when triggered by a user gesture; <see langword="false"/> when invoked programmatically.
    /// </param>
    void InvokeActionFunction(FunctionCallValue functionCall, bool userActivation) =>
        this.InvokeActionFunction(functionCall);

    /// <summary>Emits a validated user action event to the host or agent bridge.</summary>
    /// <param name="action">The resolved user action event arguments.</param>
    void FireUserAction(UserActionEventArgs action);

    /// <summary>Updates the surface data model at the specified RFC 6901 JSON Pointer path.</summary>
    /// <param name="path">The target JSON Pointer path.</param>
    /// <param name="value">The new value, or <see langword="null"/> to delete the path.</param>
    void UpdateDataModel(string path, JsonElement? value);

    /// <summary>
    /// Updates the surface data model at the specified RFC 6901 JSON Pointer path, attributing the mutation
    /// to <paramref name="componentId"/> when available.
    /// </summary>
    /// <param name="path">The target JSON Pointer path.</param>
    /// <param name="value">The new value, or <see langword="null"/> to delete the path.</param>
    /// <param name="componentId">Optional identifier of the component that originated the update.</param>
    void UpdateDataModel(string path, JsonElement? value, string? componentId) =>
        this.UpdateDataModel(path, value);

    /// <summary>Reports a renderer-side error to the host or agent.</summary>
    /// <param name="error">The error payload to report.</param>
    void ReportRendererError(RendererError error);

    /// <summary>
    /// Returns an evaluation context scoped to the specified zero-based collection index.
    /// Defaults to returning <see langword="this"/> when the host does not track collection scope.
    /// </summary>
    /// <param name="index">The zero-based collection item index.</param>
    /// <returns>A context scoped to <paramref name="index"/>.</returns>
    IA2UiEvaluationContext WithIndex(int index) => this;
}
