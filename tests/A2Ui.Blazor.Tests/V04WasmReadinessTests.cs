using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Blazejewicz.A2Ui.AgUi;
using Blazejewicz.A2Ui.Blazor.Components;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Rendering;
using Blazejewicz.A2Ui.Core.Rpc;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.Core.Versioning;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Blazejewicz.A2Ui.Blazor.Tests;

public sealed class V04WasmReadinessTests : BunitContext
{
    private sealed class StubIconPathProvider(IReadOnlyDictionary<string, string> paths) : IIconPathProvider
    {
        public bool TryGetSvgPath(string iconName, [NotNullWhen(true)] out string? svgPath) =>
            paths.TryGetValue(iconName, out svgPath);
    }

    private sealed class StubTransport : IRendererMessageTransport
    {
        public ValueTask SendAsync(RendererToAgentMessage message, CancellationToken cancellationToken = default) =>
            ValueTask.CompletedTask;
    }

    [Fact]
    public void AddA2UiBlazor_ComposesWithConfigureOptions_AndAddA2UiAgUi()
    {
        this.Services.AddSingleton<IRendererMessageTransport, StubTransport>();
        this.Services.AddA2UiBlazor();
        this.Services.Configure<A2UiBlazorOptions>(o =>
            o.IconPathProvider = new StubIconPathProvider(new Dictionary<string, string> { ["custom"] = "M0 0h10v10H0z" })
        );
        this.Services.AddA2UiAgUi(lifetime: ServiceLifetime.Scoped);

        using IServiceScope scope = this.Services.CreateScope();
        var options = scope.ServiceProvider.GetRequiredService<A2UiBlazorOptions>();
        var bridge = scope.ServiceProvider.GetRequiredService<AgentEventBridge>();
        var dispatcher = scope.ServiceProvider.GetRequiredService<IUiDispatcher>();
        var rpcHandler = scope.ServiceProvider.GetRequiredService<RpcHandler>();

        Assert.NotNull(options.IconPathProvider);
        Assert.NotNull(bridge);
        Assert.IsType<BlazorUiDispatcher>(dispatcher);
        Assert.NotNull(rpcHandler);
    }

    [Fact]
    public void A2UiSurface_OnDataModelChanged_EmitsUnifiedEventArgs()
    {
        this.JSInterop.SetupModule("./_content/Blazejewicz.A2Ui.Blazor/js/a2ui-interop.js");
        this.Services.AddA2UiBlazor();
        this.Renderer.SetRendererInfo(new("Server", isInteractive: true));
        var manager = this.Services.GetRequiredService<SurfaceManager>();
        manager.Process(
            new A2UiOperation.CreateSurface
            {
                SurfaceId = "blazor-dm",
                CatalogId = A2UiProtocol.BasicCatalogIdV10,
                Version = A2UiProtocolVersion.V10,
            }
        );
        manager.Process(
            new A2UiOperation.UpdateDataModel
            {
                SurfaceId = "blazor-dm",
                Path = "/",
                Value = JsonDocument.Parse("""{"name":"Ada"}""").RootElement.Clone(),
            }
        );
        manager.Process(
            new A2UiOperation.UpdateComponents
            {
                SurfaceId = "blazor-dm",
                Components =
                [
                    new Core.Components.ColumnComponent { Id = "root", Children = Core.Children.ChildList.FromIds(["tf_name"]) },
                    new Core.Components.TextFieldComponent { Id = "tf_name", Value = Core.Bindings.DynamicValue.FromPath("/name") },
                ],
            }
        );

        DataModelChangedEventArgs? received = null;
        var cut = this.Render<A2UiSurface>(p => p
            .Add(s => s.SurfaceId, "blazor-dm")
            .Add(s => s.OnDataModelChanged, args => received = args)
        );

        cut.Find("input").Input("Grace");

        Assert.NotNull(received);
        Assert.Equal("blazor-dm", received.SurfaceId);
        Assert.Equal("/name", received.Path);
        Assert.Equal("Grace", received.Value?.GetString());
        Assert.Equal("tf_name", received.ComponentId);
    }

