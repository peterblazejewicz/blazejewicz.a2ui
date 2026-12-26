using Blazejewicz.A2Ui.Avalonia.Catalog;
using Blazejewicz.A2Ui.Core.Rendering;
using Blazejewicz.A2Ui.Core.Surfaces;
using Microsoft.Extensions.Logging;

namespace Blazejewicz.A2Ui.Avalonia;

internal sealed record RenderSession(
    Surface Surface,
    CatalogRegistry Catalog,
    SurfaceEvaluationSession EvaluationSession,
    Action<string, string, object?, string?, string?> FireLegacyAction,
    ILogger? Logger = null
);
