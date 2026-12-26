using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;
using Blazejewicz.A2Ui.Core;

namespace Blazejewicz.A2Ui.Avalonia.Tests.E2E;

/// <summary>
/// Deterministic <see cref="HttpMessageHandler"/> that serves A2A JSON-RPC or chunked AG-UI SSE
/// responses and records every outbound HTTP request body for assertion.
/// </summary>
internal sealed class FakeAgentHttpHandler(
    Func<HttpRequestMessage, int, CancellationToken, Task<HttpResponseMessage>> responder
) : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, int, CancellationToken, Task<HttpResponseMessage>> _responder = responder;
    private readonly Lock _lock = new();
    private readonly List<string> _recordedBodies = [];
    private int _requestCount;

    /// <summary>
    /// Gets a snapshot of every outbound HTTP request body observed by this handler in arrival order.
    /// </summary>
    public IReadOnlyList<string> RecordedBodies
    {
        get
        {
            lock (this._lock)
            {
                return [.. this._recordedBodies];
            }
        }
    }

    /// <summary>
    /// Creates an HTTP 200 OK JSON-RPC response from raw JSON text.
    /// </summary>
    public static HttpResponseMessage JsonRpcResponse(string jsonRpcBody) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(jsonRpcBody, Encoding.UTF8, "application/json"),
        };

    /// <summary>
    /// Creates an HTTP 200 OK A2A JSON-RPC task response embedding the supplied A2UI JSON messages
    /// as <c>application/a2ui+json</c> data parts.
    /// </summary>
    public static HttpResponseMessage A2UiJsonRpcTaskResponse(string contextId, params string[] a2uiMessages)
    {
        var parts = new JsonArray();
        foreach (string message in a2uiMessages)
        {
            parts.Add(
                new JsonObject
                {
                    ["kind"] = "data",
                    ["metadata"] = new JsonObject
                    {
                        ["mimeType"] = A2UiProtocol.MimeType,
                    },
                    ["data"] = JsonNode.Parse(message),
                }
            );
        }

        var envelope = new JsonObject
        {
            ["jsonrpc"] = "2.0",
            ["id"] = "1",
            ["result"] = new JsonObject
            {
                ["id"] = $"task-{contextId}",
                ["contextId"] = contextId,
                ["status"] = new JsonObject
                {
                    ["state"] = "completed",
                    ["message"] = new JsonObject
                    {
                        ["role"] = "agent",
                        ["messageId"] = $"msg-{contextId}",
                        ["parts"] = parts,
                    },
                },
            },
        };

        return JsonRpcResponse(envelope.ToJsonString());
    }

    /// <summary>
    /// Creates an HTTP 200 OK chunked AG-UI SSE response emitting each JSON payload as a
    /// <c>data: {json}</c> event frame split across fixed-size byte chunks.
    /// </summary>
    public static HttpResponseMessage SseResponse(IReadOnlyList<string> eventJsonPayloads, int chunkSize = 24)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(chunkSize, 0);

        var builder = new StringBuilder();
        foreach (string payload in eventJsonPayloads)
        {
            builder.Append("data: ").Append(payload).Append("\n\n");
        }

        byte[] bytes = Encoding.UTF8.GetBytes(builder.ToString());
        var content = new ChunkedSseHttpContent(bytes, chunkSize);
        content.Headers.ContentType = new MediaTypeHeaderValue("text/event-stream")
        {
            CharSet = "utf-8",
        };

        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = content,
        };
    }

    /// <inheritdoc />
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        int callIndex = Interlocked.Increment(ref this._requestCount) - 1;
        string body = request.Content is null
            ? string.Empty
            : await request.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

        lock (this._lock)
        {
            this._recordedBodies.Add(body);
        }

        return await this._responder(request, callIndex, cancellationToken).ConfigureAwait(false);
    }

    private sealed class ChunkedSseHttpContent(byte[] payload, int chunkSize) : HttpContent
    {
        private readonly byte[] _payload = payload;
        private readonly int _chunkSize = chunkSize;

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
            this.WriteChunksAsync(stream, CancellationToken.None);

        protected override Task SerializeToStreamAsync(
            Stream stream,
            TransportContext? context,
            CancellationToken cancellationToken
        ) => this.WriteChunksAsync(stream, cancellationToken);

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }

        private async Task WriteChunksAsync(Stream stream, CancellationToken cancellationToken)
        {
            for (int offset = 0; offset < this._payload.Length; offset += this._chunkSize)
            {
                int count = Math.Min(this._chunkSize, this._payload.Length - offset);
                await stream
                    .WriteAsync(this._payload.AsMemory(offset, count), cancellationToken)
                    .ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }
        }
    }
}
