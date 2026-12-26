namespace Blazejewicz.A2Ui.Core.Surfaces;

/// <summary>Event arguments for the <see cref="SurfaceManager.DataModelUpdated"/> event.</summary>
/// <param name="surface">The surface whose data model was updated.</param>
public sealed class DataModelUpdatedEventArgs(Surface surface) : EventArgs
{
    /// <summary>Gets the surface whose data model was updated.</summary>
    public Surface Surface { get; } = surface;
}
