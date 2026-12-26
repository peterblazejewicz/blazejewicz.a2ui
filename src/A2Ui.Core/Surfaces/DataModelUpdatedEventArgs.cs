namespace Blazejewicz.A2Ui.Core.Surfaces;

/// <summary>Event arguments for the <see cref="SurfaceManager.DataModelUpdated"/> event.</summary>
/// <param name="surface">The surface whose data model was updated.</param>
/// <param name="path">
/// The targeted RFC 6901 JSON Pointer that was updated, or <see langword="null"/> for a root snapshot replacement.
/// </param>
public sealed class DataModelUpdatedEventArgs(Surface surface, string? path = null) : EventArgs
{
    /// <summary>Gets the surface whose data model was updated.</summary>
    public Surface Surface { get; } = surface;

    /// <summary>
    /// Gets the targeted RFC 6901 JSON Pointer that was updated, or <see langword="null"/> when the update
    /// represents a root snapshot replacement.
    /// </summary>
    public string? Path { get; } = path;
}
