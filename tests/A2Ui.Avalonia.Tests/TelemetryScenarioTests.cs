using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Blazejewicz.A2Ui.Avalonia.Catalog;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.TestHelpers;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Blazejewicz.A2Ui.Avalonia.Tests;

/// <summary>
/// Representative telemetry scenario for <see cref="A2UiRenderer"/> and <see cref="CatalogRegistry"/>.
/// </summary>
public sealed class TelemetryScenarioTests
{
    private const string RendererCategory = "Blazejewicz.A2Ui.Avalonia.A2UiRenderer";
    private const string CatalogRegistryCategory = "Blazejewicz.A2Ui.Avalonia.Catalog.CatalogRegistry";
    private const string RendererActivitySource = A2UiAvaloniaTelemetry.RendererActivitySourceName;

    [AvaloniaFact]
    public void Render_UnknownComponentType_LogsMissAndRendersFallbackTextBlock()
    {
        // Arrange
        using var provider = new TestLoggerProvider();
        using var factory = provider.CreateFactory();
        using var listener = new TestActivityListener(RendererActivitySource);

        var catalog = CatalogRegistry.CreateDefault(factory);
        var renderer = new A2UiRenderer(catalog, functionRegistry: null, loggerFactory: factory);

        var sm = new SurfaceManager(factory);
        sm.Process(
            new A2UiMessage
            {
                Version = "v0.9",
                CreateSurface = new CreateSurface { SurfaceId = "s-unknown", CatalogId = "c" },
            }
        );
        sm.Process(
            new A2UiMessage
            {
                Version = "v0.9",
                UpdateComponents = new UpdateComponents
                {
                    SurfaceId = "s-unknown",
                    Components = [new GenericComponent { Id = "root", ComponentType = "NotARealComponent" }],
                },
            }
        );
        Surface surface = sm.GetSurface("s-unknown")!;

        // Act
        Control rendered = renderer.Render(surface);

        // Assert — fallback control
        Assert.IsType<TextBlock>(rendered);
        Assert.Equal("[Unknown component: NotARealComponent]", ((TextBlock)rendered).Text);

        // Assert — CatalogRegistry lookup-miss entry (EventId 2)
        var catalogMiss = provider
            .Entries.Where(e => e.CategoryName == CatalogRegistryCategory && e.EventId.Id == 2)
            .ToList();
        // CatalogRegistry should log a lookup miss for unknown types
        Assert.NotEmpty(catalogMiss);
        var miss = catalogMiss[0];
        Assert.Equal(LogLevel.Warning, miss.Level);
        Assert.Equal("NotARealComponent", miss.Properties["ComponentType"]);

        // Assert — renderer fallback entry (EventId 12)
        var rendererFallback = provider
            .Entries.Where(e => e.CategoryName == RendererCategory && e.EventId.Id == 12)
            .ToList();
        // A2UiRenderer should log UnknownComponentTypeRendered
        Assert.NotEmpty(rendererFallback);
        var fallback = rendererFallback[0];
        Assert.Equal(LogLevel.Warning, fallback.Level);
        Assert.Equal("root", fallback.Properties["ComponentId"]);
        Assert.Equal("NotARealComponent", fallback.Properties["ComponentType"]);

        // Assert — Renderer.Render span carries the surface id tag (filter by
        // surface id to avoid cross-test leakage from parallel test classes,
        // since ActivityListener subscription is global).
        var span = listener
            .StoppedActivities.Where(a =>
                a.Source.Name == RendererActivitySource && Equals(a.GetTagItem("a2ui.surface_id"), "s-unknown")
            )
            .Single(a => a.OperationName == "Renderer.Render");
        Assert.Equal("c", span.GetTagItem("a2ui.catalog_id"));
    }

    [AvaloniaFact]
    public void Render_UnregisteredCatalog_MarksSpanAsErrorAndRecordsException()
    {
        // Arrange
        using var listener = new TestActivityListener(RendererActivitySource);

        var catalog = CatalogRegistry.CreateDefault();
        using var renderer = new A2UiRenderer(catalog);

        var sm = new SurfaceManager();
        sm.Process(
            """{"version":"1.0","createSurface":{"surfaceId":"s-bad-catalog","catalogId":"https://example.com/unknown-catalog.json"}}"""
        );
        Surface surface = sm.GetSurface("s-bad-catalog")!;

        // Act
        A2UiCatalogException ex = Assert.Throws<A2UiCatalogException>(() => renderer.Render(surface));

        // Assert — Renderer.Render span records error status and exception event
        var span = listener.StoppedActivities.Single(a =>
            a.Source.Name == RendererActivitySource
            && a.OperationName == "Renderer.Render"
            && Equals(a.GetTagItem("a2ui.surface_id"), "s-bad-catalog")
        );
        Assert.Equal("https://example.com/unknown-catalog.json", span.GetTagItem("a2ui.catalog_id"));
        Assert.Equal(ActivityStatusCode.Error, span.Status);
        Assert.Equal(ex.Message, span.StatusDescription);

        ActivityEvent exceptionEvent = Assert.Single(span.Events, e => e.Name == "exception");
        Assert.Equal(
            typeof(A2UiCatalogException).FullName,
            exceptionEvent.Tags.Single(t => t.Key == "exception.type").Value
        );
        Assert.Equal(ex.Message, exceptionEvent.Tags.Single(t => t.Key == "exception.message").Value);
    }
}
