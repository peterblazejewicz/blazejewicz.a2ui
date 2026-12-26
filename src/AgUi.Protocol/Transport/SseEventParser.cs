using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using AGUI.Abstractions;
using Microsoft.Extensions.Logging;

namespace Blazejewicz.AgUi.Protocol.Transport;

/// <summary>
/// Parses AG-UI Server-Sent Events stream.
/// AG-UI uses ONLY the data: field; event: and id: fields are not used.
/// Each data: line contains one complete JSON event object.
/// </summary>
public static class SseEventParser
{
    private static readonly JsonSerializerOptions s_options = CreateOptions();
    private static readonly JsonTypeInfo<BaseEvent> s_baseEventTypeInfo = (JsonTypeInfo<BaseEvent>)
        s_options.GetTypeInfo(typeof(BaseEvent));

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            PropertyNameCaseInsensitive = true,
            AllowTrailingCommas = true,
            TypeInfoResolver = AGUIJsonUtilities.DefaultTypeInfoResolver,
        };
        options.MakeReadOnly();
        return options;
    }

    /// <summary>
    /// Parses an SSE stream, yielding deserialized <see cref="BaseEvent"/> instances.
    /// Malformed events are logged and skipped (resilient parser).
    /// </summary>
    /// <param name="sseStream">The SSE byte stream to read from.</param>
    /// <param name="logger">Optional logger for malformed-event warnings.</param>
    /// <param name="cancellationToken">Cancellation token to stop parsing.</param>
    /// <returns>An async sequence of parsed AG-UI events.</returns>
    public static async IAsyncEnumerable<BaseEvent> ParseAsync(
        Stream sseStream,
        ILogger? logger = null,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default
    )
    {
        using var reader = new StreamReader(sseStream, leaveOpen: true);

        while (!cancellationToken.IsCancellationRequested)
        {
            string? line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
            if (line is null)
            {
                break;
            }

            // SSE data line format: "data: {json}"
            if (!line.StartsWith("data:", StringComparison.Ordinal))
            {
                continue;
            }

            ReadOnlySpan<char> json = line.AsSpan(5).TrimStart();
            if (json.IsEmpty || json.SequenceEqual("[DONE]"))
            {
                continue;
            }

            BaseEvent? evt;
            try
            {
                evt = JsonSerializer.Deserialize(json, s_baseEventTypeInfo);
            }
            catch (Exception ex) when (ex is JsonException or AGUIUnknownEventTypeException)
            {
                // Malformed or unknown event — skip, do not throw (resilient parser)
                if (logger is not null)
                {
                    SseLog.MalformedEvent(logger, line, ex);
                }
                continue;
            }

            if (evt is not null)
            {
                yield return evt;
            }
        }
    }
}
