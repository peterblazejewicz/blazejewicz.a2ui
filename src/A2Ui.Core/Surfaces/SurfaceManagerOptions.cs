namespace Blazejewicz.A2Ui.Core.Surfaces;

/// <summary>
/// Options controlling <see cref="SurfaceManager"/> behavior when incoming A2UI messages
/// violate spec-MUST constraints.
/// </summary>
public sealed class SurfaceManagerOptions
{
    private bool _strictMode = true;
    private bool _reportErrorsOnly;

    /// <summary>
    /// Controls how <see cref="SurfaceManager"/> handles validation and operational errors.
    /// Defaults to <see cref="A2UiErrorHandlingMode.ThrowOnError"/>.
    /// </summary>
    public A2UiErrorHandlingMode ErrorHandlingMode
    {
        get;
        set
        {
            field = value;
            this._reportErrorsOnly = value == A2UiErrorHandlingMode.ReportOnly;
            this._strictMode = value == A2UiErrorHandlingMode.ThrowOnError;
        }
    } = A2UiErrorHandlingMode.ThrowOnError;

    /// <summary>
    /// Transitional shim mapped to <see cref="ErrorHandlingMode"/>.
    /// Will be removed in <c>P2-T10d</c>; prefer <see cref="ErrorHandlingMode"/>.
    /// </summary>
    public bool StrictMode
    {
        get => this._strictMode;
        set
        {
            this._strictMode = value;
            if (!this._reportErrorsOnly)
            {
                this.ErrorHandlingMode = value
                    ? A2UiErrorHandlingMode.ThrowOnError
                    : A2UiErrorHandlingMode.Lenient;
            }
        }
    }

    /// <summary>
    /// Transitional shim mapped to <see cref="ErrorHandlingMode"/>.
    /// Will be removed in <c>P2-T10d</c>; prefer <see cref="ErrorHandlingMode"/>.
    /// </summary>
    public bool ReportErrorsOnly
    {
        get => this._reportErrorsOnly;
        set
        {
            this._reportErrorsOnly = value;
            this.ErrorHandlingMode = value
                ? A2UiErrorHandlingMode.ReportOnly
                : (this._strictMode ? A2UiErrorHandlingMode.ThrowOnError : A2UiErrorHandlingMode.Lenient);
        }
    }

    /// <summary>
    /// Optional set of registered catalog identifiers. When non-null, <c>createSurface</c>
    /// validates that its <c>catalogId</c> is present in this set and fails with
    /// <c>CATALOG_NOT_FOUND</c> otherwise.
    /// </summary>
    public IReadOnlySet<string>? RegisteredCatalogIds { get; set; }
}
