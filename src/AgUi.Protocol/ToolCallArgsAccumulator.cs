using System.Diagnostics;
using System.Text;
using AGUI.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Blazejewicz.AgUi.Protocol;

/// <summary>
/// Accumulates TOOL_CALL_ARGS delta strings per toolCallId.
/// Call <see cref="TryComplete"/> or <see cref="Complete"/> after TOOL_CALL_END to get final JSON.
/// </summary>
/// <remarks>
/// Not thread-safe. Mutate from a single writer or synchronize externally.
/// </remarks>
/// <param name="logger">Optional logger for accumulation diagnostics.</param>
public sealed class ToolCallArgsAccumulator(ILogger<ToolCallArgsAccumulator>? logger = null)
{
    /// <summary>
    /// Default maximum number of accumulated UTF-8 bytes allowed per tool call (1 MiB).
    /// </summary>
    public const int DefaultMaxBufferBytes = 1_048_576;

    private readonly Dictionary<string, BufferEntry> _buffers = [];
    private readonly ILogger _logger = logger ?? NullLogger<ToolCallArgsAccumulator>.Instance;

    /// <summary>
    /// Gets the maximum number of accumulated UTF-8 bytes allowed per tool call before
    /// <see cref="OnArgs"/> throws <see cref="InvalidOperationException"/>.
    /// Defaults to <see cref="DefaultMaxBufferBytes"/> (1 MiB).
    /// </summary>
    public int MaxBufferBytes
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            field = value;
        }
    } = DefaultMaxBufferBytes;

    /// <summary>Appends a TOOL_CALL_ARGS delta to the buffer for its tool call.</summary>
    /// <param name="args">The tool call args event containing the delta fragment.</param>
    public void OnArgs(ToolCallArgsEvent args)
    {
        ArgumentNullException.ThrowIfNull(args);

        string? toolCallId = args.ToolCallId;
        ArgumentException.ThrowIfNullOrEmpty(toolCallId);

        string delta = args.Delta ?? string.Empty;
        int deltaBytes = Encoding.UTF8.GetByteCount(delta);

        if (this._buffers.TryGetValue(toolCallId, out BufferEntry? entry))
        {
            long nextByteCount = (long)entry.ByteCount + deltaBytes;
            if (nextByteCount > this.MaxBufferBytes)
            {
                throw CreateBufferLimitException(toolCallId, this.MaxBufferBytes);
            }

            entry.Builder.Append(delta);
            entry.ByteCount = (int)nextByteCount;
            ToolCallArgsAccumulatorLog.AccumulateProgress(
                this._logger,
                toolCallId,
                delta.Length,
                entry.Builder.Length
            );
            return;
        }

        if (deltaBytes > this.MaxBufferBytes)
        {
            throw CreateBufferLimitException(toolCallId, this.MaxBufferBytes);
        }

        ToolCallArgsAccumulatorLog.AccumulateStarted(this._logger, toolCallId);
        var builder = new StringBuilder(delta);
        this._buffers[toolCallId] = new BufferEntry(builder, deltaBytes);
        ToolCallArgsAccumulatorLog.AccumulateProgress(this._logger, toolCallId, delta.Length, builder.Length);
    }

    /// <summary>
    /// Removes the buffered JSON argument string for the specified tool call if present.
    /// </summary>
    /// <param name="toolCallId">The non-empty tool call identifier to complete.</param>
    /// <param name="args">
    /// When this method returns <see langword="true"/>, the accumulated argument string;
    /// otherwise, <see cref="string.Empty"/>.
    /// </param>
    /// <returns>
    /// <see langword="true"/> if buffered arguments existed for <paramref name="toolCallId"/>;
    /// otherwise, <see langword="false"/>.
    /// </returns>
    public bool TryComplete(string toolCallId, out string args)
    {
        ArgumentException.ThrowIfNullOrEmpty(toolCallId);

        using var activity = Diagnostics.Source.StartActivity("ToolCallArgs.Complete", ActivityKind.Internal);
        activity?.SetTag("a2ui.tool_call_id", toolCallId);

        if (this._buffers.Remove(toolCallId, out BufferEntry? entry))
        {
            args = entry.Builder.ToString();
            activity?.SetTag("a2ui.total_length", args.Length);
            ToolCallArgsAccumulatorLog.AccumulateCompleted(this._logger, toolCallId, args.Length);
            return true;
        }

        args = string.Empty;
        activity?.SetTag("a2ui.total_length", 0);
        return false;
    }

    /// <summary>Returns the complete JSON string and removes it from the buffer.</summary>
    /// <param name="toolCallId">The non-empty tool call identifier to complete.</param>
    /// <returns>The accumulated argument string, or <see cref="string.Empty"/> if none was buffered.</returns>
    public string Complete(string toolCallId) => this.TryComplete(toolCallId, out string args) ? args : string.Empty;

    /// <summary>Returns whether there are buffered argument fragments for the given tool call.</summary>
    /// <param name="toolCallId">The non-empty tool call identifier to check.</param>
    /// <returns><see langword="true"/> if fragments are pending for the tool call.</returns>
    public bool HasPending(string toolCallId)
    {
        ArgumentException.ThrowIfNullOrEmpty(toolCallId);
        return this._buffers.ContainsKey(toolCallId);
    }

    /// <summary>Clears all pending buffers, logging any orphaned (never-completed) entries.</summary>
    public void Clear()
    {
        foreach (var kvp in this._buffers)
        {
            ToolCallArgsAccumulatorLog.AccumulateOrphaned(this._logger, kvp.Key, kvp.Value.Builder.Length);
        }
        this._buffers.Clear();
    }

    private static InvalidOperationException CreateBufferLimitException(string toolCallId, int maxBufferBytes)
    {
        return new InvalidOperationException(
            $"Accumulated arguments for tool call '{toolCallId}' exceed the maximum buffer size of {maxBufferBytes} bytes."
        );
    }

    private sealed class BufferEntry(StringBuilder builder, int byteCount)
    {
        public StringBuilder Builder { get; } = builder;
        public int ByteCount { get; set; } = byteCount;
    }
}
