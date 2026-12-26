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
    public override void Write(Utf8JsonWriter writer, A2UiComponent value, JsonSerializerOptions options)
    {
        using IDisposable? scope = this.EnterVersionScopeIfNeeded(options);

        bool isV10 = this.IsVersion10(options);

        writer.WriteStartObject();
        writer.WriteString("component", value.Component);
        writer.WriteString("id", value.Id);

        if (!string.IsNullOrEmpty(value.CatalogId))
        {
            writer.WriteString(isV10 ? "@catalogId" : "catalogId", value.CatalogId);
        }
        if (value.Weight.HasValue)
        {
            writer.WriteNumber("weight", value.Weight.Value);
        }
        if (!string.IsNullOrEmpty(value.Parent))
        {
            writer.WriteString("parent", value.Parent);
        }
        if (!string.IsNullOrEmpty(value.Child))
        {
            writer.WriteString("child", value.Child);
        }
        if (value.Children is not null)
        {
            writer.WritePropertyName("children");
            JsonSerializer.Serialize(writer, value.Children, A2UiJsonUtilities.GetTypeInfo<ChildList>(options));
        }
        if (value.Accessibility is not null)
        {
            writer.WritePropertyName(isV10 ? "@accessibility" : "accessibility");
            JsonSerializer.Serialize(writer, value.Accessibility, A2UiJsonUtilities.GetTypeInfo<AccessibilityAttributes>(options));
        }
        if (value.Metadata is not null)
        {
            writer.WritePropertyName(isV10 ? "@metadata" : "metadata");
            JsonSerializer.Serialize(writer, value.Metadata, A2UiJsonUtilities.GetTypeInfo<ComponentMetadata>(options));
        }
        if (value.Checks is not null)
        {
            writer.WritePropertyName(isV10 ? "@checks" : "checks");
            JsonSerializer.Serialize(writer, value.Checks, A2UiJsonUtilities.GetTypeInfo<CheckRule[]>(options));
        }
        if (value.Text is not null)
        {
            writer.WritePropertyName("text");
            JsonSerializer.Serialize(writer, value.Text, A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options));
        }
        if (value.Label is not null)
        {
            writer.WritePropertyName("label");
            JsonSerializer.Serialize(writer, value.Label, A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options));
        }

        switch (value)
        {
            case TextComponent tc:
                if (!string.IsNullOrEmpty(tc.Variant))
                {
                    writer.WriteString("variant", tc.Variant);
                }

                if (tc.Description is not null)
                {
                    writer.WritePropertyName("description");
                    JsonSerializer.Serialize(writer, tc.Description, A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options));
                }
                break;

            case ColumnComponent col:
                if (!string.IsNullOrEmpty(col.Justify))
                {
                    writer.WriteString("justify", col.Justify);
                }

                if (!string.IsNullOrEmpty(col.Align))
                {
                    writer.WriteString("align", col.Align);
                }

                if (!string.IsNullOrEmpty(col.Direction))
                {
                    writer.WriteString("direction", col.Direction);
                }

                break;

            case RowComponent row:
                if (!string.IsNullOrEmpty(row.Justify))
                {
                    writer.WriteString("justify", row.Justify);
                }

                if (!string.IsNullOrEmpty(row.Align))
                {
                    writer.WriteString("align", row.Align);
                }

                if (!string.IsNullOrEmpty(row.Direction))
                {
                    writer.WriteString("direction", row.Direction);
                }

                break;

            case DividerComponent dc:
                if (!string.IsNullOrEmpty(dc.Axis))
                {
                    writer.WriteString("axis", dc.Axis);
                }

                break;

            case ListComponent lc:
                if (!string.IsNullOrEmpty(lc.Direction))
                {
                    writer.WriteString("direction", lc.Direction);
                }

                if (!string.IsNullOrEmpty(lc.Align))
                {
                    writer.WriteString("align", lc.Align);
                }

                if (!string.IsNullOrEmpty(lc.ListStyle))
                {
                    writer.WriteString("listStyle", lc.ListStyle);
                }

                break;

            case ButtonComponent bc:
                if (!string.IsNullOrEmpty(bc.Variant))
                {
                    writer.WriteString("variant", bc.Variant);
                }

                if (bc.Action is not null)
                {
                    writer.WritePropertyName("action");
                    JsonSerializer.Serialize(writer, bc.Action, A2UiJsonUtilities.GetTypeInfo<ComponentAction>(options));
                }
                break;

            case IconComponent ic:
                if (ic.Name is not null)
                {
                    writer.WritePropertyName("name");
                    JsonSerializer.Serialize(writer, ic.Name, A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options));
                }
                break;

            case ImageComponent imc:
                if (imc.Url is not null)
                {
                    writer.WritePropertyName("url");
                    JsonSerializer.Serialize(writer, imc.Url, A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options));
                }
                if (imc.Description is not null)
                {
                    writer.WritePropertyName("description");
                    JsonSerializer.Serialize(writer, imc.Description, A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options));
                }
                if (!string.IsNullOrEmpty(imc.Fit))
                {
                    writer.WriteString("fit", imc.Fit);
                }

                if (!string.IsNullOrEmpty(imc.Variant))
                {
                    writer.WriteString("variant", imc.Variant);
                }

                break;

            case VideoComponent vc:
                if (vc.Url is not null)
                {
                    writer.WritePropertyName("url");
                    JsonSerializer.Serialize(writer, vc.Url, A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options));
                }
                if (vc.PosterUrl is not null)
                {
                    writer.WritePropertyName("posterUrl");
                    JsonSerializer.Serialize(writer, vc.PosterUrl, A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options));
                }
                break;

            case AudioPlayerComponent apc:
                if (apc.Url is not null)
                {
                    writer.WritePropertyName("url");
                    JsonSerializer.Serialize(writer, apc.Url, A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options));
                }
                if (apc.Description is not null)
                {
                    writer.WritePropertyName("description");
                    JsonSerializer.Serialize(writer, apc.Description, A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options));
                }
                break;

            case TabsComponent tabsc:
                if (tabsc.Tabs is not null)
                {
                    writer.WritePropertyName("tabs");
                    JsonSerializer.Serialize(writer, tabsc.Tabs, A2UiJsonUtilities.GetTypeInfo<TabDefinition[]>(options));
                }
                break;

            case ModalComponent mc:
                if (!string.IsNullOrEmpty(mc.Trigger))
                {
                    writer.WriteString("trigger", mc.Trigger);
                }

                if (!string.IsNullOrEmpty(mc.Content))
                {
                    writer.WriteString("content", mc.Content);
                }

                break;

            case TextFieldComponent tfc:
                if (tfc.Value is not null)
                {
                    writer.WritePropertyName("value");
                    JsonSerializer.Serialize(writer, tfc.Value, A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options));
                }
                if (tfc.Placeholder is not null)
                {
                    writer.WritePropertyName("placeholder");
                    JsonSerializer.Serialize(writer, tfc.Placeholder, A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options));
                }
                if (!string.IsNullOrEmpty(tfc.ValidationRegexp))
                {
                    writer.WriteString("validationRegexp", tfc.ValidationRegexp);
                }
                if (!string.IsNullOrEmpty(tfc.Variant))
                {
                    writer.WriteString("variant", tfc.Variant);
                }

                break;

            case DateTimeInputComponent dtc:
                if (dtc.Value is not null)
                {
                    writer.WritePropertyName("value");
                    JsonSerializer.Serialize(writer, dtc.Value, A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options));
                }
                if (dtc.EnableDate.HasValue)
                {
                    writer.WriteBoolean("enableDate", dtc.EnableDate.Value);
                }

                if (dtc.EnableTime.HasValue)
                {
                    writer.WriteBoolean("enableTime", dtc.EnableTime.Value);
                }

                if (dtc.Min is not null)
                {
                    writer.WritePropertyName("min");
                    JsonSerializer.Serialize(writer, dtc.Min, A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options));
                }
                if (dtc.Max is not null)
                {
                    writer.WritePropertyName("max");
                    JsonSerializer.Serialize(writer, dtc.Max, A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options));
                }
                break;

            case ChoicePickerComponent cpc:
                if (cpc.Value is not null)
                {
                    writer.WritePropertyName("value");
                    JsonSerializer.Serialize(writer, cpc.Value, A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options));
                }
                if (cpc.Options is not null)
                {
                    writer.WritePropertyName("options");
                    JsonSerializer.Serialize(writer, cpc.Options, A2UiJsonUtilities.GetTypeInfo<ChoiceOption[]>(options));
                }
                if (!string.IsNullOrEmpty(cpc.DisplayStyle))
                {
                    writer.WriteString("displayStyle", cpc.DisplayStyle);
                }

                if (cpc.Filterable.HasValue)
                {
                    writer.WriteBoolean("filterable", cpc.Filterable.Value);
                }

                if (!string.IsNullOrEmpty(cpc.Variant))
                {
                    writer.WriteString("variant", cpc.Variant);
                }

                break;

            case CheckBoxComponent cbc:
                if (cbc.Value is not null)
                {
                    writer.WritePropertyName("value");
                    JsonSerializer.Serialize(writer, cbc.Value, A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options));
                }
                break;

            case SliderComponent sc:
                if (sc.Value is not null)
                {
                    writer.WritePropertyName("value");
                    JsonSerializer.Serialize(writer, sc.Value, A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options));
                }
                if (sc.Min is not null)
                {
                    writer.WritePropertyName("min");
                    JsonSerializer.Serialize(writer, sc.Min, A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options));
                }
                if (sc.Max is not null)
                {
                    writer.WritePropertyName("max");
                    JsonSerializer.Serialize(writer, sc.Max, A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options));
                }
                if (sc.Steps is not null)
                {
                    writer.WritePropertyName("steps");
                    JsonSerializer.Serialize(writer, sc.Steps, A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options));
                }
                break;

            case TableComponent tc:
                if (tc.Columns is not null)
                {
                    writer.WritePropertyName("columns");
                    JsonSerializer.Serialize(writer, tc.Columns, A2UiJsonUtilities.GetTypeInfo<TableColumn[]>(options));
                }
                if (tc.Rows is not null)
                {
                    writer.WritePropertyName("rows");
                    JsonSerializer.Serialize(writer, tc.Rows, A2UiJsonUtilities.GetTypeInfo<DynamicValue>(options));
                }
                break;

            case GenericComponent gc:
                var commonProps = isV10 ? s_v10CommonProperties : s_v09CommonProperties;
                foreach (var (k, v) in gc.Properties)
                {
                    if (commonProps.Contains(k))
                    {
                        continue;
                    }
                    writer.WritePropertyName(k);
                    v.WriteTo(writer);
                }
                break;
        }

        if (value.ExtensionData is not null)
        {
            foreach (var (k, v) in value.ExtensionData)
            {
                writer.WritePropertyName(k);
                v.WriteTo(writer);
            }
        }

        writer.WriteEndObject();
    }
}
