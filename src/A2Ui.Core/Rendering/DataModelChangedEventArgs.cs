using System.Text.Json;

namespace Blazejewicz.A2Ui.Core.Rendering;

/// <summary>
/// Event arguments describing a client-side data model mutation triggered by two-way input binding.
/// </summary>
public sealed class DataModelChangedEventArgs : EventArgs
{
    /// <summary>Gets the identifier of the surface whose data model changed.</summary>
    public required string SurfaceId { get; init; }

    /// <summary>Gets the normalized RFC 6901 JSON Pointer path that was mutated.</summary>
    public required string Path { get; init; }

    /// <summary>
    /// Gets the new JSON value written at <see cref="Path"/>, or <see langword="null"/> when the path was deleted.
    /// </summary>
    public JsonElement? Value { get; init; }

    /// <summary>Gets the optional identifier of the component that originated the mutation, if available.</summary>
    public string? ComponentId { get; init; }
}
