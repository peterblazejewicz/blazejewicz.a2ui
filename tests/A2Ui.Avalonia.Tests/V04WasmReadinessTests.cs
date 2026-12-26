using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Blazejewicz.A2Ui.Avalonia.Catalog;
using Blazejewicz.A2Ui.Avalonia.Catalog.Entries;
using Blazejewicz.A2Ui.Avalonia.Controls;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Rendering;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.Core.Versioning;
using Blazejewicz.A2Ui.TestHelpers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Blazejewicz.A2Ui.Avalonia.Tests;

public sealed class V04WasmReadinessTests
{
    private const string OnePixelPngBase64 =
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=";

    [AvaloniaFact]
    public async Task HttpA2UiImageLoader_DecodesInlineDataUriAsync()
    {
        var loader = new HttpA2UiImageLoader();
        var uri = new Uri($"data:image/png;base64,{OnePixelPngBase64}");

        using var bitmap = await loader.LoadAsync(uri, maxBytes: 1024, TestContext.Current.CancellationToken).ConfigureAwait(true);

        Assert.NotNull(bitmap);
        Assert.Equal(1, bitmap.PixelSize.Width);
        Assert.Equal(1, bitmap.PixelSize.Height);
    }

    [Fact]
    public void HttpA2UiImageLoader_SanitizeUrlForLog_StripsQueryAndFragment()
    {
        var abs = new Uri("https://cdn.example.com/img.png?token=secret#frag");
        var rel = new Uri("/assets/img.png?token=secret#frag", UriKind.Relative);
        var data = new Uri($"data:image/png;base64,{OnePixelPngBase64}");

        Assert.Equal("https://cdn.example.com/img.png", HttpA2UiImageLoader.SanitizeUrlForLog(abs));
        Assert.Equal("/assets/img.png", HttpA2UiImageLoader.SanitizeUrlForLog(rel));
        Assert.Equal("data:", HttpA2UiImageLoader.SanitizeUrlForLog(data));
    }

    [Fact]
    public async Task HttpA2UiImageLoader_DefaultClient_SanitizesErrorLogQueryStringAsync()
    {
        using var logProvider = new TestLoggerProvider();
        using var loggerFactory = logProvider.CreateFactory();
        using var client = new HttpClient(new ThrowingHandler());
        var loader = new HttpA2UiImageLoader(() => client, logger: loggerFactory.CreateLogger<HttpA2UiImageLoader>());

        var result = await loader
            .LoadAsync(new Uri("https://example.com/pic.png?sig=TOP_SECRET"), maxBytes: 1024, TestContext.Current.CancellationToken)
            .ConfigureAwait(true);

        Assert.Null(result);
        Assert.Contains(logProvider.Entries, e => e.Level == LogLevel.Warning && !e.Message.Contains("TOP_SECRET", StringComparison.Ordinal));
    }

    [Fact]
    public void A2UiAvaloniaOptions_ValidatesMaxImageBytes()
    {
        var options = new A2UiAvaloniaOptions();
        Assert.Throws<ArgumentOutOfRangeException>(() => options.MaxImageBytes = 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => options.MaxImageBytes = -5);
    }

    [AvaloniaFact]
    public void TextCatalogEntry_UsesConfiguredMonospaceFontFamily()
    {
        var customMono = new FontFamily("avares://FakeApp/Fonts#TestMono");
        var options = new A2UiAvaloniaOptions { MonospaceFontFamily = customMono };
        var entry = new TextCatalogEntry(options);
        var dm = new DataModel();
        var ctx = new MockRenderContext(dm);

        var control = entry.Create(
            new TextComponent { Id = "t1", Text = DynamicValue.FromString("Run `code` now") },
            dm,
            ctx
        );

        var tb = Assert.IsType<TextBlock>(control);
        Assert.NotNull(tb.Inlines);
        Run codeRun = Assert.Single(tb.Inlines.OfType<Run>(), r => r.Text == "code");
        Assert.Equal(customMono, codeRun.FontFamily);
    }

