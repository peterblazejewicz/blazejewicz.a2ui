using System.Buffers;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace Blazejewicz.A2Ui.Composer;

/// <summary>
/// Provides the catalog schema payload sent in response to <see cref="ComposerMessageTypes.GetCatalog"/>.
/// </summary>
public interface IComposerCatalogProvider
{
    /// <summary>
    /// Returns the JSON payload for <see cref="ComposerMessageTypes.A2UiCatalog"/>.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A cloned <see cref="JsonElement"/> matching Composer's catalog handshake format.</returns>
    ValueTask<JsonElement> GetCatalogPayloadAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Default <see cref="IComposerCatalogProvider"/> backed by <see cref="A2UiComposerOptions.Catalogs"/>.
/// </summary>
/// <param name="options">Composer bridge options containing the host-supplied catalog schemas.</param>
public sealed class OptionsComposerCatalogProvider(IOptions<A2UiComposerOptions> options) : IComposerCatalogProvider
{
    private readonly A2UiComposerOptions _options = (options ?? throw new ArgumentNullException(nameof(options))).Value;

    /// <inheritdoc />
    public ValueTask<JsonElement> GetCatalogPayloadAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(BuildCatalogPayload(this._options.Catalogs.ToArray()));
    }

    /// <summary>
    /// Builds Composer's <c>A2UI_CATALOG</c> payload from an ordered list of schema JSON objects:
    /// empty <c>{}</c> when none are supplied, the schema directly when one is supplied, or
    /// <c>{ ...primary, "catalog": primary, "catalogs": all }</c> when multiple are supplied.
    /// </summary>
    /// <param name="catalogs">Ordered catalog schema JSON objects (primary schema first).</param>
    /// <returns>A cloned <see cref="JsonElement"/> representing the wire payload.</returns>
    public static JsonElement BuildCatalogPayload(IReadOnlyList<JsonElement> catalogs)
    {
        ArgumentNullException.ThrowIfNull(catalogs);

        if (catalogs.Count == 0)
        {
            return ParseClonedObject("{}");
        }

        if (catalogs.Count == 1)
        {
            return catalogs[0].Clone();
        }

        JsonElement primary = catalogs[0];
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            if (primary.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty prop in primary.EnumerateObject())
                {
                    if (prop.Name is "catalog" or "catalogs")
                    {
                        continue;
                    }

                    prop.WriteTo(writer);
                }
            }

            writer.WritePropertyName("catalog");
            primary.WriteTo(writer);

            writer.WritePropertyName("catalogs");
            writer.WriteStartArray();
            foreach (JsonElement schema in catalogs)
            {
                schema.WriteTo(writer);
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        using var doc = JsonDocument.Parse(buffer.WrittenMemory);
        return doc.RootElement.Clone();
    }

    private static JsonElement ParseClonedObject(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }
}
