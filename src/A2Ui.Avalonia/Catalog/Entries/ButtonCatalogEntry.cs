using Avalonia.Controls;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Rendering;
using Blazejewicz.A2Ui.Core.Surfaces;

namespace Blazejewicz.A2Ui.Avalonia.Catalog.Entries;

/// <summary>A2UI "Button" → Avalonia Button with variant styling and action handling.</summary>
public sealed class ButtonCatalogEntry : ICatalogEntry
{
    private sealed class ButtonActionState(ButtonComponent component, IRenderContext context)
    {
        public ButtonComponent Component { get; set; } = component;
        public IRenderContext Context { get; set; } = context;
    }

    /// <inheritdoc />
    public string ComponentType => "Button";

    /// <inheritdoc />
    public Control Create(A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        var typed = (ButtonComponent)component;
        Control? childControl = component.Child is not null ? context.RenderChild(component.Child) : null;
        if (childControl is not null)
        {
            RenderContext.DetachFromParent(childControl);
        }

        var btn = new Button
        {
            Content = childControl is not null
                ? childControl
                : (object?)(context.Resolve(component.Text) ?? context.Resolve(component.Label) ?? string.Empty),
            Tag = new ButtonActionState(typed, context),
        };

        ApplyVariant(btn, typed.Variant);

        // Evaluate check conditions — disable button and render failing check callout below it.
        if (component.Checks is { Length: > 0 })
        {
            bool allPass = CheckHelper.AllChecksPassing(component, context);
            btn.IsEnabled = allPass;
            if (!allPass)
            {
                string? failedMessage = CheckHelper.FirstFailingMessage(component, context);
                if (failedMessage is not null)
                {
                    ToolTip.SetTip(btn, failedMessage);
                }
            }
        }

        btn.Click += (_, _) =>
        {
            if (btn.Tag is not ButtonActionState { Component.Action: { } action } s)
            {
                return;
            }

            ActionDispatcher.Dispatch(s.Component, action, CheckHelper.AsEvaluationContext(s.Context));
        };

        return CheckHelper.ApplyChecks(btn, component, context);
    }

    /// <inheritdoc />
    public bool Update(Control existing, A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        if (existing is not StackPanel && component.Checks is { Length: > 0 })
        {
            return false;
        }

        var typed = (ButtonComponent)component;
        Button? btn = CheckHelper.FindInner<Button>(existing);
        if (btn is null)
        {
            return false;
        }

        if (btn.Tag is ButtonActionState state)
        {
            state.Component = typed;
            state.Context = context;
        }
        else
        {
            btn.Tag = new ButtonActionState(typed, context);
        }

        if (component.Child is not null)
        {
            Control? childControl = context.RenderChild(component.Child);
            if (!ReferenceEquals(btn.Content, childControl))
            {
                if (childControl is not null)
                {
                    RenderContext.DetachFromParent(childControl);
                }

                btn.Content = childControl;
            }
        }
        else
        {
            if (btn.Content is Control prevControl)
            {
                RenderContext.DetachFromParent(prevControl);
            }

            btn.Content = (object?)(context.Resolve(component.Text) ?? context.Resolve(component.Label) ?? string.Empty);
        }

        ApplyVariant(btn, typed.Variant);

        if (component.Checks is { Length: > 0 })
        {
            bool allPass = CheckHelper.AllChecksPassing(component, context);
            btn.IsEnabled = allPass;
            string? failedMessage = allPass ? null : CheckHelper.FirstFailingMessage(component, context);
            ToolTip.SetTip(btn, failedMessage);
        }
        else
        {
            btn.IsEnabled = true;
            ToolTip.SetTip(btn, null);
        }

        if (existing is StackPanel wrapper)
        {
            CheckHelper.UpdateChecks(wrapper, component, context, btn);
        }

        return true;
    }

    private static void ApplyVariant(Button btn, string? variant)
    {
        btn.Classes.Clear();
        if (string.IsNullOrEmpty(variant) || variant is "default")
        {
            return;
        }

        if (variant is "primary")
        {
            btn.Classes.Add("accent");
            return;
        }

        if (IsSafeVariantIdentifier(variant))
        {
            btn.Classes.Add(variant);
        }
    }

    private static bool IsSafeVariantIdentifier(string value)
    {
        if (value.Length == 0 || !char.IsAsciiLetter(value[0]))
        {
            return false;
        }

        for (int i = 1; i < value.Length; i++)
        {
            char ch = value[i];
            if (!char.IsAsciiLetterOrDigit(ch) && ch is not ('-' or '_'))
            {
                return false;
            }
        }

        return true;
    }
}
