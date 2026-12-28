using System.Text.Json;
using System.Text.Json.Serialization;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Children;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Validation;

namespace Blazejewicz.A2Ui.Core.Components;

/// <summary>
/// Represents a component-specific child reference outside the standard <c>child</c> and <c>children</c> properties.
/// </summary>
internal readonly record struct AdditionalChildReference(string ChildId, string RelativePointerSegment);

/// <summary>
/// A2UI component in the flat adjacency list.
/// Deserialized via <see cref="A2UiComponentConverter"/> supporting known Basic Catalog types
/// plus <see cref="GenericComponent"/> for custom/multi-catalog components.
/// </summary>
[JsonConverter(typeof(A2UiComponentConverter))]
public abstract record A2UiComponent
{
    // ── Identity ──────────────────────────────────────────────────────────

    /// <summary>Unique component identifier within the surface.</summary>
    [JsonPropertyName("id")]
    public required string Id { get; init; }

    /// <summary>Catalog identifier for this component, overriding any surface-level default catalogId (<c>@catalogId</c> in v1.0, bare <c>catalogId</c> in v0.9/v0.9.1).</summary>
    [JsonPropertyName("catalogId")]
    public string? CatalogId { get; init; }

    /// <summary>Optional component-level metadata for vendor extensions (<c>@metadata</c> in v1.0, bare <c>metadata</c> in v0.9/v0.9.1).</summary>
    [JsonPropertyName("metadata")]
    public ExtensionMetadata? Metadata { get; init; }

    /// <summary>
    /// Component type discriminator overridden by each concrete component subtype.
    /// Ignored by JSON serialization — <see cref="A2UiComponentConverter"/> handles
    /// the wire-format <c>"component"</c> field.
    /// </summary>
    [JsonIgnore]
    public abstract string Component { get; }

    // ── Tree structure ────────────────────────────────────────────────────
    /// <summary>Legacy back-reference. v0.9 prefers forward-ref via children/child.</summary>
    [JsonPropertyName("parent")]
    public string? Parent { get; init; }

    /// <summary>Single child component ID (Card, Button, Modal trigger/content).</summary>
    [JsonPropertyName("child")]
    public string? Child { get; init; }

    /// <summary>v0.9 forward-reference children list (static IDs or template).</summary>
    [JsonPropertyName("children")]
    public ChildList? Children { get; init; }

    // ── ComponentCommon (common_types.json) ────────────────────────────────

    /// <summary>Accessibility attributes for screen readers (<c>@accessibility</c> in v1.0, bare <c>accessibility</c> in v0.9/v0.9.1).</summary>
    [JsonPropertyName("accessibility")]
    public AccessibilityAttributes? Accessibility { get; init; }

    /// <summary>Layout weight for proportional sizing within a container.</summary>
    [JsonPropertyName("weight")]
    public double? Weight { get; init; }

    // ── Checkable ─────────────────────────────────────────────────────────

    /// <summary>Client-side validation rules for this component (<c>@checks</c> in v1.0, bare <c>checks</c> in v0.9/v0.9.1).</summary>
    [JsonPropertyName("checks")]
    public CheckRule[]? Checks { get; init; }

    // ── Display properties ────────────────────────────────────────────────

    /// <summary>Primary text content of the component.</summary>
    [JsonPropertyName("text")]
    public DynamicValue? Text { get; init; }

    /// <summary>Label text displayed alongside or above the component.</summary>
    [JsonPropertyName("label")]
    public DynamicValue? Label { get; init; }

    // ── Extension data ────────────────────────────────────────────────────

    /// <summary>Captures any unrecognized JSON properties for forward compatibility.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; init; }

    // ── Polymorphic traversal hooks ───────────────────────────────────────

    /// <summary>
    /// Enumerates all <see cref="DynamicValue"/> instances owned by this component, including
    /// common fields (<see cref="Text"/>, <see cref="Label"/>, <see cref="Checks"/>, <see cref="Accessibility"/>)
    /// and component-specific dynamic values.
    /// </summary>
    internal IEnumerable<DynamicValue> EnumerateDynamicValues()
    {
        if (this.Text is not null)
        {
            yield return this.Text;
        }

        if (this.Label is not null)
        {
            yield return this.Label;
        }

        if (this.Checks is { } checks)
        {
            foreach (CheckRule check in checks)
            {
                if (check.Condition is not null)
                {
                    yield return check.Condition;
                }
            }
        }

        if (this.Accessibility is { } accessibility)
        {
            if (accessibility.Label is not null)
            {
                yield return accessibility.Label;
            }

            if (accessibility.Description is not null)
            {
                yield return accessibility.Description;
            }

            if (accessibility.Hidden is not null)
            {
                yield return accessibility.Hidden;
            }
        }

        foreach (DynamicValue value in this.EnumerateComponentDynamicValues())
        {
            yield return value;
        }
    }

    /// <summary>
    /// Enumerates component-specific <see cref="DynamicValue"/> instances for validation.
    /// </summary>
    private protected virtual IEnumerable<DynamicValue> EnumerateComponentDynamicValues() => [];

    /// <summary>
    /// Enumerates component-specific child component references outside <see cref="Child"/> and <see cref="Children"/>.
    /// </summary>
    internal virtual IEnumerable<AdditionalChildReference> EnumerateAdditionalChildIds() => [];
}