    [Fact]
    public void A2UiIcon_RendersSvgForBuiltInIconAndHonorsCustomProvider()
    {
        this.JSInterop.SetupModule("./_content/Blazejewicz.A2Ui.Blazor/js/a2ui-interop.js");
        this.Services.AddA2UiBlazor(o =>
            o.IconPathProvider = new StubIconPathProvider(
                new Dictionary<string, string>(StringComparer.Ordinal) { ["home"] = "M1 1h22v22H1z" }
            )
        );
        this.Renderer.SetRendererInfo(new("Server", isInteractive: true));
        var manager = this.Services.GetRequiredService<SurfaceManager>();
        manager.Process(
            new A2UiOperation.CreateSurface
            {
                SurfaceId = "blazor-icons",
                CatalogId = A2UiProtocol.BasicCatalogIdV10,
                Version = A2UiProtocolVersion.V10,
            }
        );
        manager.Process(
            new A2UiOperation.UpdateComponents
            {
                SurfaceId = "blazor-icons",
                Components =
                [
                    new Core.Components.RowComponent { Id = "root", Children = Core.Children.ChildList.FromIds(["i_home", "i_check"]) },
                    new Core.Components.IconComponent { Id = "i_home", Name = Core.Bindings.DynamicValue.FromString("home") },
                    new Core.Components.IconComponent { Id = "i_check", Name = Core.Bindings.DynamicValue.FromString("check") },
                ],
            }
        );

        var cut = this.Render<A2UiSurface>(p => p.Add(s => s.SurfaceId, "blazor-icons"));
        var paths = cut.FindAll("svg.a2ui-icon path");

        Assert.Equal(2, paths.Count);
        Assert.Equal("M1 1h22v22H1z", paths[0].GetAttribute("d"));
        Assert.True(IconResolver.IsValidSvgPath(paths[1].GetAttribute("d")));
    }

    [Fact]
    public void DefaultStylesheet_SupportsDataA2UiThemeAttributeOverrides()
    {
        string cssPath = Path.GetFullPath(
            Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "A2Ui.Blazor", "wwwroot", "css", "a2ui-default.css")
        );
        string css = File.ReadAllText(cssPath);

        Assert.Contains("@layer a2ui.base, a2ui.composer;", css, StringComparison.Ordinal);
        Assert.Contains("@import url(\"./a2ui-tokens.css\");", css, StringComparison.Ordinal);
        Assert.Contains(".a2ui-card .a2ui-card", css, StringComparison.Ordinal);
        Assert.Contains(".a2ui-card .a2ui-card .a2ui-card", css, StringComparison.Ordinal);
        Assert.Contains("--a2ui-color-bg-canvas", css, StringComparison.Ordinal);
        Assert.Contains("--a2ui-color-bg-surface-nested", css, StringComparison.Ordinal);
        Assert.Contains("--a2ui-color-brand-bg", css, StringComparison.Ordinal);
        Assert.Contains("--a2ui-color-danger-border", css, StringComparison.Ordinal);
        Assert.DoesNotContain("--a2ui-color-background", css, StringComparison.Ordinal);
        Assert.DoesNotContain("--a2ui-color-primary", css, StringComparison.Ordinal);
        Assert.DoesNotContain("--a2ui-color-error", css, StringComparison.Ordinal);
        Assert.DoesNotContain("--a2ui-accent", css, StringComparison.Ordinal);
        Assert.DoesNotContain("--a2ui-surface-bg", css, StringComparison.Ordinal);
        Assert.DoesNotContain("fonts.googleapis.com", css, StringComparison.OrdinalIgnoreCase);

