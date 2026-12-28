using System.Collections.Frozen;
using System.Text.Json.Serialization;
using Blazejewicz.A2Ui.Core.Bindings;

namespace Blazejewicz.A2Ui.Core.Components.Extensions;

/// <summary>
/// Data table component — project-local extension, NOT part of the v0.9 basic catalog.
/// Registered in <see cref="ComponentCodecRegistry"/> and dispatched by <see cref="A2UiComponentConverter"/>
/// so agents emitting <c>"component":"Table"</c> deserialize cleanly, but this type has no spec
/// counterpart and may be removed or restructured during a spec upgrade.
/// </summary>
public sealed record TableComponent : A2UiComponent
{
    /// <inheritdoc />
    [JsonIgnore]
    public override string Component => "Table";

    /// <summary>Table column definitions.</summary>
    [JsonPropertyName("columns")]
    public TableColumn[]? Columns { get; init; }

    /// <summary>Table row data reference.</summary>
    [JsonPropertyName("rows")]
    public DynamicValue? Rows { get; init; }

    internal static ComponentCodec Codec { get; } = new()
    {
        ComponentType = "Table",
        ClrType = typeof(TableComponent),
        ConsumedProperties = FrozenSet.ToFrozenSet(["columns", "rows"], StringComparer.Ordinal),
        Read = static (root, id, options) => new TableComponent
        {
            Id = id,
            Columns = ComponentCodecHelpers.ReadOptional<TableColumn[]>(root, "columns", options),
            Rows = ComponentCodecHelpers.ReadOptional<DynamicValue>(root, "rows", options),
        },
        Write = static (writer, value, options) =>
        {
            var component = (TableComponent)value;
            ComponentCodecHelpers.WriteOptional(writer, "columns", component.Columns, options);
            ComponentCodecHelpers.WriteOptional(writer, "rows", component.Rows, options);
        },
    };

    /// <inheritdoc />
    private protected override IEnumerable<DynamicValue> EnumerateComponentDynamicValues()
    {
        if (this.Rows is not null)
        {
            yield return this.Rows;
        }
    }
}
