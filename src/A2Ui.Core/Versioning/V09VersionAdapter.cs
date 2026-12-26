using System.Text.Json;
using Blazejewicz.A2Ui.Core.Messages;

namespace Blazejewicz.A2Ui.Core.Versioning;

/// <summary>
/// Version adapter for A2UI v0.9 and v0.9.1 protocol payloads.
/// </summary>
public sealed class V09VersionAdapter : IVersionAdapter
{
    /// <inheritdoc />
    public string Version => A2UiProtocol.LatestV09;

    /// <inheritdoc />
    public A2UiOperation Adapt(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return this.Adapt(doc.RootElement);
    }

    /// <inheritdoc />
    public A2UiOperation Adapt(JsonElement root)
    {
        var message =
            JsonSerializer.Deserialize(root, A2UiJsonUtilities.V09Context.A2UiMessage)
            ?? throw new A2UiMessageValidationException("Failed to deserialize A2UiMessage from JSON.");

        return this.Adapt(message);
    }

    /// <summary>
    /// Adapts an incoming <see cref="A2UiMessage"/> instance into a version-neutral <see cref="A2UiOperation"/>.
    /// </summary>
    /// <param name="message">The v0.9/v0.9.1 message to adapt.</param>
    /// <returns>The adapted operation.</returns>
    public A2UiOperation Adapt(A2UiMessage message)
    {
        message.Validate();
        A2UiProtocolVersion version =
            message.Version == A2UiProtocol.Version09 ? A2UiProtocolVersion.V09 : A2UiProtocolVersion.V091;

        if (message.CreateSurface is { } cs)
        {
            if (string.IsNullOrEmpty(cs.CatalogId))
            {
                throw new A2UiMessageValidationException("createSurface requires 'catalogId' in v0.9/v0.9.1.");
            }

            return new A2UiOperation.CreateSurface
            {
                SurfaceId = cs.SurfaceId,
                CatalogId = cs.CatalogId,
                Theme = cs.Theme?.Clone(),
                SendDataModel = cs.SendDataModel ?? false,
                Components = cs.Components,
                DataModel = cs.DataModel?.Clone(),
                Metadata = cs.Metadata,
                EnforceUniqueness = false,
                Version = version,
            };
        }

        if (message.DeleteSurface is { } ds)
        {
            return new A2UiOperation.DeleteSurface { SurfaceId = ds.SurfaceId, Version = version };
        }

        if (message.UpdateComponents is { } uc)
        {
            return new A2UiOperation.UpdateComponents
            {
                SurfaceId = uc.SurfaceId,
                Components = uc.Components,
                Version = version,
            };
        }

        if (message.UpdateDataModel is { } ud)
        {
            return new A2UiOperation.UpdateDataModel
            {
                SurfaceId = ud.SurfaceId,
                Path = ud.Path,
                Value = ud.Value?.Clone(),
                DeleteOnNull = false,
                Version = version,
            };
        }

        throw new A2UiMessageValidationException("No valid operation found in A2UiMessage.");
    }

    /// <inheritdoc />
    public InternalOperation AdaptAgentToRenderer(string json) => this.Adapt(json).ToLegacyOperation();

    /// <inheritdoc />
    public InternalOperation AdaptAgentToRenderer(JsonElement root) => this.Adapt(root).ToLegacyOperation();

    /// <summary>
    /// Adapts an incoming <see cref="A2UiMessage"/> instance into an internal operation.
    /// </summary>
    /// <param name="message">The v0.9/v0.9.1 message to adapt.</param>
    /// <returns>The adapted internal operation.</returns>
    public InternalOperation AdaptAgentToRenderer(A2UiMessage message) => this.Adapt(message).ToLegacyOperation();
}
