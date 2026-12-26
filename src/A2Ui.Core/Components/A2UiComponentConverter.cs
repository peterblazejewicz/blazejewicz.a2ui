using System.Collections.Frozen;
using System.Text.Json;
using System.Text.Json.Serialization;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Validation;

namespace Blazejewicz.A2Ui.Core.Components;

/// <summary>
/// Custom polymorphic JSON converter for <see cref="A2UiComponent"/>.
/// Dispatches known Basic Catalog types and project extensions to their concrete types,
/// and deserializes any other valid component type into <see cref="GenericComponent"/>.
/// </summary>
/// <param name="fixedProtocolVersion">Optional fixed protocol version overriding options and ambient context.</param>
public sealed partial class A2UiComponentConverter(string? fixedProtocolVersion) : JsonConverter<A2UiComponent>
{
    private static readonly FrozenSet<string> s_v09CommonProperties = FrozenSet.ToFrozenSet(
        [
            "component",
            "id",
            "catalogId",
            "weight",
            "parent",
            "child",
            "children",
            "accessibility",
            "metadata",
            "checks",
            "text",
            "label",
        ],
        StringComparer.Ordinal
    );

    private static readonly FrozenSet<string> s_v10CommonProperties = FrozenSet.ToFrozenSet(
        [
            "component",
            "id",
            "@catalogId",
            "weight",
            "parent",
            "child",
            "children",
            "@accessibility",
            "@metadata",
            "@checks",
            "text",
            "label",
        ],
        StringComparer.Ordinal
    );

    private readonly string? _fixedProtocolVersion = fixedProtocolVersion;

    /// <summary>Initializes a new instance of the <see cref="A2UiComponentConverter"/> class.</summary>
    public A2UiComponentConverter()
        : this(null) { }

    private IDisposable? EnterVersionScopeIfNeeded(JsonSerializerOptions options)
    {
        return this._fixedProtocolVersion is not null && A2UiJsonUtilities.GetProtocolVersion(options) is null
            ? DynamicValueConverter.EnterVersionScope(this._fixedProtocolVersion)
            : null;
    }

    private bool IsVersion10(JsonSerializerOptions options)
    {
        return DynamicValueConverter.ResolveProtocolVersion(this._fixedProtocolVersion, options)
            == A2UiProtocol.Version10;
    }

    private static void ValidateV10PropertyName(string componentId, string propertyName)
    {
        if (propertyName.StartsWith('@'))
        {
            throw new JsonException(
                $"Component '{componentId}': Unrecognized or misplaced reserved key '{propertyName}'. [{A2UiErrorCodes.InvalidReservedKey}]"
            );
        }

        if (propertyName.StartsWith("a2ui_", StringComparison.Ordinal))
        {
            throw new JsonException(
                $"Component '{componentId}': Extension property '{propertyName}' cannot start with reserved prefix 'a2ui_'. [{A2UiErrorCodes.InvalidReservedKey}]"
            );
        }

        if (!Uax31Validator.IsValidIdentifier(propertyName))
        {
            throw new JsonException(
                $"Component '{componentId}': Extension property '{propertyName}' does not conform to UAX 31 identifier syntax. [{A2UiErrorCodes.ValidationFailed}]"
            );
        }
    }

