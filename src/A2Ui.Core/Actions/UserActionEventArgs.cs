using System.Collections.Frozen;
using System.Text.Json;

namespace Blazejewicz.A2Ui.Core.Actions;

/// <summary>
/// Event arguments describing a user-initiated action emitted by a rendered A2UI component.
/// </summary>
public sealed class UserActionEventArgs : EventArgs
{
    /// <summary>
    /// Gets the identifier of the surface where the action originated.
    /// </summary>
    public required string SurfaceId { get; init; }

    /// <summary>
    /// Gets the identifier of the component that triggered the action.
    /// </summary>
    public required string ComponentId { get; init; }

    /// <summary>
    /// Gets the action event name defined by the component's <c>action.event.name</c>.
    /// </summary>
    public required string ActionName { get; init; }

    /// <summary>
    /// Gets the resolved key-value context dictionary sent with the action.
    /// </summary>
    public IReadOnlyDictionary<string, JsonElement> Context { get; init; } = FrozenDictionary<string, JsonElement>.Empty;

    /// <summary>
    /// Gets the optional catalog identifier owning the source component when it differs from the surface default catalog.
    /// </summary>
    public string? CatalogId { get; init; }

    /// <summary>
    /// Gets the optional resolved human-readable description of the user action (A2UI v1.0).
    /// </summary>
    public string? UserMessage { get; init; }
}
