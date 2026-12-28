using System.Text.Json;

namespace Blazejewicz.A2Ui.Core.Components;

/// <summary>
/// Shared zero-reflection JSON read/write helpers used by <see cref="ComponentCodec"/> descriptors
/// and <see cref="A2UiComponentConverter"/>.
/// </summary>
internal static class ComponentCodecHelpers
{
    public static string? GetOptionalString(JsonElement root, string propertyName, string componentId)
    {
        if (!root.TryGetProperty(propertyName, out JsonElement prop) || prop.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (prop.ValueKind != JsonValueKind.String)
        {
            throw new JsonException(
                $"Component '{componentId}': Property '{propertyName}' must be a string, got {prop.ValueKind}."
            );
        }

        return prop.GetString();
    }

    public static double? GetOptionalDouble(JsonElement root, string propertyName, string componentId)
    {
        if (!root.TryGetProperty(propertyName, out JsonElement prop) || prop.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (prop.ValueKind != JsonValueKind.Number)
        {
            throw new JsonException(
                $"Component '{componentId}': Property '{propertyName}' must be a number, got {prop.ValueKind}."
            );
        }

        if (!prop.TryGetDouble(out double value) || !double.IsFinite(value))
        {
            throw new JsonException(
                $"Component '{componentId}': Property '{propertyName}' is not a valid finite double."
            );
        }

        return value;
    }

    public static bool? GetOptionalBoolean(JsonElement root, string propertyName, string componentId)
    {
        if (!root.TryGetProperty(propertyName, out JsonElement prop) || prop.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (prop.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            throw new JsonException(
                $"Component '{componentId}': Property '{propertyName}' must be a boolean, got {prop.ValueKind}."
            );
        }

        return prop.GetBoolean();
    }

    public static T? ReadOptional<T>(JsonElement root, string propertyName, JsonSerializerOptions options)
        where T : class
    {
        return root.TryGetProperty(propertyName, out JsonElement prop)
            ? prop.Deserialize(A2UiJsonUtilities.GetTypeInfo<T>(options))
            : null;
    }

    public static void WriteOptionalString(Utf8JsonWriter writer, string propertyName, string? value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            writer.WriteString(propertyName, value);
        }
    }

    public static void WriteOptionalBoolean(Utf8JsonWriter writer, string propertyName, bool? value)
    {
        if (value.HasValue)
        {
            writer.WriteBoolean(propertyName, value.Value);
        }
    }

    public static void WriteOptional<T>(
        Utf8JsonWriter writer,
        string propertyName,
        T? value,
        JsonSerializerOptions options
    )
        where T : class
    {
        if (value is not null)
        {
            writer.WritePropertyName(propertyName);
            JsonSerializer.Serialize(writer, value, A2UiJsonUtilities.GetTypeInfo<T>(options));
        }
    }
}
