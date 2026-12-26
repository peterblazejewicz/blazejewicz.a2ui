namespace Blazejewicz.A2Ui.Core.Surfaces;

/// <summary>
/// Controls how <see cref="SurfaceManager"/> handles incoming messages that violate
/// A2UI protocol constraints or operational invariants.
/// </summary>
public enum A2UiErrorHandlingMode
{
    /// <summary>
    /// Logs operational violations and emits diagnostics via <see cref="SurfaceManager.ErrorReported"/>
    /// without throwing, allowing valid subsequent messages in a stream to continue.
    /// Structural envelope and composition violations still throw unless handled via <c>SurfaceManager.TryProcess</c>.
    /// </summary>
    Lenient,

    /// <summary>
    /// Emits diagnostics via <see cref="SurfaceManager.ErrorReported"/> for both validation and
    /// operational errors without throwing, matching upstream <c>processWithErrors</c> behavior.
    /// </summary>
    ReportOnly,

    /// <summary>
    /// Emits diagnostics via <see cref="SurfaceManager.ErrorReported"/> and throws
    /// <see cref="Messages.A2UiMessageValidationException"/> (or <see cref="System.Text.Json.JsonException"/>
    /// for malformed JSON) on validation and operational errors.
    /// </summary>
    ThrowOnError,
}
