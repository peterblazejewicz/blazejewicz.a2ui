using System.Collections.Frozen;
using System.Text.Json;

namespace Blazejewicz.A2Ui.Core.Components;

public sealed partial class A2UiComponentConverter
{
    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, A2UiComponent value, JsonSerializerOptions options)
    {
        using IDisposable? scope = this.EnterVersionScopeIfNeeded(options);

        bool isV10 = this.IsVersion10(options);

        writer.WriteStartObject();
        writer.WriteString("component", value.Component);
        writer.WriteString("id", value.Id);

        ComponentCodecHelpers.WriteOptionalString(writer, isV10 ? "@catalogId" : "catalogId", value.CatalogId);
        if (value.Weight.HasValue)
        {
            writer.WriteNumber("weight", value.Weight.Value);
        }

        ComponentCodecHelpers.WriteOptionalString(writer, "parent", value.Parent);
        ComponentCodecHelpers.WriteOptionalString(writer, "child", value.Child);
        ComponentCodecHelpers.WriteOptional(writer, "children", value.Children, options);
        ComponentCodecHelpers.WriteOptional(writer, isV10 ? "@accessibility" : "accessibility", value.Accessibility, options);
        ComponentCodecHelpers.WriteOptional(writer, isV10 ? "@metadata" : "metadata", value.Metadata, options);
        ComponentCodecHelpers.WriteOptional(writer, isV10 ? "@checks" : "checks", value.Checks, options);
        ComponentCodecHelpers.WriteOptional(writer, "text", value.Text, options);
        ComponentCodecHelpers.WriteOptional(writer, "label", value.Label, options);

        if (value is GenericComponent gc)
        {
            FrozenSet<string> commonProps = isV10 ? s_v10CommonProperties : s_v09CommonProperties;
            foreach ((string k, JsonElement v) in gc.Properties)
            {
                if (commonProps.Contains(k))
                {
                    continue;
                }

                writer.WritePropertyName(k);
                v.WriteTo(writer);
            }
        }
        else if (ComponentCodecRegistry.ByWireName.TryGetValue(value.Component, out ComponentCodec? codec))
        {
            codec.Write(writer, value, options);
        }

        if (value.ExtensionData is not null)
        {
            foreach ((string k, JsonElement v) in value.ExtensionData)
            {
                writer.WritePropertyName(k);
                v.WriteTo(writer);
            }
        }

        writer.WriteEndObject();
    }
}
