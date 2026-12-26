namespace Blazejewicz.A2Ui.Core.Surfaces;

/// <summary>Event arguments for the <see cref="SurfaceManager.SurfaceCreated"/> event.</summary>
/// <param name="surface">The newly created surface.</param>
public sealed class SurfaceCreatedEventArgs(Surface surface) : EventArgs
{
    /// <summary>Gets the newly created surface.</summary>
    public Surface Surface { get; } = surface;
}
