using System.Collections.Frozen;
using Blazejewicz.A2Ui.Core.Rendering;
using Microsoft.JSInterop;

namespace Blazejewicz.A2Ui.Blazor.Services;

/// <summary>
/// Default Blazor <see cref="IUrlLauncher"/> implementation that validates user activation, URI scheme,
/// and <see cref="MediaUrlPolicy"/> before invoking browser <c>window.open</c> via the ES module
/// interop helper. Blazor Hybrid hosts (MAUI, WPF, WinForms) can override this behavior by registering
/// a custom <see cref="IUrlLauncher"/> before calling
/// <see cref="Microsoft.Extensions.DependencyInjection.A2UiBlazorServiceCollectionExtensions.AddA2UiBlazor"/>.
/// </summary>
public sealed class BlazorUrlLauncher : IUrlLauncher, IAsyncDisposable
{
    private static readonly FrozenSet<string> s_allowedSchemes = FrozenSet.ToFrozenSet(
        ["http", "https", "mailto", "tel"],
        StringComparer.OrdinalIgnoreCase
    );

    private static readonly MediaUrlPolicy s_defaultPolicy = new(s_allowedSchemes);

    private readonly A2UiJsInterop _interop;
    private readonly MediaUrlPolicy _mediaUrlPolicy;
    private readonly bool _ownsInterop;

    /// <summary>
    /// Initializes a new instance of <see cref="BlazorUrlLauncher"/>.
    /// </summary>
    /// <param name="jsRuntime">The Blazor JavaScript runtime used to lazily import the interop module.</param>
    /// <param name="mediaUrlPolicy">
    /// Optional URL security policy override. When <see langword="null"/>, a default policy allowing
    /// <c>http</c>, <c>https</c>, <c>mailto</c>, and <c>tel</c> schemes is enforced.
    /// </param>
    public BlazorUrlLauncher(IJSRuntime jsRuntime, MediaUrlPolicy? mediaUrlPolicy = null)
        : this(new A2UiJsInterop(jsRuntime), mediaUrlPolicy, ownsInterop: true)
    {
    }

    internal BlazorUrlLauncher(A2UiJsInterop interop, MediaUrlPolicy? mediaUrlPolicy = null)
        : this(interop, mediaUrlPolicy, ownsInterop: false)
    {
    }

    private BlazorUrlLauncher(A2UiJsInterop interop, MediaUrlPolicy? mediaUrlPolicy, bool ownsInterop)
    {
        this._interop = interop ?? throw new ArgumentNullException(nameof(interop));
        this._mediaUrlPolicy = mediaUrlPolicy ?? s_defaultPolicy;
        this._ownsInterop = ownsInterop;
    }

    /// <inheritdoc />
    public ValueTask OpenAsync(Uri url, bool hasUserActivation, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(url);

        if (!hasUserActivation || !url.IsAbsoluteUri)
        {
            return ValueTask.CompletedTask;
        }

        if (!s_allowedSchemes.Contains(url.Scheme))
        {
            return ValueTask.CompletedTask;
        }

        if (!this._mediaUrlPolicy.IsAllowed(url.AbsoluteUri, out Uri? safeUri))
        {
            return ValueTask.CompletedTask;
        }

        return this._interop.OpenUrlAsync(safeUri.AbsoluteUri, cancellationToken);
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync() =>
        this._ownsInterop ? this._interop.DisposeAsync() : ValueTask.CompletedTask;
}
