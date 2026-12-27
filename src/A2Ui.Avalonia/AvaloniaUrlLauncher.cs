using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using Blazejewicz.A2Ui.Core.Rendering;

namespace Blazejewicz.A2Ui.Avalonia;

/// <summary>
/// Default cross-platform <see cref="IUrlLauncher"/> implementation backed by
/// Avalonia's <see cref="TopLevel.Launcher"/> (works on desktop and <c>Avalonia.Browser</c> WASM).
/// Enforces allowed schemes (<c>http</c>, <c>https</c>, <c>mailto</c>, <c>tel</c>) and rejects embedded userinfo.
/// </summary>
public sealed class AvaloniaUrlLauncher : IUrlLauncher
{
    /// <summary>Gets the shared default <see cref="AvaloniaUrlLauncher"/> instance.</summary>
    public static AvaloniaUrlLauncher Instance { get; } = new();

    /// <inheritdoc />
    public async ValueTask OpenAsync(Uri url, bool hasUserActivation, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(url);
        if (!hasUserActivation || !IsAllowedLaunchUri(url))
        {
            return;
        }

        cancellationToken.ThrowIfCancellationRequested();

        if (Dispatcher.UIThread.CheckAccess())
        {
            await LaunchOnUiThreadAsync(url).ConfigureAwait(false);
            return;
        }

        await Dispatcher.UIThread.InvokeAsync(() => LaunchOnUiThreadAsync(url)).ConfigureAwait(false);
    }

    private static async Task LaunchOnUiThreadAsync(Uri url)
    {
        TopLevel? topLevel = ResolveActiveTopLevel();
        if (topLevel?.Launcher is not { } launcher)
        {
            return;
        }

        _ = await launcher.LaunchUriAsync(url).ConfigureAwait(false);
    }

    private static TopLevel? ResolveActiveTopLevel()
    {
        IApplicationLifetime? lifetime = Application.Current?.ApplicationLifetime;
        return lifetime switch
        {
            IClassicDesktopStyleApplicationLifetime desktop =>
                TopLevel.GetTopLevel(desktop.Windows.FirstOrDefault(static w => w.IsActive) ?? desktop.MainWindow),
            ISingleViewApplicationLifetime singleView =>
                TopLevel.GetTopLevel(singleView.MainView),
            _ => null,
        };
    }

    private static bool IsAllowedLaunchUri(Uri uri)
    {
        if (!uri.IsAbsoluteUri || MediaUrlPolicy.ContainsControlCharacters(uri.OriginalString))
        {
            return false;
        }

        string scheme = uri.Scheme.ToLowerInvariant();
        if (scheme is not ("https" or "http" or "mailto" or "tel"))
        {
            return false;
        }

        if (scheme is "http" or "https" && MediaUrlPolicy.HasUserInfo(uri))
        {
            return false;
        }

        return true;
    }
}
