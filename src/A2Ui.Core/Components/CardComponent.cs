using System.Collections.Frozen;
using System.Text.Json.Serialization;

namespace Blazejewicz.A2Ui.Core.Components;

/// <summary>Card container with rounded borders.</summary>
public sealed record CardComponent : A2UiComponent
{
    /// <inheritdoc />
    [JsonIgnore]
    public override string Component => "Card";

    internal static ComponentCodec Codec { get; } = new()
    {
        ComponentType = "Card",
        ClrType = typeof(CardComponent),
        ConsumedProperties = FrozenSet<string>.Empty,
        Read = static (_, id, _) => new CardComponent { Id = id },
        Write = static (_, _, _) => { },
    };
}
