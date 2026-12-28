namespace Blazejewicz.A2Ui.Core.Surfaces;

/// <summary>
/// Options controlling <see cref="SurfaceManager"/> behavior when incoming A2UI messages
/// violate spec-MUST constraints.
/// </summary>
public sealed class SurfaceManagerOptions
{
    /// <summary>
    /// Controls how <see cref="SurfaceManager"/> handles validation and operational errors.
    /// Defaults to <see cref="A2UiErrorHandlingMode.ThrowOnError"/>.
    /// </summary>
    public A2UiErrorHandlingMode ErrorHandlingMode { get; set; } = A2UiErrorHandlingMode.ThrowOnError;

    /// <summary>
    /// Controls whether strict v1.0 schema checks are enforced by the version adapter
    /// (for example, rejecting <c>createSurface.theme</c>). Defaults to <see langword="true"/>.
    /// When <see langword="false"/>, <c>createSurface.theme</c> is dropped instead of rejected.
    /// Orthogonal to <see cref="ErrorHandlingMode"/>.
    /// </summary>
    public bool StrictMode { get; set; } = true;

    /// <summary>
    /// Optional set of registered catalog identifiers. When non-null, <c>createSurface</c>
    /// validates that its <c>catalogId</c> is present in this set and fails with
    /// <c>CATALOG_NOT_FOUND</c> otherwise.
    /// </summary>
    public IReadOnlySet<string>? RegisteredCatalogIds { get; set; }
}
