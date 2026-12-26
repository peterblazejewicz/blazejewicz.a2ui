using Blazejewicz.A2Ui.Core.Components;

namespace Blazejewicz.A2Ui.Core.Surfaces;

/// <summary>Event arguments for the <see cref="SurfaceManager.ComponentsUpdated"/> event.</summary>
/// <param name="surface">The surface whose components were updated.</param>
/// <param name="updated">The components that were added or replaced.</param>
public sealed class ComponentsUpdatedEventArgs(Surface surface, IReadOnlyList<A2UiComponent> updated) : EventArgs
{
    /// <summary>Gets the surface whose components were updated.</summary>
    public Surface Surface { get; } = surface;

    /// <summary>Gets the components that were added or replaced.</summary>
    public IReadOnlyList<A2UiComponent> Updated { get; } = updated;
}
