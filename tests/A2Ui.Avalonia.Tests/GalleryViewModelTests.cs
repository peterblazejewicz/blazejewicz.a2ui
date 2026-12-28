using System.Text;
using Avalonia.Headless.XUnit;
using Blazejewicz.A2Ui.Avalonia.Gallery.Services;
using Blazejewicz.A2Ui.Avalonia.Gallery.ViewModels;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.Gallery.Shared.Payloads;
using Blazejewicz.A2Ui.Gallery.Shared.Telemetry;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Blazejewicz.A2Ui.Avalonia.Tests;

public sealed class GalleryViewModelTests
{
    private const string SampleV10Json = """
        [
          {"version":"1.0","createSurface":{"surfaceId":"av-test","catalogId":"https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json"}},
          {"version":"1.0","updateDataModel":{"surfaceId":"av-test","path":"/","value":{"greeting":"Hello Avalonia"}}},
          {"version":"1.0","updateComponents":{"surfaceId":"av-test","components":[{"id":"root","component":"Text","text":{"@path":"/greeting"}}]}}
        ]
        """;

    [AvaloniaFact]
    public async Task GalleryViewModel_LiveJsonPayloadLinkAndOversizedRejectionAsync()
    {
        // Arrange
        using var telemetry = new GalleryTelemetryCollector();
        using var vm = CreateViewModel(telemetry);
        await vm.InitializeAsync().ConfigureAwait(true);

        // Act: live JSON load
        vm.LiveJsonText = SampleV10Json;
        vm.ApplyLiveJsonCommand.Execute(null);

        // Assert
        Assert.Null(vm.PayloadErrorMessage);
        Assert.NotNull(vm.ActiveSurface);
        Assert.Contains("Hello Avalonia", vm.CurrentDataModelJson, StringComparison.Ordinal);

        // Act: copy shareable link for a distinct payload and decode via paste input
        const string HashPayloadJson = """[{"version":"1.0","createSurface":{"surfaceId":"av-hash","catalogId":"https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json"}},{"version":"1.0","updateComponents":{"surfaceId":"av-hash","components":[{"id":"root","component":"Text","text":"FromHash"}]}}]""";
        string shareUrl = GalleryPayloadCodec.BuildPlaygroundUrl(HashPayloadJson);
        Assert.StartsWith(GalleryPayloadCodec.DefaultPlaygroundUrl + "#payload=", shareUrl, StringComparison.Ordinal);
        vm.PayloadLinkInput = shareUrl;
        vm.LoadPayloadLinkCommand.Execute(null);
        Assert.Null(vm.PayloadErrorMessage);
        Assert.Equal("av-hash", vm.ActiveSurface?.SurfaceId);

        // Act: > 64 KiB decoded payload must be rejected cleanly
        string oversized = """{"p":""" + "\"" + new string('a', GalleryPayloadCodec.MaxDecodedBytes) + "\"}";
        string overToken = System.Buffers.Text.Base64Url.EncodeToString(Encoding.UTF8.GetBytes(oversized));
        vm.PayloadLinkInput = GalleryPayloadCodec.FragmentPrefix + overToken;
        vm.LoadPayloadLinkCommand.Execute(null);
        Assert.NotNull(vm.PayloadErrorMessage);
        Assert.Contains("64 KiB", vm.PayloadErrorMessage, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task GalleryViewModel_SearchKitchenSinkTogglesTelemetryAndHostCodeAsync()
    {
        // Arrange
        using var telemetry = new GalleryTelemetryCollector();
        using var vm = CreateViewModel(telemetry);
        await vm.InitializeAsync().ConfigureAwait(true);

        int initialCount = vm.DemoItems.Count;
        Assert.True(initialCount > 0);

        // Search filter
        vm.SearchText = "zzz-no-match-expected";
        Assert.Empty(vm.DemoItems);
        vm.SearchText = string.Empty;
        Assert.Equal(initialCount, vm.DemoItems.Count);

        // Kitchen Sink
        vm.LoadKitchenSinkCommand.Execute(null);
        Assert.Equal("kitchen-sink-basic", vm.ActiveSurface?.SurfaceId);

        // Theme, Preset, FluentTheme, Custom Catalog toggles
        Assert.False(vm.IsDarkTheme);
        vm.ToggleThemeCommand.Execute(null);
        Assert.True(vm.IsDarkTheme);

        Assert.False(vm.UseComposerPreset);
        vm.TogglePresetCommand.Execute(null);
        Assert.True(vm.UseComposerPreset);

        Assert.False(vm.UseClassicFluentTheme);
        vm.ToggleFluentThemeCommand.Execute(null);
        Assert.True(vm.UseClassicFluentTheme);

        Assert.False(vm.UseCustomCatalog);
        vm.ToggleCustomCatalogCommand.Execute(null);
        Assert.True(vm.UseCustomCatalog);
        Assert.Equal("sample-metrics", vm.ActiveSurface?.SurfaceId);

        // Telemetry snapshot & Host Code snippets
        vm.RefreshTelemetryCommand.Execute(null);
        Assert.NotEmpty(vm.TelemetrySnapshot.Entries);
        Assert.Contains("AddA2UiAvalonia", vm.AvaloniaHostCode, StringComparison.Ordinal);
        Assert.Contains("AddA2UiBlazor", vm.BlazorHostCode, StringComparison.Ordinal);
    }

    private static GalleryViewModel CreateViewModel(GalleryTelemetryCollector telemetry)
    {
        var manager = new SurfaceManager();
        var loader = new GalleryDataLoader(NullLogger<GalleryDataLoader>.Instance);
        return new GalleryViewModel(manager, loader, NullLogger<GalleryViewModel>.Instance, telemetry);
    }
}
