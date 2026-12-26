namespace Blazejewicz.A2Ui.Core.Surfaces;

/// <summary>Event arguments for the <see cref="SurfaceManager.SurfaceDeleted"/> event.</summary>
/// <param name="surface">The deleted surface.</param>
public sealed class SurfaceDeletedEventArgs(Surface surface) : EventArgs
{
    /// <summary>Gets the deleted surface.</summary>
    public Surface Surface { get; } = surface;
}
