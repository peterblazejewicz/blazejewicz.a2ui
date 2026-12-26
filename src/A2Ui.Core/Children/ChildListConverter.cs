using System.Text.Json;
using System.Text.Json.Serialization;

namespace Blazejewicz.A2Ui.Core.Children;

internal sealed class ChildListConverter : JsonConverter<ChildList>
{
    public override ChildList? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return null;
        }

        if (reader.TokenType == JsonTokenType.StartArray)
        {
            List<string> ids = [];
            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.EndArray)
                {
                    return ChildList.FromIds([.. ids]);
                }

                if (reader.TokenType != JsonTokenType.String)
                {
                    throw new JsonException(
                        $"ChildList array entries must be JSON strings, got '{reader.TokenType}'."
                    );
                }

                string id = reader.GetString()
                    ?? throw new JsonException("ChildList array entries must be non-null JSON strings.");
                ids.Add(id);
            }

            throw new JsonException("ChildList array was not terminated with ']'.");
        }

        if (reader.TokenType == JsonTokenType.StartObject)
        {
            using JsonDocument doc = JsonDocument.ParseValue(ref reader);
            return ReadTemplate(doc.RootElement);
        }

        throw new JsonException(
            $"ChildList cannot be read from JSON token '{reader.TokenType}'. Expected an array of IDs or a template object."
        );
    }

    private static ChildList ReadTemplate(JsonElement root)
    {
        string? componentId = null;
        string? path = null;

        foreach (JsonProperty prop in root.EnumerateObject())
        {
            switch (prop.Name)
            {
                case "componentId":
                    if (componentId is not null)
                    {
                        throw new JsonException("ChildList template object contains duplicate 'componentId' property.");
                    }

                    componentId = ReadRequiredStringProperty(prop, "componentId");
                    break;

                case "path":
                    if (path is not null)
                    {
                        throw new JsonException("ChildList template object contains duplicate 'path' property.");
                    }

                    path = ReadRequiredStringProperty(prop, "path");
                    break;

                case "@path":
                    throw new JsonException("ChildList template object does not support '@path'; use 'path' instead.");

                default:
                    throw new JsonException(
                        $"ChildList template object contains unexpected property '{prop.Name}'. Only 'componentId' and 'path' are allowed."
                    );
            }
        }

        if (componentId is null || path is null)
        {
            throw new JsonException(
                "ChildList object must contain both 'componentId' and 'path' properties to describe a template."
            );
        }

        return ChildList.FromTemplate(componentId, path);
    }

    private static string ReadRequiredStringProperty(JsonProperty prop, string propertyName)
    {
        if (prop.Value.ValueKind != JsonValueKind.String)
        {
            throw new JsonException(
                $"ChildList template property '{propertyName}' must be a JSON string, got '{prop.Value.ValueKind}'."
            );
        }

        return prop.Value.GetString()
            ?? throw new JsonException($"ChildList template property '{propertyName}' must be a non-null JSON string.");
    }

    public override void Write(Utf8JsonWriter writer, ChildList value, JsonSerializerOptions options)
    {
        if (value.Template is not null)
        {
            JsonSerializer.Serialize(writer, value.Template, A2UiJsonUtilities.GetTypeInfo<ChildTemplate>(options));
        }
        else if (value.Ids is not null)
        {
            writer.WriteStartArray();
            foreach (var id in value.Ids)
            {
                writer.WriteStringValue(id);
            }

            writer.WriteEndArray();
        }
        else
        {
            writer.WriteStartArray();
            writer.WriteEndArray();
        }
    }
}