    private static string? GetOptionalString(JsonElement root, string propertyName, string componentId)
    {
        if (!root.TryGetProperty(propertyName, out var prop) || prop.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (prop.ValueKind != JsonValueKind.String)
        {
            throw new JsonException(
                $"Component '{componentId}': Property '{propertyName}' must be a string, got {prop.ValueKind}."
            );
        }

        return prop.GetString();
    }

    private static double? GetOptionalDouble(JsonElement root, string propertyName, string componentId)
    {
        if (!root.TryGetProperty(propertyName, out var prop) || prop.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (prop.ValueKind != JsonValueKind.Number)
        {
            throw new JsonException(
                $"Component '{componentId}': Property '{propertyName}' must be a number, got {prop.ValueKind}."
            );
        }

        if (!prop.TryGetDouble(out var value) || !double.IsFinite(value))
        {
            throw new JsonException(
                $"Component '{componentId}': Property '{propertyName}' is not a valid finite double."
            );
        }

        return value;
    }

    private static bool? GetOptionalBoolean(JsonElement root, string propertyName, string componentId)
    {
        if (!root.TryGetProperty(propertyName, out var prop) || prop.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (prop.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            throw new JsonException(
                $"Component '{componentId}': Property '{propertyName}' must be a boolean, got {prop.ValueKind}."
            );
        }

        return prop.GetBoolean();
    }

    private static bool TryGetMixinProperty(
        JsonElement root,
        string atName,
        string bareName,
        string componentId,
        bool isV10,
        out JsonElement value,
        out string matchedName
    )
    {
        bool hasAt = root.TryGetProperty(atName, out var atProp);
        bool hasBare = root.TryGetProperty(bareName, out var bareProp);

        if (!isV10)
        {
            if (hasAt)
            {
                throw new JsonException(
                    $"Component '{componentId}': v1.0 property '{atName}' is forbidden in v0.9/v0.9.1; use '{bareName}'."
                );
            }

            value = bareProp;
            matchedName = bareName;
            return hasBare;
        }

        if (hasAt && hasBare)
        {
            throw new JsonException(
                $"Component '{componentId}': Cannot specify both '{atName}' and '{bareName}' in v1.0."
            );
        }

        if (hasAt)
        {
            value = atProp;
            matchedName = atName;
            return true;
        }

        value = default;
        matchedName = atName;
        return false;
    }

    private static HashSet<string> GetConsumedProperties(string componentType, bool isV10)
    {
        var set = new HashSet<string>(isV10 ? s_v10CommonProperties : s_v09CommonProperties, StringComparer.Ordinal);
        switch (componentType)
        {
            case "Text":
                set.Add("variant");
                set.Add("description");
                break;
            case "Button":
                set.Add("variant");
                set.Add("action");
                break;
            case "Column":
            case "Row":
                set.Add("justify");
                set.Add("align");
                set.Add("direction");
                break;
            case "List":
                set.Add("justify");
                set.Add("align");
                set.Add("direction");
                set.Add("listStyle");
                break;
            case "Icon":
                set.Add("name");
                break;
            case "Divider":
                set.Add("axis");
                break;
            case "Image":
                set.Add("url");
                set.Add("description");
                set.Add("fit");
                set.Add("variant");
                break;
            case "Video":
                set.Add("url");
                set.Add("posterUrl");
                set.Add("description");
                break;
            case "AudioPlayer":
                set.Add("url");
                set.Add("description");
                break;
            case "Tabs":
                set.Add("tabs");
                set.Add("activeTab");
                break;
            case "Modal":
                set.Add("trigger");
                set.Add("content");
                set.Add("isOpen");
                break;
            case "TextField":
                set.Add("value");
                set.Add("placeholder");
                set.Add("variant");
                set.Add("action");
                set.Add("description");
                set.Add("validationRegexp");
                break;
            case "DateTimeInput":
                set.Add("value");
                set.Add("min");
                set.Add("max");
                set.Add("enableTime");
                set.Add("enableDate");
                set.Add("variant");
                break;
            case "ChoicePicker":
                set.Add("choices");
                set.Add("selectedId");
                set.Add("multiSelect");
                set.Add("variant");
                set.Add("value");
                set.Add("options");
                set.Add("displayStyle");
                set.Add("filterable");
                break;
            case "CheckBox":
                set.Add("value");
                break;
            case "Slider":
                set.Add("value");
                set.Add("min");
                set.Add("max");
                set.Add("steps");
                break;
            case "Table":
                set.Add("columns");
                set.Add("rows");
                break;
        }

        return set;
    }
}
