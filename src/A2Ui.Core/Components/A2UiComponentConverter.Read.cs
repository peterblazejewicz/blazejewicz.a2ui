using System.Collections.Frozen;
using System.Text.Json;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Children;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Validation;

namespace Blazejewicz.A2Ui.Core.Components;

public sealed partial class A2UiComponentConverter
{
    /// <inheritdoc />
    public override A2UiComponent? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return null;
        }

        using IDisposable? scope = this.EnterVersionScopeIfNeeded(options);

        using JsonDocument doc = JsonDocument.ParseValue(ref reader);
        JsonElement root = doc.RootElement;

        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("A2UiComponent must be a JSON object.");
        }

        if (!root.TryGetProperty("component", out JsonElement compProp) || compProp.ValueKind != JsonValueKind.String)
        {
            throw new JsonException("A2UiComponent missing required 'component' discriminator.");
        }

        string componentType = compProp.GetString()!;

        if (
            !root.TryGetProperty("id", out JsonElement idProp)
            || idProp.ValueKind != JsonValueKind.String
            || string.IsNullOrEmpty(idProp.GetString())
        )
        {
            throw new JsonException("A2UiComponent missing required non-empty 'id' property.");
        }

        string id = idProp.GetString()!;
        bool isV10 = this.IsVersion10(options);
        if (isV10)
        {
            Uax31Validator.ValidateIdentifier(id, "Component ID");
            Uax31Validator.ValidateComponentName(componentType);
        }

        string? catalogId = null;
        if (TryGetMixinProperty(root, "@catalogId", "catalogId", id, isV10, out JsonElement catProp, out string catKey))
        {
            if (catProp.ValueKind == JsonValueKind.String)
            {
                catalogId = catProp.GetString();
            }
            else if (isV10)
            {
                throw new JsonException($"Component '{id}': Property '{catKey}' must be a string in v1.0.");
            }
            else if (catProp.ValueKind != JsonValueKind.Null)
            {
                throw new JsonException(
                    $"Component '{id}': Property '{catKey}' must be a string, got {catProp.ValueKind}."
                );
            }
        }

        double? weight = ComponentCodecHelpers.GetOptionalDouble(root, "weight", id);
        string? parent = ComponentCodecHelpers.GetOptionalString(root, "parent", id);
        string? child = ComponentCodecHelpers.GetOptionalString(root, "child", id);

        AccessibilityAttributes? accessibility = null;
        if (TryGetMixinProperty(root, "@accessibility", "accessibility", id, isV10, out JsonElement accProp, out _))
        {
            accessibility = accProp.Deserialize(A2UiJsonUtilities.GetTypeInfo<AccessibilityAttributes>(options));
        }

        ExtensionMetadata? metadata = null;
        if (TryGetMixinProperty(root, "@metadata", "metadata", id, isV10, out JsonElement metaProp, out _))
        {
            metadata = metaProp.Deserialize(A2UiJsonUtilities.GetTypeInfo<ExtensionMetadata>(options));
        }

        ChildList? children = ComponentCodecHelpers.ReadOptional<ChildList>(root, "children", options);

        CheckRule[]? checks = null;
        if (TryGetMixinProperty(root, "@checks", "checks", id, isV10, out JsonElement checksProp, out _))
        {
            checks = checksProp.Deserialize(A2UiJsonUtilities.GetTypeInfo<CheckRule[]>(options));
        }

        DynamicValue? text = ComponentCodecHelpers.ReadOptional<DynamicValue>(root, "text", options);
        DynamicValue? label = ComponentCodecHelpers.ReadOptional<DynamicValue>(root, "label", options);

        if (isV10)
        {
            metadata?.Validate();
        }

        if (ComponentCodecRegistry.ByWireName.TryGetValue(componentType, out ComponentCodec? codec))
        {
            A2UiComponent component = codec.Read(root, id, options);
            FrozenSet<string> commonProps = isV10 ? s_v10CommonProperties : s_v09CommonProperties;
            Dictionary<string, JsonElement>? extData = null;
            foreach (JsonProperty prop in root.EnumerateObject())
            {
                if (commonProps.Contains(prop.Name) || codec.ConsumedProperties.Contains(prop.Name))
                {
                    continue;
                }

                if (isV10)
                {
                    ValidateV10PropertyName(id, prop.Name);
                }

                extData ??= new Dictionary<string, JsonElement>(StringComparer.Ordinal);
                extData[prop.Name] = prop.Value.Clone();
            }

            return component with
            {
                CatalogId = catalogId,
                Weight = weight,
                Parent = parent,
                Child = child,
                Children = children,
                Accessibility = accessibility,
                Metadata = metadata,
                Checks = checks,
                Text = text,
                Label = label,
                ExtensionData = extData,
            };
        }

        var properties = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (JsonProperty prop in root.EnumerateObject())
        {
            if (isV10 && !s_v10CommonProperties.Contains(prop.Name))
            {
                ValidateV10PropertyName(id, prop.Name);

                if (prop.Value.ValueKind != JsonValueKind.Null)
                {
                    _ = prop.Value.Deserialize(A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options));
                }
            }

            properties[prop.Name] = prop.Value.Clone();
        }

        return new GenericComponent
        {
            Id = id,
            ComponentType = componentType,
            CatalogId = catalogId,
            Weight = weight,
            Parent = parent,
            Child = child,
            Children = children,
            Accessibility = accessibility,
            Metadata = metadata,
            Checks = checks,
            Text = text,
            Label = label,
            Properties = properties,
        };
    }
}
