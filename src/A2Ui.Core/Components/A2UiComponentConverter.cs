using System.Collections.Frozen;
using System.Text.Json;
using System.Text.Json.Serialization;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Validation;

namespace Blazejewicz.A2Ui.Core.Components;

/// <summary>
/// Custom polymorphic JSON converter for <see cref="A2UiComponent"/>.
/// Dispatches known Basic Catalog types and project extensions via <see cref="ComponentCodecRegistry"/>,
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
        bool hasAt = root.TryGetProperty(atName, out JsonElement atProp);
        bool hasBare = root.TryGetProperty(bareName, out JsonElement bareProp);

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
}
