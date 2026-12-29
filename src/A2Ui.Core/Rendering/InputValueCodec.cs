using System.Globalization;
using System.Text.Json;
using Blazejewicz.A2Ui.Core.Surfaces;

namespace Blazejewicz.A2Ui.Core.Rendering;

/// <summary>
/// AOT-safe codec for encoding and decoding input control values to and from <see cref="JsonElement"/>
/// using <see cref="A2UiJsonSerializerContext"/>, and formatting input values for display.
/// </summary>
public static class InputValueCodec
{
    /// <summary>
    /// Serializes a <see cref="double"/> to a <see cref="JsonElement"/>, writing finite integral values
    /// within <see cref="long"/> range as JSON integers and other values as JSON floating-point numbers.
    /// </summary>
    /// <param name="value">The numeric value to serialize.</param>
    /// <returns>The serialized JSON number element.</returns>
    public static JsonElement SerializeNumber(double value)
    {
        return DataModel.SerializeNumberToElement(value);
    }

    /// <summary>
    /// Formats a numeric slider value for display using the invariant culture, rounding finite values
    /// below <c>1e15</c> in magnitude to at most two fractional digits without trailing zeros,
    /// normalizing negative zero to <c>"0"</c>, and using <c>"G"</c> notation otherwise.
    /// </summary>
    /// <param name="value">The numeric slider value to format.</param>
    /// <returns>The formatted display string.</returns>
    public static string FormatSliderValue(double value)
    {
        if (!double.IsFinite(value) || Math.Abs(value) >= 1e15)
        {
            return value.ToString("G", CultureInfo.InvariantCulture);
        }

        double rounded = Math.Round(value, 2, MidpointRounding.AwayFromZero);
        return (rounded == 0 ? 0 : rounded).ToString("0.##", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Encodes a nullable string as a JSON string element, or <see langword="null"/> when <paramref name="value"/> is <see langword="null"/>.
    /// </summary>
    /// <param name="value">The string value to encode.</param>
    /// <returns>A JSON string element, or <see langword="null"/>.</returns>
    public static JsonElement? EncodeString(string? value)
    {
        return value is null
            ? null
            : JsonSerializer.SerializeToElement(value, A2UiJsonSerializerContext.Default.String);
    }

    /// <summary>
    /// Encodes a boolean as a JSON boolean element.
    /// </summary>
    /// <param name="value">The boolean value to encode.</param>
    /// <returns>The serialized JSON boolean element.</returns>
    public static JsonElement EncodeBoolean(bool value)
    {
        return JsonSerializer.SerializeToElement(value, A2UiJsonSerializerContext.Default.Boolean);
    }

    /// <summary>
    /// Encodes a <see cref="double"/> as a JSON number element.
    /// </summary>
    /// <param name="value">The numeric value to encode.</param>
    /// <returns>The serialized JSON number element.</returns>
    public static JsonElement EncodeNumber(double value)
    {
        return SerializeNumber(value);
    }

    /// <summary>
    /// Encodes a sequence of strings as a JSON array element.
    /// </summary>
    /// <param name="values">The string values to encode.</param>
    /// <returns>The serialized JSON array element.</returns>
    public static JsonElement EncodeStringArray(IReadOnlyList<string> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        return JsonSerializer.SerializeToElement(values, A2UiJsonSerializerContext.Default.IReadOnlyListString);
    }

    /// <summary>
    /// Attempts to decode a JSON string element.
    /// </summary>
    /// <param name="element">The optional JSON element to decode.</param>
    /// <param name="value">When this method returns <see langword="true"/>, the decoded string; otherwise, <see langword="null"/>.</param>
    /// <returns><see langword="true"/> if <paramref name="element"/> is a JSON string; otherwise, <see langword="false"/>.</returns>
    public static bool TryDecodeString(JsonElement? element, out string? value)
    {
        if (element is { ValueKind: JsonValueKind.String } el)
        {
            value = el.GetString();
            return true;
        }

        value = null;
        return false;
    }

    /// <summary>
    /// Attempts to decode a JSON boolean element.
    /// </summary>
    /// <param name="element">The optional JSON element to decode.</param>
    /// <param name="value">When this method returns <see langword="true"/>, the decoded boolean; otherwise, <see langword="false"/>.</param>
    /// <returns><see langword="true"/> if <paramref name="element"/> is a JSON boolean; otherwise, <see langword="false"/>.</returns>
    public static bool TryDecodeBoolean(JsonElement? element, out bool value)
    {
        if (element is { ValueKind: JsonValueKind.True or JsonValueKind.False } el)
        {
            value = el.ValueKind == JsonValueKind.True;
            return true;
        }

        value = false;
        return false;
    }

    /// <summary>
    /// Attempts to decode a finite JSON number element as a <see cref="double"/>.
    /// </summary>
    /// <param name="element">The optional JSON element to decode.</param>
    /// <param name="value">When this method returns <see langword="true"/>, the decoded finite number; otherwise, <c>0</c>.</param>
    /// <returns><see langword="true"/> if <paramref name="element"/> is a finite JSON number; otherwise, <see langword="false"/>.</returns>
    public static bool TryDecodeDouble(JsonElement? element, out double value)
    {
        if (element is { ValueKind: JsonValueKind.Number } el && el.TryGetDouble(out double parsed) && double.IsFinite(parsed))
        {
            value = parsed;
            return true;
        }

        value = 0;
        return false;
    }

    /// <summary>
    /// Attempts to decode a JSON array whose items are all strings.
    /// </summary>
    /// <param name="element">The optional JSON element to decode.</param>
    /// <param name="values">When this method returns <see langword="true"/>, the decoded string array; otherwise, an empty array.</param>
    /// <returns><see langword="true"/> if <paramref name="element"/> is a JSON array of strings; otherwise, <see langword="false"/>.</returns>
    public static bool TryDecodeStringArray(JsonElement? element, out string[] values)
    {
        if (element is not { ValueKind: JsonValueKind.Array } el)
        {
            values = [];
            return false;
        }

        int length = el.GetArrayLength();
        if (length == 0)
        {
            values = [];
            return true;
        }

        string[] result = new string[length];
        int index = 0;
        foreach (JsonElement item in el.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String)
            {
                values = [];
                return false;
            }

            result[index++] = item.GetString()!;
        }

        values = result;
        return true;
    }
}
