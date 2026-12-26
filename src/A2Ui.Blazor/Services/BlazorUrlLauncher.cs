using System.Collections.Frozen;
using Blazejewicz.A2Ui.Core.Rendering;
using Microsoft.JSInterop;

namespace Blazejewicz.A2Ui.Blazor.Services;

/// <summary>
/// Blazor <see cref="IUrlLauncher"/> implementation that validates user activation, URI scheme,
/// and <see cref="MediaUrlPolicy"/> before opening URLs via the ES module interop helper.
/// </summary>
/// <param name="jsRuntime">The Blazor JavaScript runtime used to lazily import the interop module.</param>
/// <param name="mediaUrlPolicy">
/// Optional URL security policy override. When <see langword="null"/>, a default policy allowing
/// <c>http</c>, <c>https</c>, <c>mailto</c>, and <c>tel</c> schemes is enforced.
/// </param>
public sealed class BlazorUrlLauncher(IJSRuntime jsRuntime, MediaUrlPolicy? mediaUrlPolicy = null)
    : IUrlLauncher,
        IAsyncDisposable
{
    /// <summary>Relative static web asset path for the standalone A2UI interop ES module.</summary>
    internal const string ModulePath = "./_content/Blazejewicz.A2Ui.Blazor/js/a2ui-interop.js";

    private const string OpenUrlMethod = "openUrl";

    private static readonly FrozenSet<string> s_allowedSchemes = FrozenSet.ToFrozenSet(
        ["http", "https", "mailto", "tel"],
        StringComparer.OrdinalIgnoreCase
    );

    private static readonly MediaUrlPolicy s_defaultPolicy = new(s_allowedSchemes);

    private readonly IJSRuntime _jsRuntime = jsRuntime ?? throw new ArgumentNullException(nameof(jsRuntime));
    private readonly MediaUrlPolicy _mediaUrlPolicy = mediaUrlPolicy ?? s_defaultPolicy;
    private IJSObjectReference? _module;

    /// <inheritdoc />
    public async ValueTask OpenAsync(Uri url, bool hasUserActivation, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(url);

        if (!hasUserActivation || !url.IsAbsoluteUri)
        {
            return;
        }

        if (!s_allowedSchemes.Contains(url.Scheme))
        {
            return;
        }

        if (!this._mediaUrlPolicy.IsAllowed(url.AbsoluteUri, out Uri? safeUri))
        {
            return;
        }

        try
        {
            IJSObjectReference module = await this.GetModuleAsync(cancellationToken).ConfigureAwait(false);
            await module.InvokeVoidAsync(OpenUrlMethod, cancellationToken, safeUri.AbsoluteUri).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is InvalidOperationException or JSDisconnectedException)
        {
            // Safe no-op during Static SSR prerendering or after Blazor Server circuit disconnect.
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        IJSObjectReference? module = this._module;
        this._module = null;
        if (module is null)
        {
            return;
        }

        try
        {
            await module.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is InvalidOperationException or JSDisconnectedException)
        {
            // Circuit already disconnected or runtime unavailable during disposal.
        }
    }

    private async ValueTask<IJSObjectReference> GetModuleAsync(CancellationToken cancellationToken) =>
        this._module ??= await this._jsRuntime
            .InvokeAsync<IJSObjectReference>("import", cancellationToken, ModulePath)
            .ConfigureAwait(false);
}