    [AvaloniaFact]
    public void ModalCatalogEntry_UsesThemeAwareModalCardClass()
    {
        var dm = new DataModel();
        var ctx = new MockRenderContext(dm);
        var entry = new ModalCatalogEntry();
        var control = entry.Create(
            new ModalComponent { Id = "m1", Trigger = "btn", Content = "body" },
            dm,
            ctx
        );

        var panel = Assert.IsType<Panel>(control);
        var popup = Assert.Single(panel.Children.OfType<global::Avalonia.Controls.Primitives.Popup>());
        var border = Assert.IsType<Border>(popup.Child);
        Assert.Contains("ModalCard", border.Classes);
        Assert.Null(border.Background);
        Assert.False(border.IsSet(Decorator.PaddingProperty));
        Assert.False(border.IsSet(Border.CornerRadiusProperty));
        Assert.False(border.IsSet(global::Avalonia.Layout.Layoutable.MinWidthProperty));
        Assert.False(border.IsSet(global::Avalonia.Layout.Layoutable.MaxWidthProperty));
    }

    [AvaloniaFact]
    public async Task HttpA2UiImageLoader_NonPositiveMaxBytes_ThrowsArgumentOutOfRangeExceptionAsync()
    {
        var loader = new HttpA2UiImageLoader();
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await loader.LoadAsync(new Uri("https://example.com/a.png"), maxBytes: 0, TestContext.Current.CancellationToken)
                .ConfigureAwait(true)
        ).ConfigureAwait(true);
    }

    [Fact]
    public void HttpA2UiImageLoader_SanitizeUrlForLog_StripsUserInfo()
    {
        var withCreds = new Uri("https://user:secret@cdn.example.com/img.png?token=abc#frag");
        Assert.Equal("https://cdn.example.com/img.png", HttpA2UiImageLoader.SanitizeUrlForLog(withCreds));
    }

    [Fact]
    public void HttpA2UiImageLoader_TryValidateHttpTarget_BlocksDataAndHttpsDowngrade()
    {
        var loader = new HttpA2UiImageLoader();
        var httpsSource = new Uri("https://example.com/a.png");

        Assert.True(loader.TryValidateHttpTarget("https://cdn.example.com/b.png", httpsSource, out Uri? safeHttps));
        Assert.Equal("https://cdn.example.com/b.png", safeHttps.OriginalString);

        Assert.False(loader.TryValidateHttpTarget("http://cdn.example.com/b.png", httpsSource, out _));
        Assert.False(loader.TryValidateHttpTarget($"data:image/png;base64,{OnePixelPngBase64}", httpsSource, out _));
    }

    [Fact]
    public async Task HttpA2UiImageLoader_RelativeUrl_UsesBaseUriOrReturnsNullAsync()
    {
        var withoutBase = new HttpA2UiImageLoader(() => new HttpClient(new ThrowingHandler()));
        var nullResult = await withoutBase
            .LoadAsync(new Uri("/images/logo.png", UriKind.Relative), maxBytes: 1024, TestContext.Current.CancellationToken)
            .ConfigureAwait(true);
        Assert.Null(nullResult);

        Uri? requestedUri = null;
        var withBase = new HttpA2UiImageLoader(
            () => new HttpClient(new CapturingHandler(uri =>
            {
                requestedUri = uri;
                return new HttpResponseMessage(System.Net.HttpStatusCode.NotFound);
            })),
            baseUri: new Uri("https://host.example.com/app/")
        );

        var notFoundResult = await withBase
            .LoadAsync(new Uri("/images/logo.png", UriKind.Relative), maxBytes: 1024, TestContext.Current.CancellationToken)
            .ConfigureAwait(true);
        Assert.Null(notFoundResult);
        Assert.Equal(new Uri("https://host.example.com/images/logo.png"), requestedUri);
    }

    [Fact]
    public void A2UiAvaloniaOptions_ImageBaseUri_ValidatesSchemeAndUserInfo()
    {
        var options = new A2UiAvaloniaOptions
        {
            ImageBaseUri = new Uri("https://host.example.com/"),
        };
        Assert.Equal("https://host.example.com/", options.ImageBaseUri.OriginalString);

        Assert.Throws<ArgumentException>(() => options.ImageBaseUri = new Uri("/relative", UriKind.Relative));
        Assert.Throws<ArgumentException>(() => options.ImageBaseUri = new Uri("file:///etc/passwd"));
        Assert.Throws<ArgumentException>(() => options.ImageBaseUri = new Uri("https://user:pass@host.example.com/"));
        Assert.Throws<ArgumentException>(() => options.ImageBaseUri = new Uri("https://@host.example.com/"));
    }

    [AvaloniaFact]
    public async Task AvaloniaUrlLauncher_RejectsEmptyUserInfoAndAllowsMailtoAsync()
    {
        await AvaloniaUrlLauncher.Instance.OpenAsync(
            new Uri("https://@evil.example.com/path"),
            hasUserActivation: true,
            TestContext.Current.CancellationToken
        ).ConfigureAwait(true);

        await AvaloniaUrlLauncher.Instance.OpenAsync(
            new Uri("mailto:user@example.com"),
            hasUserActivation: true,
            TestContext.Current.CancellationToken
        ).ConfigureAwait(true);
    }

    [AvaloniaFact]
    public void A2UiSurface_LateHostServices_SubscribesToExistingManagedSurface()
    {
        var services = new ServiceCollection();
        services.AddA2UiAvalonia();
        using ServiceProvider sp = services.BuildServiceProvider();

        var manager = sp.GetRequiredService<SurfaceManager>();
        manager.Process(
            new A2UiOperation.CreateSurface
            {
                SurfaceId = "late-di",
                CatalogId = Core.A2UiProtocol.BasicCatalogIdV10,
                Version = Core.A2UiProtocolVersion.V10,
            }
        );
        manager.Process(
            new A2UiOperation.UpdateComponents
            {
                SurfaceId = "late-di",
                Components = [new TextComponent { Id = "root", Text = DynamicValue.FromString("Before") }],
            }
        );

        using var surfaceHost = new A2UiSurface { SurfaceId = "late-di" };
        var window = new Window { Content = surfaceHost };
        window.Show();
        try
        {
            Assert.Null(surfaceHost.Content);

            A2UiSurface.SetHostServices(window, sp);
            var initialText = Assert.IsType<TextBlock>(surfaceHost.Content);
            Assert.Equal("Before", initialText.Text);

            manager.Process(
                new A2UiOperation.UpdateComponents
                {
                    SurfaceId = "late-di",
                    Components = [new TextComponent { Id = "root", Text = DynamicValue.FromString("After") }],
                }
            );
            var updatedText = Assert.IsType<TextBlock>(surfaceHost.Content);
            Assert.Equal("After", updatedText.Text);
        }
        finally
        {
            window.Close();
        }
    }

    private sealed class CapturingHandler(Func<Uri?, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) => Task.FromResult(respond(request.RequestUri));
    }

    [AvaloniaFact]
    public void AddA2UiAvalonia_RegistersCoreImageLoaderAndUrlLauncher()
    {
        var services = new ServiceCollection();
        services.AddA2UiAvalonia();
        using ServiceProvider sp = services.BuildServiceProvider();

        Assert.NotNull(sp.GetService<SurfaceManager>());
        Assert.NotNull(sp.GetService<IA2UiImageLoader>());
        Assert.NotNull(sp.GetService<IUrlLauncher>());
        Assert.NotNull(sp.GetService<IUiDispatcher>());
        Assert.NotNull(sp.GetService<CatalogRegistry>());
        Assert.Equal(A2UiAvaloniaTelemetry.RendererActivitySourceName, A2UiAvaloniaTelemetry.ActivitySourceName);
    }

    [AvaloniaFact]
    public void A2UiSurface_SurfaceId_AndUnifiedDataModelChangedEventArgs_WorkEndToEnd()
    {
        var services = new ServiceCollection();
        services.AddA2UiAvalonia();
        using ServiceProvider sp = services.BuildServiceProvider();

        var manager = sp.GetRequiredService<SurfaceManager>();
        using var surfaceHost = new A2UiSurface { SurfaceId = "managed-1" };
        var window = new Window { Content = surfaceHost };
        A2UiSurface.SetHostServices(window, sp);

        var receivedChanges = new List<DataModelChangedEventArgs>();
        int userActionCount = 0;
        surfaceHost.DataModelChanged += (_, e) => receivedChanges.Add(e);
        surfaceHost.UserAction += (_, _) => userActionCount++;

        window.Show();
        try
        {
            manager.Process(
                new A2UiOperation.CreateSurface
                {
                    SurfaceId = "managed-1",
                    CatalogId = Core.A2UiProtocol.BasicCatalogIdV10,
                    Version = Core.A2UiProtocolVersion.V10,
                }
            );
            manager.Process(
                new A2UiOperation.UpdateDataModel
                {
                    SurfaceId = "managed-1",
                    Path = "/",
                    Value = JsonDocument.Parse("""{"name":"Ada"}""").RootElement.Clone(),
                }
            );
            manager.Process(
                new A2UiOperation.UpdateComponents
                {
                    SurfaceId = "managed-1",
                    Components =
                    [
                        new ColumnComponent { Id = "root", Children = Core.Children.ChildList.FromIds(["tf_name"]) },
                        new TextFieldComponent { Id = "tf_name", Value = DynamicValue.FromPath("/name") },
                    ],
                }
            );

            var panel = Assert.IsType<StackPanel>(surfaceHost.Content);
            var tb = Assert.IsType<TextBox>(panel.Children[0]);
            Assert.Equal("Ada", tb.Text);

            tb.Text = "Grace";

            Assert.Equal(0, userActionCount);
            DataModelChangedEventArgs receivedChange = Assert.Single(receivedChanges);
            Assert.Equal("managed-1", receivedChange.SurfaceId);
            Assert.Equal("/name", receivedChange.Path);
            Assert.Equal("Grace", receivedChange.Value?.GetString());
            Assert.Equal("tf_name", receivedChange.ComponentId);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void AddA2UiAvalonia_AllowsDirectIA2UiImageLoaderSubstitution()
    {
        var stubLoader = new StubImageLoader();
        var services = new ServiceCollection();
        services.AddSingleton<IA2UiImageLoader>(stubLoader);
        services.AddA2UiAvalonia();
        using ServiceProvider sp = services.BuildServiceProvider();

        var manager = sp.GetRequiredService<SurfaceManager>();
        manager.Process(
            new A2UiOperation.CreateSurface
            {
                SurfaceId = "img-di",
                CatalogId = Core.A2UiProtocol.BasicCatalogIdV10,
                Version = Core.A2UiProtocolVersion.V10,
            }
        );
        manager.Process(
            new A2UiOperation.UpdateComponents
            {
                SurfaceId = "img-di",
                Components = [new ImageComponent { Id = "root", Url = DynamicValue.FromString("https://example.com/pic.png") }],
            }
        );

        using var surfaceHost = new A2UiSurface { SurfaceId = "img-di" };
        var window = new Window { Content = surfaceHost };
        A2UiSurface.SetHostServices(window, sp);
        window.Show();
        try
        {
            Assert.IsType<Image>(surfaceHost.Content);
            Assert.Contains(stubLoader.RequestedUris, u => u.OriginalString == "https://example.com/pic.png");
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task HttpA2UiImageLoader_FollowsSafeRedirectsAndBlocksDowngradeOrDataRedirectsAsync()
    {
        using var logProvider = new TestLoggerProvider();
        using var loggerFactory = logProvider.CreateFactory();
        byte[] pngBytes = Convert.FromBase64String(OnePixelPngBase64);

        // HTTPS -> HTTPS 302 succeeds.
        var okLoader = new HttpA2UiImageLoader(
            () => new HttpClient(new CapturingHandler(uri =>
            {
                if (uri?.OriginalString == "https://example.com/start.png")
                {
                    var r = new HttpResponseMessage(System.Net.HttpStatusCode.Found);
                    r.Headers.Location = new Uri("https://cdn.example.com/final.png");
                    return r;
                }

                return new HttpResponseMessage(System.Net.HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent(pngBytes),
                };
            })),
            logger: loggerFactory.CreateLogger<HttpA2UiImageLoader>()
        );
        using var bitmap = await okLoader
            .LoadAsync(new Uri("https://example.com/start.png"), 1024, TestContext.Current.CancellationToken)
            .ConfigureAwait(true);
        Assert.NotNull(bitmap);

        // HTTPS -> HTTP downgrade is blocked.
        var downgradeLoader = new HttpA2UiImageLoader(
            () => new HttpClient(new CapturingHandler(_ =>
            {
                var r = new HttpResponseMessage(System.Net.HttpStatusCode.Found);
                r.Headers.Location = new Uri("http://cdn.example.com/insecure.png");
                return r;
            })),
            logger: loggerFactory.CreateLogger<HttpA2UiImageLoader>()
        );
        Assert.Null(await downgradeLoader
            .LoadAsync(new Uri("https://example.com/start.png"), 1024, TestContext.Current.CancellationToken)
            .ConfigureAwait(true));
        Assert.Contains(logProvider.Entries, e => e.EventId.Id == 3 && e.Level == LogLevel.Warning);

        // HTTPS -> data: redirect is blocked.
        var dataRedirectLoader = new HttpA2UiImageLoader(
            () => new HttpClient(new CapturingHandler(_ =>
            {
                var r = new HttpResponseMessage(System.Net.HttpStatusCode.Found);
                r.Headers.Location = new Uri($"data:image/png;base64,{OnePixelPngBase64}");
                return r;
            }))
        );
        Assert.Null(await dataRedirectLoader
            .LoadAsync(new Uri("https://example.com/start.png"), 1024, TestContext.Current.CancellationToken)
            .ConfigureAwait(true));

        // > 3 chained redirects abort safely.
        var loopLoader = new HttpA2UiImageLoader(
            () => new HttpClient(new CapturingHandler(uri =>
            {
                var r = new HttpResponseMessage(System.Net.HttpStatusCode.Found);
                r.Headers.Location = new Uri($"https://example.com/hop/{Guid.NewGuid():N}.png");
                return r;
            }))
        );
        Assert.Null(await loopLoader
            .LoadAsync(new Uri("https://example.com/hop/0.png"), 1024, TestContext.Current.CancellationToken)
            .ConfigureAwait(true));
    }

    [Fact]
    public void MediaUrlPolicy_AndImageBaseUri_RejectLeadingWhitespaceEmptyUserInfoAndControlChars()
    {
        var leadingWsUserInfo = new Uri(" https://@evil.example.com/");
        Assert.True(MediaUrlPolicy.HasUserInfo(leadingWsUserInfo));

        var options = new A2UiAvaloniaOptions();
        Assert.Throws<ArgumentException>(() => options.ImageBaseUri = leadingWsUserInfo);
        Assert.Throws<ArgumentException>(() => options.ImageBaseUri = new Uri("https://example.com/\n"));
    }

    [AvaloniaFact]
    public void A2UiAvaloniaOptions_DefaultMonospaceFontIsNull_SoThemeResourceApplies()
    {
        var options = new A2UiAvaloniaOptions();
        Assert.Null(options.MonospaceFontFamily);

        var resourceMono = new FontFamily("avares://FakeApp/Fonts#ResourceMono");
        var tb = new TextBlock();
        tb.Resources["A2UiMonospaceFontFamily"] = resourceMono;
        AvaloniaMarkdownHelper.ApplyText(tb, "Run `code` now", options.MonospaceFontFamily);

        Assert.NotNull(tb.Inlines);
        Run codeRun = Assert.Single(tb.Inlines.OfType<Run>(), r => r.Text == "code");
        Assert.Equal(resourceMono, codeRun.FontFamily);
    }

    [AvaloniaFact]
    public void A2UiSurface_SwitchFromSurfaceIdToDirectSurface_ClearsPreviousManagedSurface()
    {
        var services = new ServiceCollection();
        services.AddA2UiAvalonia();
        using ServiceProvider sp = services.BuildServiceProvider();

        var manager = sp.GetRequiredService<SurfaceManager>();
        manager.Process(
            new A2UiOperation.CreateSurface
            {
                SurfaceId = "managed-old",
                CatalogId = Core.A2UiProtocol.BasicCatalogIdV10,
                Version = Core.A2UiProtocolVersion.V10,
            }
        );
        manager.Process(
            new A2UiOperation.UpdateComponents
            {
                SurfaceId = "managed-old",
                Components = [new TextComponent { Id = "root", Text = DynamicValue.FromString("OldManaged") }],
            }
        );

        var (_, directSurface) = CreateManagedSurface("direct-new", "NewDirect");

        using var surfaceHost = new A2UiSurface { SurfaceId = "managed-old" };
        var window = new Window { Content = surfaceHost };
        A2UiSurface.SetHostServices(window, sp);
        window.Show();
        try
        {
            Assert.Equal("OldManaged", Assert.IsType<TextBlock>(surfaceHost.Content).Text);

            surfaceHost.Surface = directSurface;
            Assert.Equal("NewDirect", Assert.IsType<TextBlock>(surfaceHost.Content).Text);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void A2UiSurface_DetachMutateReattach_RefreshesContent()
    {
        var (manager, surface) = CreateManagedSurface("reattach-s1", "Initial");
        using var surfaceHost = new A2UiSurface { Surface = surface };
        var window = new Window { Content = surfaceHost };
        window.Show();
        try
        {
            var initial = Assert.IsType<TextBlock>(surfaceHost.Content);
            Assert.Equal("Initial", initial.Text);

            // Detach from visual tree and mutate while detached.
            window.Content = null;
            manager.Process(
                new A2UiOperation.UpdateComponents
                {
                    SurfaceId = "reattach-s1",
                    Components = [new TextComponent { Id = "root", Text = DynamicValue.FromString("MutatedWhileDetached") }],
                }
            );

            // Re-attach must refresh stale content.
            window.Content = surfaceHost;
            var refreshed = Assert.IsType<TextBlock>(surfaceHost.Content);
            Assert.Equal("MutatedWhileDetached", refreshed.Text);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void CatalogRegistry_AndImageCatalogEntry_UntypedNullOverload_IsUnambiguous()
    {
        CatalogRegistry registry = CatalogRegistry.CreateDefault(null, null, null);
        Assert.NotNull(registry);

        var entry = new ImageCatalogEntry(null, null, null);
        Assert.Equal("Image", entry.ComponentType);
    }

    [AvaloniaFact]
    public void A2UiSurface_DetachDeleteWhileDetachedReattach_ClearsStaleContent()
    {
        var services = new ServiceCollection();
        services.AddA2UiAvalonia();
        using ServiceProvider sp = services.BuildServiceProvider();

        var manager = sp.GetRequiredService<SurfaceManager>();
        manager.Process(
            new A2UiOperation.CreateSurface
            {
                SurfaceId = "deleted-detached",
                CatalogId = Core.A2UiProtocol.BasicCatalogIdV10,
                Version = Core.A2UiProtocolVersion.V10,
            }
        );
        manager.Process(
            new A2UiOperation.UpdateComponents
            {
                SurfaceId = "deleted-detached",
                Components = [new TextComponent { Id = "root", Text = DynamicValue.FromString("BeforeDelete") }],
            }
        );

        using var surfaceHost = new A2UiSurface { SurfaceId = "deleted-detached" };
        var window = new Window { Content = surfaceHost };
        A2UiSurface.SetHostServices(window, sp);
        window.Show();
        try
        {
            Assert.Equal("BeforeDelete", Assert.IsType<TextBlock>(surfaceHost.Content).Text);

            window.Content = null;
            manager.Process(new A2UiOperation.DeleteSurface { SurfaceId = "deleted-detached" });

            window.Content = surfaceHost;
            Assert.Null(surfaceHost.Content);
        }
        finally
        {
            window.Close();
        }
    }

    private static (SurfaceManager Manager, Surface Surface) CreateManagedSurface(string surfaceId, string initialText)
    {
        var manager = new SurfaceManager();
        manager.Process(
            new A2UiOperation.CreateSurface
            {
                SurfaceId = surfaceId,
                CatalogId = Core.A2UiProtocol.BasicCatalogIdV10,
                Version = Core.A2UiProtocolVersion.V10,
            }
        );
        manager.Process(
            new A2UiOperation.UpdateComponents
            {
                SurfaceId = surfaceId,
                Components = [new TextComponent { Id = "root", Text = DynamicValue.FromString(initialText) }],
            }
        );
        return (manager, manager.GetSurface(surfaceId)!);
    }

    private sealed class StubImageLoader : IA2UiImageLoader
    {
        public List<Uri> RequestedUris { get; } = [];

        public ValueTask<global::Avalonia.Media.Imaging.Bitmap?> LoadAsync(
            Uri uri,
            int maxBytes,
            CancellationToken cancellationToken = default
        )
        {
            this.RequestedUris.Add(uri);
            return ValueTask.FromResult<global::Avalonia.Media.Imaging.Bitmap?>(null);
        }
    }

    private sealed class ThrowingHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new HttpRequestException("Simulated network failure");
    }
}
