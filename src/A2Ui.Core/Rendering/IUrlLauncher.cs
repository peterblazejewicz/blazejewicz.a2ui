namespace Blazejewicz.A2Ui.Core.Rendering;

/// <summary>
/// Abstraction for asynchronously opening validated URLs on behalf of the renderer and <c>openUrl</c> function.
/// </summary>
public interface IUrlLauncher
{
    /// <summary>
    /// Opens the specified validated absolute URL.
    /// </summary>
    /// <param name="url">The validated absolute URL to open (scheme is guaranteed to be http, https, mailto, or tel).</param>
    /// <param name="hasUserActivation">Whether the open request originated from an active user gesture.</param>
    /// <param name="cancellationToken">Cancellation token for the open operation.</param>
    /// <returns>A <see cref="ValueTask"/> representing the asynchronous open operation.</returns>
    ValueTask OpenAsync(Uri url, bool hasUserActivation, CancellationToken cancellationToken = default);
}
