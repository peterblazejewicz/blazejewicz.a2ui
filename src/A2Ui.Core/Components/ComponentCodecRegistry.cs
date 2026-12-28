using System.Collections.Frozen;
using Blazejewicz.A2Ui.Core.Components.Extensions;

namespace Blazejewicz.A2Ui.Core.Components;

/// <summary>
/// Central lookup registry mapping A2UI wire component discriminators to their collocated <see cref="ComponentCodec"/> descriptors.
/// </summary>
internal static class ComponentCodecRegistry
{
    public static FrozenDictionary<string, ComponentCodec> ByWireName { get; } =
        new ComponentCodec[]
        {
            TextComponent.Codec,
            ButtonComponent.Codec,
            ColumnComponent.Codec,
            RowComponent.Codec,
            CardComponent.Codec,
            IconComponent.Codec,
            DividerComponent.Codec,
            ImageComponent.Codec,
            VideoComponent.Codec,
            AudioPlayerComponent.Codec,
            ListComponent.Codec,
            TabsComponent.Codec,
            ModalComponent.Codec,
            TextFieldComponent.Codec,
            DateTimeInputComponent.Codec,
            ChoicePickerComponent.Codec,
            CheckBoxComponent.Codec,
            SliderComponent.Codec,
            TableComponent.Codec,
        }.ToFrozenDictionary(static codec => codec.ComponentType, StringComparer.Ordinal);
}
