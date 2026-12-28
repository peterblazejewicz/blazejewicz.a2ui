using System.Collections.Frozen;
using System.Text.Json;

namespace Blazejewicz.A2Ui.Core.Components;

/// <summary>
/// Collocated zero-reflection serialization descriptor for a concrete non-generic <see cref="A2UiComponent"/> subtype.
/// </summary>
internal sealed class ComponentCodec
{
    public required string ComponentType { get; init; }

    public required Type ClrType { get; init; }

    public required FrozenSet<string> ConsumedProperties { get; init; }

    public required Func<JsonElement, string, JsonSerializerOptions, A2UiComponent> Read { get; init; }

    public required Action<Utf8JsonWriter, A2UiComponent, JsonSerializerOptions> Write { get; init; }
}
