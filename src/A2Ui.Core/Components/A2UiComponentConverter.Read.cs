using System.Text.Json;
using Blazejewicz.A2Ui.Core.Accessibility;
using Blazejewicz.A2Ui.Core.Actions;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Children;
using Blazejewicz.A2Ui.Core.Choices;
using Blazejewicz.A2Ui.Core.Components.Extensions;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Tabs;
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

        using var doc = JsonDocument.ParseValue(ref reader);
        var root = doc.RootElement;

        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("A2UiComponent must be a JSON object.");
        }

        if (!root.TryGetProperty("component", out var compProp) || compProp.ValueKind != JsonValueKind.String)
        {
            throw new JsonException("A2UiComponent missing required 'component' discriminator.");
        }

        string componentType = compProp.GetString()!;

        // Common properties across all A2UI components
        if (
            !root.TryGetProperty("id", out var idProp)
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
        if (TryGetMixinProperty(root, "@catalogId", "catalogId", id, isV10, out var catProp, out var catKey))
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

        double? weight = GetOptionalDouble(root, "weight", id);
        string? parent = GetOptionalString(root, "parent", id);
        string? child = GetOptionalString(root, "child", id);

        AccessibilityAttributes? accessibility = null;
        if (TryGetMixinProperty(root, "@accessibility", "accessibility", id, isV10, out var accProp, out _))
        {
            accessibility = accProp.Deserialize(A2UiJsonUtilities.GetTypeInfo<AccessibilityAttributes>(options));
        }

        ExtensionMetadata? metadata = null;
        if (TryGetMixinProperty(root, "@metadata", "metadata", id, isV10, out var metaProp, out _))
        {
            metadata = metaProp.Deserialize(A2UiJsonUtilities.GetTypeInfo<ExtensionMetadata>(options));
        }

        ChildList? children = null;
        if (root.TryGetProperty("children", out var childrenProp))
        {
            children = childrenProp.Deserialize(A2UiJsonUtilities.GetTypeInfo<ChildList>(options));
        }

        CheckRule[]? checks = null;
        if (TryGetMixinProperty(root, "@checks", "checks", id, isV10, out var checksProp, out _))
        {
            checks = checksProp.Deserialize(A2UiJsonUtilities.GetTypeInfo<CheckRule[]>(options));
        }

        DynamicValue? text = null;
        if (root.TryGetProperty("text", out var textProp))
        {
            text = textProp.Deserialize(A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options));
        }

        DynamicValue? label = null;
        if (root.TryGetProperty("label", out var labelProp))
        {
            label = labelProp.Deserialize(A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options));
        }

        if (isV10)
        {
            metadata?.Validate();
        }

        var component = DeserializeConcreteComponent(
            componentType,
            root,
            id,
            catalogId,
            weight,
            parent,
            child,
            children,
            accessibility,
            metadata,
            checks,
            text,
            label,
            options,
            isV10
        );

        var consumed = GetConsumedProperties(componentType, isV10);
        Dictionary<string, JsonElement>? extData = null;
        foreach (var prop in root.EnumerateObject())
        {
            if (consumed.Contains(prop.Name))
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

        if (component is not GenericComponent && extData is not null)
        {
            component = component with { ExtensionData = extData };
        }

        return component;
    }

    private static A2UiComponent DeserializeConcreteComponent(
        string componentType,
        JsonElement root,
        string id,
        string? catalogId,
        double? weight,
        string? parent,
        string? child,
        ChildList? children,
        AccessibilityAttributes? accessibility,
        ExtensionMetadata? metadata,
        CheckRule[]? checks,
        DynamicValue? text,
        DynamicValue? label,
        JsonSerializerOptions options,
        bool isV10
    )
    {
        switch (componentType)
        {
            case "Text":
                return new TextComponent
                {
                    Id = id,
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
                    Variant = GetOptionalString(root, "variant", id),
                    Description = root.TryGetProperty("description", out var td)
                        ? td.Deserialize(A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options))
                        : null,
                };

            case "Button":
                return new ButtonComponent
                {
                    Id = id,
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
                    Variant = GetOptionalString(root, "variant", id),
                    Action = root.TryGetProperty("action", out var ba)
                        ? ba.Deserialize(A2UiJsonUtilities.GetTypeInfo<ComponentAction>(options))
                        : null,
                };

            case "Column":
                return new ColumnComponent
                {
                    Id = id,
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
                    Justify = GetOptionalString(root, "justify", id),
                    Align = GetOptionalString(root, "align", id),
                    Direction = GetOptionalString(root, "direction", id),
                };

            case "Row":
                return new RowComponent
                {
                    Id = id,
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
                    Justify = GetOptionalString(root, "justify", id),
                    Align = GetOptionalString(root, "align", id),
                    Direction = GetOptionalString(root, "direction", id),
                };

            case "Card":
                return new CardComponent
                {
                    Id = id,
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
                };

            case "Icon":
                return new IconComponent
                {
                    Id = id,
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
                    Name = root.TryGetProperty("name", out var iname) ? iname.Deserialize(A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options)) : null,
                };

            case "Divider":
                return new DividerComponent
                {
                    Id = id,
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
                    Axis = GetOptionalString(root, "axis", id),
                };

            case "Image":
                return new ImageComponent
                {
                    Id = id,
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
                    Url = root.TryGetProperty("url", out var iu) ? iu.Deserialize(A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options)) : null,
                    Description = root.TryGetProperty("description", out var idesc)
                        ? idesc.Deserialize(A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options))
                        : null,
                    Fit = GetOptionalString(root, "fit", id),
                    Variant = GetOptionalString(root, "variant", id),
                };

            case "Video":
                return new VideoComponent
                {
                    Id = id,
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
                    Url = root.TryGetProperty("url", out var vu) ? vu.Deserialize(A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options)) : null,
                    PosterUrl = root.TryGetProperty("posterUrl", out var vpu)
                        ? vpu.Deserialize(A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options))
                        : null,
                };

            case "AudioPlayer":
                return new AudioPlayerComponent
                {
                    Id = id,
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
                    Url = root.TryGetProperty("url", out var au) ? au.Deserialize(A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options)) : null,
                    Description = root.TryGetProperty("description", out var adesc)
                        ? adesc.Deserialize(A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options))
                        : null,
                };

            case "List":
                return new ListComponent
                {
                    Id = id,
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
                    Direction = GetOptionalString(root, "direction", id),
                    Align = GetOptionalString(root, "align", id),
                    ListStyle = GetOptionalString(root, "listStyle", id),
                };

            case "Tabs":
                return new TabsComponent
                {
                    Id = id,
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
                    Tabs = root.TryGetProperty("tabs", out var tt) ? tt.Deserialize(A2UiJsonUtilities.GetTypeInfo<TabDefinition[]>(options)) : null,
                };

            case "Modal":
                return new ModalComponent
                {
                    Id = id,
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
                    Trigger = GetOptionalString(root, "trigger", id),
                    Content = GetOptionalString(root, "content", id),
                };

            case "TextField":
                return new TextFieldComponent
                {
                    Id = id,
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
                    Value = root.TryGetProperty("value", out var tvVal)
                        ? tvVal.Deserialize(A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options))
                        : null,
                    Placeholder = root.TryGetProperty("placeholder", out var tfp)
                        ? tfp.Deserialize(A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options))
                        : null,
                    ValidationRegexp = GetOptionalString(root, "validationRegexp", id),
                    Variant = GetOptionalString(root, "variant", id),
                };

            case "DateTimeInput":
                return new DateTimeInputComponent
                {
                    Id = id,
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
                    Value = root.TryGetProperty("value", out var dtv) ? dtv.Deserialize(A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options)) : null,
                    EnableDate = GetOptionalBoolean(root, "enableDate", id),
                    EnableTime = GetOptionalBoolean(root, "enableTime", id),
                    Min = root.TryGetProperty("min", out var dtmin) ? dtmin.Deserialize(A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options)) : null,
                    Max = root.TryGetProperty("max", out var dtmax) ? dtmax.Deserialize(A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options)) : null,
                };

            case "ChoicePicker":
                return new ChoicePickerComponent
                {
                    Id = id,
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
                    Value = root.TryGetProperty("value", out var cpv) ? cpv.Deserialize(A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options)) : null,
                    Options = root.TryGetProperty("options", out var cpo)
                        ? cpo.Deserialize(A2UiJsonUtilities.GetTypeInfo<ChoiceOption[]>(options))
                        : null,
                    DisplayStyle = GetOptionalString(root, "displayStyle", id),
                    Filterable = GetOptionalBoolean(root, "filterable", id),
                    Variant = GetOptionalString(root, "variant", id),
                };

            case "CheckBox":
                return new CheckBoxComponent
                {
                    Id = id,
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
                    Value = root.TryGetProperty("value", out var cbv) ? cbv.Deserialize(A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options)) : null,
                };

            case "Slider":
                return new SliderComponent
                {
                    Id = id,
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
                    Value = root.TryGetProperty("value", out var sv) ? sv.Deserialize(A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options)) : null,
                    Min = root.TryGetProperty("min", out var smin) ? smin.Deserialize(A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options)) : null,
                    Max = root.TryGetProperty("max", out var smax) ? smax.Deserialize(A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options)) : null,
                    Steps = root.TryGetProperty("steps", out var sst) ? sst.Deserialize(A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options)) : null,
                };

            case "Table":
                return new TableComponent
                {
                    Id = id,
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
                    Columns = root.TryGetProperty("columns", out var tcCols)
                        ? tcCols.Deserialize(A2UiJsonUtilities.GetTypeInfo<TableColumn[]>(options))
                        : null,
                    Rows = root.TryGetProperty("rows", out var tcRows)
                        ? tcRows.Deserialize(A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options))
                        : null,
                };

            default:
                var properties = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
                foreach (var prop in root.EnumerateObject())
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
}
