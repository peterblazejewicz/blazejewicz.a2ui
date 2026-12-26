using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;

namespace Blazejewicz.A2Ui.Composer.Avalonia;

[SupportedOSPlatform("browser")]
internal static partial class BrowserComposerBridgeInterop
{
    public const string ModuleName = "a2ui-composer-bridge";

    private static Func<string, ValueTask>? s_inboundHandler;
    private static bool s_moduleImported;

    public static void SetInboundHandler(Func<string, ValueTask>? handler) => s_inboundHandler = handler;

    public static async ValueTask EnsureImportedAsync(string moduleUrl)
    {
        if (s_moduleImported)
        {
            return;
        }

        await JSHost.ImportAsync(ModuleName, moduleUrl).ConfigureAwait(false);
        s_moduleImported = true;
    }

    [JSImport("attach", ModuleName)]
    public static partial void Attach(
        string[] allowedOrigins,
        int maxBytes,
        [JSMarshalAs<JSType.Function<JSType.String>>] Action<string> onInboundJson
    );

    [JSImport("postMessage", ModuleName)]
    public static partial void PostMessage(string messageJson);

    [JSImport("reportSurfaceResize", ModuleName)]
    public static partial void ReportSurfaceResize(bool contentReady, int? explicitHeight, int? explicitWidth);

    [JSImport("setTheme", ModuleName)]
    public static partial void SetTheme(string theme);

    [JSImport("detach", ModuleName)]
    public static partial void Detach();

    public static void TryDetach()
    {
        if (s_moduleImported)
        {
            Detach();
        }
    }

    public static void DispatchInbound(string json)
    {
        if (s_inboundHandler is { } handler)
        {
            _ = handler(json);
        }
    }
}
