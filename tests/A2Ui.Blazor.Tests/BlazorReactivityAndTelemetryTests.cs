using System.Diagnostics;
using Blazejewicz.A2Ui.Blazor.Components;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.TestHelpers;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Blazejewicz.A2Ui.Blazor.Tests;

/// <summary>
/// Verifies <see cref="SurfaceStateTracker"/> burst coalescing, surface deletion/recreation lifecycle,
/// <see cref="BlazorUiDispatcher.CheckAccess"/> synchronization-context semantics, and
/// <c>A2Ui.Blazor.Renderer</c> OpenTelemetry spans.
/// </summary>
public sealed class BlazorReactivityAndTelemetryTests
{
    private const string BasicCatalogV1 = A2UiProtocol.BasicCatalogIdV10;

    [Fact]
    public void SurfaceStateTracker_BurstMutations_CoalesceToSingleRenderSchedule()
    {
        SurfaceManager manager = new();
        manager.Process(CreateSurfaceJson("burst-surface", "Initial"));
        Surface surface = manager.GetSurface("burst-surface")!;

        int scheduledCount = 0;
        using SurfaceStateTracker tracker = new(
            surface,
            () => Interlocked.Increment(ref scheduledCount),
            manager
        );

        for (int i = 0; i < 20; i++)
        {
            manager.Process(UpdateMessageJson("burst-surface", $"Value {i}"));
        }

        Assert.Equal(1, Volatile.Read(ref scheduledCount));

        // Resetting the gate at render-pass start allows the next burst to schedule again.
        tracker.BeginRenderPass();
        manager.Process(UpdateMessageJson("burst-surface", "After reset 1"));
        manager.Process(UpdateMessageJson("burst-surface", "After reset 2"));

        Assert.Equal(2, Volatile.Read(ref scheduledCount));
    }

    [Fact]
    public async Task A2UiSurface_DeleteAndRecreateSameSurfaceId_ClearsAndRendersNewSurfaceAsync()
    {
        BunitContext bunitContext = new();
        await using var _ = bunitContext.ConfigureAwait(true);
        bunitContext.JSInterop.Mode = JSRuntimeMode.Loose;
        bunitContext.Services.AddA2UiBlazor();

        SurfaceManager manager = bunitContext.Services.GetRequiredService<SurfaceManager>();
        manager.Process(CreateSurfaceJson("recreate-surface", "First version"));

        bunitContext.Renderer.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        IRenderedComponent<A2UiSurface> cut = bunitContext.Render<A2UiSurface>(p => p
            .Add(x => x.SurfaceId, "recreate-surface")
        );
        Assert.Contains("First version", cut.Markup, StringComparison.Ordinal);

        await cut.InvokeAsync(() => manager.Process(
            """
            {
              "version": "1.0",
              "deleteSurface": {
                "surfaceId": "recreate-surface"
              }
            }
            """
        )).ConfigureAwait(true);

        Assert.Null(manager.GetSurface("recreate-surface"));
        Assert.Empty(cut.FindAll("[data-a2ui-id]"));
        Assert.DoesNotContain("First version", cut.Markup, StringComparison.Ordinal);

        await cut.InvokeAsync(() => manager.Process(CreateSurfaceJson("recreate-surface", "Second version"))).ConfigureAwait(true);

        Assert.NotNull(manager.GetSurface("recreate-surface"));
        Assert.Contains("Second version", cut.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void BlazorUiDispatcher_CheckAccess_MatchesOwningSynchronizationContext()
    {
        SynchronizationContext? previous = SynchronizationContext.Current;
        TestSynchronizationContext owning = new();
        TestSynchronizationContext other = new();

        try
        {
            SynchronizationContext.SetSynchronizationContext(owning);
            BlazorUiDispatcher dispatcher = new(
                action =>
                {
                    action();
                    return Task.CompletedTask;
                },
                action => action()
            );

            Assert.True(dispatcher.CheckAccess());

            SynchronizationContext.SetSynchronizationContext(other);
            Assert.False(dispatcher.CheckAccess());

            SynchronizationContext.SetSynchronizationContext(null);
            Assert.False(dispatcher.CheckAccess());
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }

        // A dispatcher created without a SynchronizationContext never claims ambient access.
        BlazorUiDispatcher unowned = new(
            action =>
            {
                action();
                return Task.CompletedTask;
            },
            action => action()
        );
        Assert.False(unowned.CheckAccess());
    }

    [Fact]
    public async Task A2UiSurface_Render_EmitsBlazorRendererActivitySpanAsync()
    {
        using TestActivityListener listener = new(A2UiBlazorTelemetry.ActivitySourceName);
        BunitContext bunitContext = new();
        await using var _ = bunitContext.ConfigureAwait(true);
        bunitContext.JSInterop.Mode = JSRuntimeMode.Loose;
        bunitContext.Services.AddA2UiBlazor();

        SurfaceManager manager = bunitContext.Services.GetRequiredService<SurfaceManager>();
        string surfaceId = $"telemetry-{Guid.NewGuid():N}";
        manager.Process(CreateSurfaceJson(surfaceId, "Observed"));

        bunitContext.Renderer.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        IRenderedComponent<A2UiSurface> cut = bunitContext.Render<A2UiSurface>(p => p
            .Add(x => x.SurfaceId, surfaceId)
        );
        await cut.InvokeAsync(static () => { }).ConfigureAwait(true);

        Activity span = Assert.Single(
            listener.StoppedActivities,
            a =>
                string.Equals(a.Source.Name, A2UiBlazorTelemetry.ActivitySourceName, StringComparison.Ordinal)
                && string.Equals(a.OperationName, "Renderer.Render", StringComparison.Ordinal)
                && Equals(a.GetTagItem("a2ui.surface_id"), surfaceId)
        );
        Assert.Equal(BasicCatalogV1, span.GetTagItem("a2ui.catalog_id"));
    }

    private static string CreateSurfaceJson(string surfaceId, string initialMessage) =>
        $$"""
        {
          "version": "1.0",
          "createSurface": {
            "surfaceId": "{{surfaceId}}",
            "catalogId": "{{BasicCatalogV1}}",
            "components": [
              { "id": "root", "component": "Text", "text": { "@path": "/message" } }
            ],
            "dataModel": {
              "message": "{{initialMessage}}"
            }
          }
        }
        """;

    private static string UpdateMessageJson(string surfaceId, string value) =>
        $$"""
        {
          "version": "1.0",
          "updateDataModel": {
            "surfaceId": "{{surfaceId}}",
            "path": "/message",
            "value": "{{value}}"
          }
        }
        """;

    private sealed class TestSynchronizationContext : SynchronizationContext;
}