        string tokensPath = Path.GetFullPath(
            Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "A2Ui.Blazor", "wwwroot", "css", "a2ui-tokens.css")
        );
        string tokensCss = File.ReadAllText(tokensPath);

        Assert.Contains("@layer a2ui.base {", tokensCss, StringComparison.Ordinal);
        Assert.Contains(":root:not([data-a2ui-theme=\"light\"])", tokensCss, StringComparison.Ordinal);
        Assert.Contains(":root[data-a2ui-theme=\"dark\"]", tokensCss, StringComparison.Ordinal);
        Assert.Contains(":root[data-theme=\"dark\"]", tokensCss, StringComparison.Ordinal);
        Assert.Contains(":root.a2ui-dark", tokensCss, StringComparison.Ordinal);
        Assert.Contains("--a2ui-color-bg-canvas: #f5f5f5;", tokensCss, StringComparison.Ordinal);
        Assert.Contains("--a2ui-color-bg-surface-nested: #f0f0f0;", tokensCss, StringComparison.Ordinal);
        Assert.Contains("--a2ui-color-brand-bg: #0f6cbd;", tokensCss, StringComparison.Ordinal);
        Assert.Contains("--a2ui-color-danger-border: #c50f1f;", tokensCss, StringComparison.Ordinal);
        Assert.Contains("--a2ui-color-bg-canvas: #1f1f1f;", tokensCss, StringComparison.Ordinal);
        Assert.Contains("--a2ui-color-bg-surface-nested: #333333;", tokensCss, StringComparison.Ordinal);
        Assert.DoesNotContain("fonts.googleapis.com", tokensCss, StringComparison.OrdinalIgnoreCase);

        string composerPath = Path.GetFullPath(
            Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "A2Ui.Blazor", "wwwroot", "css", "a2ui-composer.css")
        );
        string composerCss = File.ReadAllText(composerPath);

        Assert.Contains("@layer a2ui.base, a2ui.composer;", composerCss, StringComparison.Ordinal);
        Assert.Contains("@layer a2ui.composer {", composerCss, StringComparison.Ordinal);
        Assert.Contains("--a2ui-color-brand-bg: #3f51b5;", composerCss, StringComparison.Ordinal);
        Assert.Contains("--a2ui-color-bg-surface: #1c1e22;", composerCss, StringComparison.Ordinal);
        Assert.Contains("--a2ui-color-bg-surface-nested: #f6f7f9;", composerCss, StringComparison.Ordinal);
        Assert.Contains("--a2ui-radius-card: 24px;", composerCss, StringComparison.Ordinal);
        Assert.Contains("--a2ui-radius-button: 24px;", composerCss, StringComparison.Ordinal);
        Assert.Contains("--a2ui-control-divider-spacing: 0px;", composerCss, StringComparison.Ordinal);
    }

    [Fact]
    public void DefaultStylesheet_ReconcilesEmittedClassesAndFullValidationBorders()
    {
        string cssPath = Path.GetFullPath(
            Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "A2Ui.Blazor", "wwwroot", "css", "a2ui-default.css")
        );
        string css = File.ReadAllText(cssPath);

        Assert.Contains(".a2ui-textfield", css, StringComparison.Ordinal);
        Assert.Contains("textarea.a2ui-textfield", css, StringComparison.Ordinal);
        Assert.Contains(".a2ui-datetime-input", css, StringComparison.Ordinal);
        Assert.Contains(".a2ui-datetime-label", css, StringComparison.Ordinal);
        Assert.Contains(".a2ui-datetime-field", css, StringComparison.Ordinal);
        Assert.Contains(".a2ui-datetime-pair", css, StringComparison.Ordinal);
        Assert.Contains(".a2ui-choice-option", css, StringComparison.Ordinal);
        Assert.Contains(".a2ui-choice-picker-chip-list", css, StringComparison.Ordinal);
        Assert.Contains(".a2ui-choice-picker-filter", css, StringComparison.Ordinal);
        Assert.Contains(".a2ui-audio-player", css, StringComparison.Ordinal);
        Assert.Contains(".a2ui-button-wrapper", css, StringComparison.Ordinal);
        Assert.Contains(".a2ui-checkbox-wrapper", css, StringComparison.Ordinal);
        Assert.Contains(".a2ui-slider-header", css, StringComparison.Ordinal);
        Assert.Contains(".a2ui-slider-value", css, StringComparison.Ordinal);
        Assert.Contains(".a2ui-column > .a2ui-node:has(> .a2ui-field > .a2ui-slider)", css, StringComparison.Ordinal);
        Assert.Contains(".a2ui-column > .a2ui-node:has(> .a2ui-row[data-justify=\"spaceBetween\"])", css, StringComparison.Ordinal);
        Assert.Contains(".a2ui-column > .a2ui-node:has(> .a2ui-row[data-justify=\"spaceAround\"])", css, StringComparison.Ordinal);
        Assert.Contains(".a2ui-column > .a2ui-node:has(> .a2ui-row[data-justify=\"spaceEvenly\"])", css, StringComparison.Ordinal);
        Assert.Contains("align-self: stretch;", css, StringComparison.Ordinal);
        Assert.Contains("width: fit-content;", css, StringComparison.Ordinal);
        Assert.Contains(".a2ui-modal-content", css, StringComparison.Ordinal);
        Assert.Contains(".a2ui-button .a2ui-text", css, StringComparison.Ordinal);
        Assert.Contains("max-height: 400px;", css, StringComparison.Ordinal);
        Assert.Contains("border: var(--a2ui-stroke-width) solid var(--a2ui-color-danger-border);", css, StringComparison.Ordinal);
        Assert.DoesNotContain("border-inline-start: 3px solid var(--a2ui-color-danger-border);", css, StringComparison.Ordinal);
        Assert.DoesNotContain("data-variant=\"danger\"", css, StringComparison.Ordinal);
    }

    [Fact]
    public void DefaultStylesheet_SetsCurrentColorFillOnDirectSvgIcon()
    {
        string cssPath = Path.GetFullPath(
            Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "A2Ui.Blazor", "wwwroot", "css", "a2ui-default.css")
        );
        string css = File.ReadAllText(cssPath);

        int layerStart = css.IndexOf("@layer a2ui.base {", StringComparison.Ordinal);
        Assert.True(layerStart >= 0, "Expected '@layer a2ui.base {' block in a2ui-default.css.");

        int depth = 0;
        int layerEnd = -1;
        for (int i = css.IndexOf('{', layerStart); i < css.Length; i++)
        {
            if (css[i] == '{')
            {
                depth++;
            }
            else if (css[i] == '}' && --depth == 0)
            {
                layerEnd = i;
                break;
            }
        }

        Assert.True(layerEnd > layerStart, "Expected closing brace for '@layer a2ui.base' block.");
        string baseLayer = css[layerStart..layerEnd];

        // A2UiIcon emits class="a2ui-icon" directly on <svg>, so fill must not rely on the descendant selector.
        int directRuleStart = baseLayer.IndexOf("svg.a2ui-icon {", StringComparison.Ordinal);
        Assert.True(directRuleStart >= 0, "Expected 'svg.a2ui-icon {' rule inside '@layer a2ui.base'.");
        int directBodyStart = baseLayer.IndexOf('{', directRuleStart) + 1;
        int directBodyEnd = baseLayer.IndexOf('}', directBodyStart);
        Assert.True(directBodyEnd > directBodyStart);
        string directBody = baseLayer[directBodyStart..directBodyEnd];

        Assert.Contains("fill: currentColor;", directBody, StringComparison.Ordinal);
        Assert.DoesNotContain("width: 100%", directBody, StringComparison.Ordinal);
        Assert.DoesNotContain("height: 100%", directBody, StringComparison.Ordinal);

        int descendantRuleStart = baseLayer.IndexOf(".a2ui-icon svg {", StringComparison.Ordinal);
        Assert.True(descendantRuleStart >= 0, "Expected '.a2ui-icon svg {' rule inside '@layer a2ui.base'.");
        int descendantBodyStart = baseLayer.IndexOf('{', descendantRuleStart) + 1;
        int descendantBodyEnd = baseLayer.IndexOf('}', descendantBodyStart);
        Assert.True(descendantBodyEnd > descendantBodyStart);
        string descendantBody = baseLayer[descendantBodyStart..descendantBodyEnd];

        Assert.Contains("fill: currentColor;", descendantBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task BlazorUiDispatcher_BindAndUnbind_TransfersOwnershipAndReleasesDisposedOwnersAsync()
    {
        var dispatcher = new BlazorUiDispatcher();
        var owner1 = new object();
        var owner2 = new object();
        var calls = new List<string>();

        dispatcher.Bind(
            owner1,
            a => { calls.Add("owner1"); a(); return Task.CompletedTask; },
            f => { calls.Add("owner1"); return f(); }
        );
        await dispatcher.InvokeAsync(() => Task.CompletedTask);

        dispatcher.Bind(
            owner2,
            a => { calls.Add("owner2"); a(); return Task.CompletedTask; },
            f => { calls.Add("owner2"); return f(); }
        );
        await dispatcher.InvokeAsync(() => Task.CompletedTask);

        dispatcher.Unbind(owner2);
        await dispatcher.InvokeAsync(() => Task.CompletedTask);

        dispatcher.Unbind(owner1);
        await dispatcher.InvokeAsync(() => { calls.Add("fallback"); return Task.CompletedTask; });

        Assert.Equal(["owner1", "owner2", "owner1", "fallback"], calls);
    }

    [Fact]
    public void InteropScript_OpenUrl_ValidatesControlCharsAndRawAuthorityUserInfo()
    {
        string jsPath = Path.GetFullPath(
            Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "A2Ui.Blazor", "wwwroot", "js", "a2ui-interop.js")
        );
        string js = File.ReadAllText(jsPath);

        Assert.Contains("CONTROL_CHAR_REGEX", js, StringComparison.Ordinal);
        Assert.Contains("hasRawAuthorityUserInfo", js, StringComparison.Ordinal);
        Assert.Contains("authority.includes(\"@\")", js, StringComparison.Ordinal);
    }
}
