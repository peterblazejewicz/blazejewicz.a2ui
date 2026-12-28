using System.Buffers.Text;
using System.Text;
using System.Text.Json;

namespace Blazejewicz.A2Ui.Gallery.Shared.Payloads;

/// <summary>Failure category for <see cref="GalleryPayloadCodec.Decode"/>.</summary>
public enum GalleryPayloadError
{
    None = 0,
    EmptyPayload,
    InvalidBase64Url,
    ExceedsMaxSize,
    InvalidJson,
}

/// <summary>Structured outcome of decoding a shareable <c>#payload=&lt;base64url&gt;</c> link.</summary>
public sealed record GalleryPayloadDecodeResult(
    bool IsSuccess,
    string? PayloadJson,
    GalleryPayloadError Error,
    string? ErrorMessage
)
{
    public static GalleryPayloadDecodeResult Success(string payloadJson) =>
        new(true, payloadJson, GalleryPayloadError.None, null);

    public static GalleryPayloadDecodeResult Failure(GalleryPayloadError error, string message) =>
        new(false, null, error, message);
}

/// <summary>
/// Encodes and decodes shareable <c>#payload=&lt;base64url&gt;</c> A2UI payloads using unpadded
/// RFC 4648 §5 base64url with a shared 64 KiB decoded UTF-8 byte cap.
/// </summary>
public static class GalleryPayloadCodec
{
    /// <summary>Maximum allowed decoded UTF-8 payload size (64 KiB).</summary>
    public const int MaxDecodedBytes = 65_536;

    /// <summary>URL hash fragment key prefix for shareable payloads.</summary>
    public const string FragmentPrefix = "#payload=";

    /// <summary>Default published playground URL used when copying shareable links from desktop.</summary>
    public const string DefaultPlaygroundUrl = "https://peterblazejewicz.github.io/blazejewicz.a2ui/playground/";

    private static readonly UTF8Encoding s_strictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>Encodes UTF-8 JSON text as an unpadded base64url token.</summary>
    public static string Encode(string payloadJson)
    {
        ArgumentNullException.ThrowIfNull(payloadJson);
        byte[] bytes = s_strictUtf8.GetBytes(payloadJson);
        if (bytes.Length > MaxDecodedBytes)
        {
            throw new ArgumentException($"Payload exceeds maximum size of {MaxDecodedBytes} bytes.", nameof(payloadJson));
        }

        return Base64Url.EncodeToString(bytes);
    }

    /// <summary>Builds a full shareable URL with the encoded <c>#payload=</c> fragment.</summary>
    public static string BuildPlaygroundUrl(string payloadJson, string? baseUrl = null)
    {
        string targetBase = string.IsNullOrWhiteSpace(baseUrl) ? DefaultPlaygroundUrl : baseUrl;
        return $"{targetBase}{FragmentPrefix}{Encode(payloadJson)}";
    }

    /// <summary>
    /// Decodes a full URL containing <c>#payload=...</c>, a bare <c>#payload=...</c> fragment,
    /// or a raw base64url token into validated JSON text.
    /// </summary>
    public static GalleryPayloadDecodeResult Decode(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return GalleryPayloadDecodeResult.Failure(GalleryPayloadError.EmptyPayload, "Payload link is empty.");
        }

        string token = ExtractToken(input.Trim());
        if (string.IsNullOrWhiteSpace(token))
        {
            return GalleryPayloadDecodeResult.Failure(GalleryPayloadError.EmptyPayload, "Payload fragment is empty.");
        }

        // Fast upper-bound rejection before allocating decoded buffer: unpadded base64url encodes 3 bytes into 4 chars.
        const int MaxBase64Length = (MaxDecodedBytes + 2) / 3 * 4;
        if (token.Length > MaxBase64Length)
        {
            return GalleryPayloadDecodeResult.Failure(
                GalleryPayloadError.ExceedsMaxSize,
                $"Payload exceeds the {MaxDecodedBytes:N0}-byte (64 KiB) decoded limit."
            );
        }

        byte[] decoded;
        try
        {
            decoded = Base64Url.DecodeFromChars(token);
        }
        catch (FormatException)
        {
            return GalleryPayloadDecodeResult.Failure(
                GalleryPayloadError.InvalidBase64Url,
                "Payload is not valid base64url data."
            );
        }

        if (decoded.Length == 0)
        {
            return GalleryPayloadDecodeResult.Failure(GalleryPayloadError.EmptyPayload, "Decoded payload is empty.");
        }

        if (decoded.Length > MaxDecodedBytes)
        {
            return GalleryPayloadDecodeResult.Failure(
                GalleryPayloadError.ExceedsMaxSize,
                $"Payload exceeds the {MaxDecodedBytes:N0}-byte (64 KiB) decoded limit."
            );
        }

        string json;
        try
        {
            json = s_strictUtf8.GetString(decoded);
        }
        catch (DecoderFallbackException)
        {
            return GalleryPayloadDecodeResult.Failure(
                GalleryPayloadError.InvalidBase64Url,
                "Decoded payload is not valid UTF-8 text."
            );
        }

        try
        {
            using var _ = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            return GalleryPayloadDecodeResult.Failure(
                GalleryPayloadError.InvalidJson,
                $"Decoded payload is not valid JSON: {ex.Message}"
            );
        }

        return GalleryPayloadDecodeResult.Success(json);
    }

    /// <summary>
    /// Parses a single JSON message object or a non-empty JSON array of message objects into raw JSON strings.
    /// </summary>
    public static bool TryParseMessages(string? rawJson, out IReadOnlyList<string> messages, out string? error)
    {
        List<string> parsed = [];
        messages = parsed;
        error = null;
        if (string.IsNullOrWhiteSpace(rawJson))
        {
            error = "JSON payload is empty.";
            return false;
        }

        try
        {
            using JsonDocument doc = JsonDocument.Parse(rawJson);
            if (doc.RootElement.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement el in doc.RootElement.EnumerateArray())
                {
                    parsed.Add(el.GetRawText());
                }
            }
            else if (doc.RootElement.ValueKind == JsonValueKind.Object)
            {
                parsed.Add(doc.RootElement.GetRawText());
            }
            else
            {
                error = "Expected a JSON object message or array of messages.";
                return false;
            }

            if (parsed.Count == 0)
            {
                error = "JSON array contains no messages.";
                return false;
            }

            return true;
        }
        catch (JsonException ex)
        {
            error = $"Invalid JSON: {ex.Message}";
            return false;
        }
    }

    private static string ExtractToken(string trimmed)
    {
        int markerIndex = trimmed.IndexOf(FragmentPrefix, StringComparison.OrdinalIgnoreCase);
        if (markerIndex >= 0)
        {
            string rest = trimmed[(markerIndex + FragmentPrefix.Length)..];
            int ampIndex = rest.IndexOf('&');
            return ampIndex >= 0 ? rest[..ampIndex] : rest;
        }

        return trimmed;
    }
}
