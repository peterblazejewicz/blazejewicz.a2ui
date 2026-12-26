using Blazejewicz.A2Ui.Core.Messages;

namespace Blazejewicz.A2Ui.Core.Rpc;

/// <summary>
/// Transport abstraction for sending outbound <see cref="RendererToAgentMessage"/> payloads from <see cref="RpcHandler"/>.
/// </summary>
public interface IRendererMessageTransport
{
    /// <summary>Sends an outbound message to the agent.</summary>
    /// <param name="message">The outbound message payload.</param>
    /// <param name="cancellationToken">Cancellation token for the send operation.</param>
    ValueTask SendAsync(RendererToAgentMessage message, CancellationToken cancellationToken = default);
}
