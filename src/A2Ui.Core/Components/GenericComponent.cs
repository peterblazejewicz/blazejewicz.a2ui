using System.Text.Json;
using Blazejewicz.A2Ui.Core.Actions;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Rendering;

namespace Blazejewicz.A2Ui.Core.Components;

/// <summary>
/// Represents an arbitrary or custom catalog component not defined in the basic catalog.
/// Used for multi-catalog component resolution and forward compatibility.
/// </summary>
public sealed record GenericComponent : A2UiComponent
{
    /// <summary>The component type name.</summary>
    public required string ComponentType { get; init; }

    /// <summary>All raw JSON properties for this component.</summary>
    public IReadOnlyDictionary<string, JsonElement> Properties { get; init; } = new Dictionary<string, JsonElement>();

    /// <inheritdoc/>
    public override string Component => this.ComponentType;

    /// <summary>
    /// Attempts to deserialize property <paramref name="name"/> as a version-scoped <see cref="DynamicValue"/>
    /// without reflection.
    /// </summary>
    public bool TryGetDynamicValue(string name, A2UiProtocolVersion version, out DynamicValue? value)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        if (!this.Properties.TryGetValue(name, out JsonElement el) || el.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            value = null;
            return false;
        }

        A2UiJsonSerializerContext ctx = version == A2UiProtocolVersion.V10
            ? A2UiJsonUtilities.V10Context
            : A2UiJsonUtilities.V09Context;
        value = JsonSerializer.Deserialize(el, ctx.DynamicValue);
        return value is not null;
    }

    /// <summary>
    /// Attempts to deserialize property <paramref name="name"/> as a version-scoped <see cref="ComponentAction"/>
    /// without reflection.
    /// </summary>
    public bool TryGetAction(string name, A2UiProtocolVersion version, out ComponentAction? action)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        if (!this.Properties.TryGetValue(name, out JsonElement el) || el.ValueKind != JsonValueKind.Object)
        {
            action = null;
            return false;
        }

        A2UiJsonSerializerContext ctx = version == A2UiProtocolVersion.V10
            ? A2UiJsonUtilities.V10Context
            : A2UiJsonUtilities.V09Context;
        action = JsonSerializer.Deserialize(el, ctx.ComponentAction);
        return action is not null;
    }

    /// <summary>Attempts to read property <paramref name="name"/> as a JSON string.</summary>
    public bool TryGetString(string name, out string? value)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        if (this.Properties.TryGetValue(name, out JsonElement el))
        {
            return InputValueCodec.TryDecodeString(el, out value);
        }

        value = null;
        return false;
    }

    /// <summary>Attempts to read property <paramref name="name"/> as a finite JSON number (<see cref="double"/>).</summary>
    public bool TryGetDouble(string name, out double value)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        if (this.Properties.TryGetValue(name, out JsonElement el))
        {
            return InputValueCodec.TryDecodeDouble(el, out value);
        }

        value = 0;
        return false;
    }

    /// <summary>Attempts to read property <paramref name="name"/> as a JSON 32-bit integer.</summary>
    public bool TryGetInt32(string name, out int value)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        if (this.Properties.TryGetValue(name, out JsonElement el) && el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out value))
        {
            return true;
        }

        value = 0;
        return false;
    }

    /// <summary>Attempts to read property <paramref name="name"/> as a JSON boolean.</summary>
    public bool TryGetBoolean(string name, out bool value)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        if (this.Properties.TryGetValue(name, out JsonElement el))
        {
            return InputValueCodec.TryDecodeBoolean(el, out value);
        }

        value = false;
        return false;
    }
}
