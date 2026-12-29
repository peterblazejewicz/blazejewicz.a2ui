using System.Text.Json;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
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
/// Evaluates <see cref="CheckRule"/> conditions and wraps a control with an optional
/// stacked label and inline validation callout messages when any check fails.
/// </summary>
internal static class CheckHelper
{
    internal const string LabelClass = "FieldLabel";
    internal const string ValidationCalloutTag = "__validationCallout";

    /// <summary>
    /// Evaluates checks and wraps the control with an optional leading stacked label
    /// and validation callout when checks are defined or a label is provided.
    /// </summary>
    public static Control ApplyChecks(
        Control control,
        A2UiComponent c,
        IRenderContext ctx,
        string? label = null,
        Control? headerControl = null
    )
    {
        bool hasChecks = c.Checks is { Length: > 0 };
        bool hasHeader = headerControl is not null || !string.IsNullOrEmpty(label);
        if (!hasChecks && !hasHeader)
        {
            return control;
        }

        var panel = new StackPanel { Classes = { "ValidationField" } };
        if (headerControl is not null)
        {
            panel.Children.Add(headerControl);
        }
        else if (!string.IsNullOrEmpty(label))
        {
            panel.Children.Add(CreateFieldLabel(label, control));
        }

        panel.Children.Add(control);
        if (hasChecks)
        {
            AddErrorTextBlocks(panel, control, c, ctx);
        }

        return panel;
    }

    /// <summary>
    /// Re-evaluates checks and updates validation callouts inside an existing wrapper panel,
    /// preserving any leading label/header and the interactive control (along with focus state).
    /// </summary>
    public static void UpdateChecks(
        StackPanel wrapper,
        A2UiComponent c,
        IRenderContext ctx,
        Control? targetControl = null
    )
    {
        for (int i = wrapper.Children.Count - 1; i >= 0; i--)
        {
            if (wrapper.Children[i] is Border { Tag: ValidationCalloutTag })
            {
                wrapper.Children.RemoveAt(i);
            }
        }

        Control? inputControl = targetControl ?? FindInteractiveChild(wrapper);
        if (inputControl is not null)
        {
            inputControl.Classes.Set("invalid", false);
        }

        if (c.Checks is { Length: > 0 })
        {
            AddErrorTextBlocks(wrapper, inputControl, c, ctx);
        }
    }

    /// <summary>Updates or creates the leading <see cref="TextBlock"/> field label in a wrapper.</summary>
    public static void UpdateFieldLabel(StackPanel wrapper, string? label)
    {
        TextBlock? existingLabel = wrapper.Children.OfType<TextBlock>().FirstOrDefault(tb => tb.Classes.Contains(LabelClass));
        if (string.IsNullOrEmpty(label))
        {
            if (existingLabel is not null)
            {
                wrapper.Children.Remove(existingLabel);
            }

            if (FindInteractiveChild(wrapper) is { } target)
            {
                target.ClearValue(AutomationProperties.LabeledByProperty);
            }

            return;
        }

        if (existingLabel is not null)
        {
            existingLabel.Text = label;
        }
        else
        {
            wrapper.Children.Insert(0, CreateFieldLabel(label, FindInteractiveChild(wrapper)));
        }
    }

    /// <summary>
    /// Creates a stacked field label that transfers keyboard focus to its associated input
    /// control on left-click and wires <see cref="AutomationProperties.LabeledByProperty"/>.
    /// </summary>
    internal static TextBlock CreateFieldLabel(string label, Control? targetContainer)
    {
        var labelBlock = new TextBlock { Text = label, Classes = { LabelClass } };
        if (targetContainer is null)
        {
            return labelBlock;
        }

        AutomationProperties.SetLabeledBy(targetContainer, labelBlock);
        labelBlock.PointerPressed += (_, args) =>
        {
            if (args.GetCurrentPoint(labelBlock).Properties.PointerUpdateKind != PointerUpdateKind.LeftButtonPressed)
            {
                return;
            }

            if (ResolveFocusTarget(targetContainer) is { } focusTarget)
            {
                // Use parameterless Focus() so CalendarDatePicker forwards focus to its inner TextBox.
                focusTarget.Focus();
                args.Handled = true;
            }
        };

        return labelBlock;
    }

    private static Control? ResolveFocusTarget(Control root)
    {
        if (!root.IsEffectivelyVisible || !root.IsEffectivelyEnabled)
        {
            return null;
        }

        if (root.Focusable)
        {
            return root;
        }

        if (root is Panel panel)
        {
            foreach (Control child in panel.Children)
            {
                if (ResolveFocusTarget(child) is { } match)
                {
                    return match;
                }
            }

            return null;
        }

        return root.GetVisualDescendants()
            .OfType<Control>()
            .FirstOrDefault(static c => c.IsEffectivelyVisible && c.IsEffectivelyEnabled && c.Focusable);
    }

    /// <summary>
    /// Try to find the inner input control inside a CheckHelper wrapper panel.
    /// Skips any leading field label or validation callout borders.
    /// </summary>
    public static T? FindInner<T>(Control existing)
        where T : Control
    {
        if (existing is T direct)
        {
            return direct;
        }

        if (existing is StackPanel panel)
        {
            foreach (Control child in panel.Children)
            {
                if (child is Border { Tag: ValidationCalloutTag })
                {
                    continue;
                }

                if (child is TextBlock tb && tb.Classes.Contains(LabelClass))
                {
                    continue;
                }

                if (child is T match)
                {
                    return match;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Tag-aware variant of <see cref="FindInner{T}(Control)"/>. Returns the inner
    /// control only when its <see cref="Control.Tag"/> equals <paramref name="tag"/>.
    /// </summary>
    public static T? FindInner<T>(Control existing, object tag)
        where T : Control
    {
        if (existing is T direct && Equals(direct.Tag, tag))
        {
            return direct;
        }

        if (existing is StackPanel panel)
        {
            foreach (Control child in panel.Children)
            {
                if (child is T inner && Equals(inner.Tag, tag))
                {
                    return inner;
                }
            }
        }

        return null;
    }

    private static Control? FindInteractiveChild(StackPanel wrapper)
    {
        foreach (Control child in wrapper.Children)
        {
            if (child is Border { Tag: ValidationCalloutTag })
            {
                continue;
            }

            if (child is TextBlock tb && tb.Classes.Contains(LabelClass))
            {
                continue;
            }

            if (child is Grid { Tag: SliderCatalogEntry.HeaderTag })
            {
                continue;
            }

            return child;
        }

        return null;
    }

    /// <summary>
    /// Displays the first failing check message for the component and marks the
    /// target control with the <c>invalid</c> class on error severity.
    /// </summary>
    private static void AddErrorTextBlocks(
        StackPanel panel,
        Control? targetControl,
        A2UiComponent c,
        IRenderContext ctx
    )
    {
        if (CheckEvaluator.FirstFailingCheck(c, AsEvaluationContext(ctx)) is not { } failure)
        {
            return;
        }

        string severity = failure.Severity.ToLowerInvariant();
        if (targetControl is not null && severity is "error")
        {
            targetControl.Classes.Set("invalid", true);
        }

        string styleClass = severity switch
        {
            "warning" => "ValidationWarning",
            "info" => "ValidationInfo",
            _ => "ValidationError",
        };

        panel.Children.Add(
            new Border
            {
                Tag = ValidationCalloutTag,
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
