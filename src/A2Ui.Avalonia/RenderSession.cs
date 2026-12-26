using Blazejewicz.A2Ui.Avalonia.Catalog;
using Blazejewicz.A2Ui.Core.Functions;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Rpc;
using Blazejewicz.A2Ui.Core.Surfaces;
using Microsoft.Extensions.Logging;

namespace Blazejewicz.A2Ui.Avalonia;

internal sealed record RenderSession(
    Surface Surface,
    CatalogRegistry Catalog,
    IFunctionRegistry? FunctionRegistry,
    Action<string, string, object?, string?, string?> FireAction,
    Action<string> OnDataModelChanged,
    ILogger? Logger = null,
    CancellationToken SurfaceCancellation = default,
    RpcHandler? RpcHandler = null,
    A2UiAvaloniaOptions? Options = null,
    IUrlLauncher? UrlLauncher = null,
    SurfaceRpcCache? RpcCache = null,
    Action<Surface>? OnRpcSettled = null,
    Action<RendererError>? OnRendererError = null
);
