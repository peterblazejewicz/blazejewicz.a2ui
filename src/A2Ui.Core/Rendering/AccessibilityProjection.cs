using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Functions;

namespace Blazejewicz.A2Ui.Core.Rendering;

/// <summary>Projected accessibility metadata resolved for a rendered component.</summary>
/// <param name="Label">The resolved accessible label (falling back to <see cref="ImageComponent.Description"/> or a direct child <see cref="TextComponent"/>'s text when empty), or <see langword="null"/>.</param>
/// <param name="Description">The resolved accessible description, or <see langword="null"/>.</param>
/// <param name="Live">The normalized live region mode (<c>"polite"</c>, <c>"assertive"</c>, or <c>"off"</c>).</param>
/// <param name="IsHidden">Whether the component is explicitly hidden from assistive technologies (v1.0 only).</param>
public readonly record struct AccessibilityProjectionResult(
    string? Label,
    string? Description,
    string? Live,
    bool IsHidden
);

/// <summary>
/// Projects version-scoped <see cref="AccessibilityAttributes"/> from an <see cref="A2UiComponent"/>
/// into renderer-neutral accessibility properties.
/// </summary>
public static class AccessibilityProjection
{
    /// <summary>
    /// Resolves accessibility properties for <paramref name="component"/> under the active surface protocol version.
    /// <see cref="AccessibilityAttributes.Live"/> and <see cref="AccessibilityAttributes.Hidden"/> are evaluated
    /// strictly when <see cref="Surfaces.Surface.Version"/> is <see cref="A2UiProtocolVersion.V10"/>.
    /// </summary>
    /// <param name="component">The component whose accessibility metadata to project.</param>
    /// <param name="context">The evaluation context supplying the surface version and value resolver.</param>
    /// <returns>The projected <see cref="AccessibilityProjectionResult"/>.</returns>
    public static AccessibilityProjectionResult Project(A2UiComponent component, IA2UiEvaluationContext context)
    {
        AccessibilityAttributes? acc = component.Accessibility;

        string? label = acc?.Label is not null ? context.Resolve(acc.Label) : null;
        if (string.IsNullOrEmpty(label) && component is ImageComponent img && img.Description is not null)
        {
            label = context.Resolve(img.Description);
        }

        if (
            string.IsNullOrEmpty(label)
            && !string.IsNullOrEmpty(component.Child)
            && context.Surface.Components.TryGetValue(component.Child, out A2UiComponent? childComp)
            && childComp is TextComponent childText
            && childText.Text is not null
        )
        {
            label = context.Resolve(childText.Text);
        }

        string? normalizedLabel = string.IsNullOrEmpty(label) ? null : label;

        string? description = acc?.Description is not null ? context.Resolve(acc.Description) : null;
        string? normalizedDescription = string.IsNullOrEmpty(description) ? null : description;

        if (context.Surface.Version != A2UiProtocolVersion.V10)
        {
            return new(normalizedLabel, normalizedDescription, "off", false);
        }

        string live = acc?.Live switch
        {
            "polite" => "polite",
            "assertive" => "assertive",
            _ => "off",
        };

        bool isHidden = false;
        if (acc?.Hidden is not null)
        {
            string? hiddenStr = context.Resolve(acc.Hidden);
            isHidden = BuiltInFunctions.CoerceDynamicBoolean(hiddenStr);
        }

        return new(normalizedLabel, normalizedDescription, live, isHidden);
    }
}
