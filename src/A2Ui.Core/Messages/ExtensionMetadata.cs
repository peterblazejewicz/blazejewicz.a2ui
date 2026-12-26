using System.Text.Json;
using System.Text.Json.Serialization;
using Blazejewicz.A2Ui.Core.Validation;

namespace Blazejewicz.A2Ui.Core.Messages;

/// <summary>
/// Extension metadata conforming to <c>common_types.json#/$defs/Extensions</c>.
/// Used across surfaces, components, and actions.
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ExtensionMetadata
{
    /// <summary>Optional extension metadata keyed by UAX 31 extension identifier.</summary>
    [JsonPropertyName("extensions")]
    public IReadOnlyDictionary<string, JsonElement>? Extensions { get; init; }

    /// <summary>Validates all extension metadata keys against UAX 31 and reserved-prefix rules.</summary>
    public void Validate()
    {
        if (this.Extensions is not null)
        {
            foreach (var key in this.Extensions.Keys)
            {
                Uax31Validator.ValidateExtensionKey(key);
            }
        }
    }
}
