using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Media;
using Blazejewicz.A2Ui.Core.Actions;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Functions;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Rendering;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.Core.Validation;
using Microsoft.Extensions.Logging;

namespace Blazejewicz.A2Ui.Avalonia.Catalog.Entries;

/// <summary>
/// Evaluates <see cref="CheckRule"/> conditions and wraps a control with
/// inline validation error messages when any check fails.
/// </summary>
internal static class CheckHelper
{
    /// <summary>
    /// Evaluate checks and wrap the control with error messages if any fail.
    /// Returns the original control if no checks exist or all pass.
    /// Always wraps in a StackPanel when checks are defined (even if all pass)
    /// so that <see cref="UpdateChecks"/> can add/remove errors in place.
    /// </summary>
    public static Control ApplyChecks(Control control, A2UiComponent c, IRenderContext ctx)
    {
        if (c.Checks is not { Length: > 0 })
        {
            return control;
        }

        var panel = new StackPanel { Classes = { "ValidationField" } };
        panel.Children.Add(control);
        AddErrorTextBlocks(panel, c, ctx);
        return panel;
    }

    /// <summary>
    /// Re-evaluate checks and update error TextBlocks in an existing wrapper panel.
    /// Removes old error messages and adds current ones, preserving the first child
    /// (the actual input control) and its focus state.
    /// </summary>
    public static void UpdateChecks(StackPanel wrapper, A2UiComponent c, IRenderContext ctx)
    {
        // Remove old error TextBlocks (everything after the first child)
        while (wrapper.Children.Count > 1)
        {
            wrapper.Children.RemoveAt(wrapper.Children.Count - 1);
        }

        AddErrorTextBlocks(wrapper, c, ctx);
    }

    /// <summary>
    /// Try to find the inner input control inside a CheckHelper wrapper panel.
    /// Returns null if <paramref name="existing"/> is not a check wrapper.
    /// </summary>
    public static T? FindInner<T>(Control existing)
        where T : Control
    {
        if (existing is T direct)
        {
            return direct;
        }

        if (existing is StackPanel panel && panel.Children.Count > 0 && panel.Children[0] is T inner)
        {
            return inner;
        }

        return null;
    }

    /// <summary>
    /// Tag-aware variant of <see cref="FindInner{T}(Control)"/>. Returns the inner
    /// control only when its <see cref="Control.Tag"/> equals <paramref name="tag"/>.
    /// Needed when the check wrapper and the inner container are both the same type
    /// (e.g. DateTimeInput's composite picker wraps a tagged StackPanel inside an
    /// untagged wrapper StackPanel): without the tag filter, the direct-match
    /// shortcut would return the wrapper and the caller would miss the inner panel.
    /// </summary>
    public static T? FindInner<T>(Control existing, object tag)
        where T : Control
    {
        if (existing is T direct && Equals(direct.Tag, tag))
        {
            return direct;
        }

        if (
            existing is StackPanel panel
            && panel.Children.Count > 0
            && panel.Children[0] is T inner
            && Equals(inner.Tag, tag)
        )
        {
            return inner;
        }

        return null;
    }

    /// <summary>
    /// Displays the first failing check message for the component.
    /// </summary>
    private static void AddErrorTextBlocks(StackPanel panel, A2UiComponent c, IRenderContext ctx)
    {
        if (CheckEvaluator.FirstFailingCheck(c, AsEvaluationContext(ctx)) is not { } failure)
        {
            return;
        }

        string styleClass = failure.Severity.ToLowerInvariant() switch
        {
            "warning" => "ValidationWarning",
            "info" => "ValidationInfo",
            _ => "ValidationError",
        };

        panel.Children.Add(
            new Border
            {
                Classes = { styleClass },
                Child = new TextBlock
                {
                    Text = failure.Message ?? string.Empty,
                    TextWrapping = TextWrapping.Wrap,
                    Classes = { styleClass },
                },
            }
        );
    }

    /// <summary>
    /// Evaluate all checks on a component. Returns <c>true</c> when every check
    /// passes or has non-error severity ("warning", "info"), or when no checks are defined.
    /// Only "error" severity checks block validity.
    /// </summary>
    public static bool AllChecksPassing(A2UiComponent c, IRenderContext ctx) =>
        CheckEvaluator.AllChecksPassing(c, AsEvaluationContext(ctx));

    /// <summary>
    /// Return the message of the first failing check, or <c>null</c> if all pass.
    /// </summary>
    public static string? FirstFailingMessage(A2UiComponent c, IRenderContext ctx) =>
        CheckEvaluator.FirstFailingMessage(c, AsEvaluationContext(ctx));

    internal static IA2UiEvaluationContext AsEvaluationContext(IRenderContext ctx) =>
        ctx as IA2UiEvaluationContext ?? new RenderContextCheckAdapter(ctx);

    private sealed class RenderContextCheckAdapter(IRenderContext inner) : IA2UiEvaluationContext
    {
        private static readonly Surface s_fallbackSurface = new(string.Empty);

        public Surface Surface => inner is RenderContext rc ? rc.Surface : s_fallbackSurface;

        public int? CollectionIndex => inner.CollectionIndex;

        public ILogger? Logger => inner.Logger;

        public string? Resolve(DynamicValue? value) => inner.Resolve(value);

        public string? ResolveCheck(DynamicValue? value) =>
            inner is RenderContext rc ? rc.ResolveCheck(value) : inner.Resolve(value);

        public JsonElement? ResolveJsonElement(
            DynamicValue? value,
            FunctionCallerRole callerRole = FunctionCallerRole.RendererPropertyBinding
        ) => inner.ResolveJsonElement(value, callerRole);

        public void InvokeActionFunction(FunctionCallValue functionCall) =>
            inner.InvokeActionFunction(functionCall);

        public void FireUserAction(UserActionEventArgs action) =>
            inner.FireUserAction(action.ActionName, action.Context, action.ComponentId, action.UserMessage);

        public void UpdateDataModel(string path, JsonElement? value) => inner.UpdateDataModel(path, value);

        public void ReportRendererError(RendererError error) => inner.ReportRendererError(error);

        public IA2UiEvaluationContext WithIndex(int index) => new RenderContextCheckAdapter(inner.WithIndex(index));
    }
}
