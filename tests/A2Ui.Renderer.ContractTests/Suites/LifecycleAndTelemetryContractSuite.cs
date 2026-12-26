using System.Diagnostics;
using System.Text.Json;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Rpc;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.Renderer.ContractTests.Contracts;
using Blazejewicz.A2Ui.TestHelpers;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Blazejewicz.A2Ui.Renderer.ContractTests.Suites;

/// <summary>
/// Shared contract scenarios verifying surface lifecycle, incremental updates,
/// missing-surface integrity errors, reactive RPC settlement, and OpenTelemetry / structured log telemetry.
/// </summary>
public static class LifecycleAndTelemetryContractSuite
{
    private const string BasicCatalogV1 = A2UiProtocol.BasicCatalogIdV10;

    /// <summary>Gets all lifecycle and telemetry contract scenarios.</summary>
    public static IReadOnlyList<RendererContractCase> All { get; } =
    [
        new("Lifecycle_IncrementalUpdateComponentsAndDataModel", IncrementalUpdatesAsync),
        new("Lifecycle_DeleteSurfaceAndRecreateSameSurfaceId", DeleteAndRecreateSameSurfaceIdAsync),
        new("Lifecycle_MissingSurfaceUpdateEmitsIntegrityError", MissingSurfaceIntegrityErrorAsync),
        new("Rpc_AsyncAgentCallDeduplicatesAndSettlesUi", ReactiveRpcDedupeAndSettleAsync),
        new("Telemetry_EmitsRendererSpanAndWarningLogForUnknownComponent", TelemetrySpanAndLogsAsync),
    ];

    private static string NewSurfaceId(string slug) => $"lifecycle-{slug}-{Guid.NewGuid():N}";

    private static async Task IncrementalUpdatesAsync(IA2UiRendererTestDriver driver, CancellationToken ct)
    {
        string surfaceId = NewSurfaceId("incremental");
        string createPayload = $$"""
            {
              "version": "1.0",
              "createSurface": {
                "surfaceId": "{{surfaceId}}",
                "catalogId": "{{BasicCatalogV1}}"
              }
            }
            """;

        IRenderedSurfaceHandle handle = await driver.MountAsync(
            [createPayload],
            new RendererDriverOptions { SurfaceId = surfaceId },
            ct
        ).ConfigureAwait(false);
        await using var _ = handle.ConfigureAwait(false);

        string updateComponents = $$"""
            {
              "version": "1.0",
              "updateComponents": {
                "surfaceId": "{{surfaceId}}",
                "components": [
                  { "id": "root", "component": "Column", "children": ["greeting"] },
                  { "id": "greeting", "component": "Text", "text": { "@path": "/message" } }
                ]
              }
            }
            """;
        await handle.ProcessMessagesAsync([updateComponents], ct).ConfigureAwait(false);

        string firstData = $$"""
            {
              "version": "1.0",
              "updateDataModel": {
                "surfaceId": "{{surfaceId}}",
                "path": "/message",
                "value": "Step One"
              }
            }
            """;
        await handle.ProcessMessagesAsync([firstData], ct).ConfigureAwait(false);
        await handle.RefreshAsync(ct).ConfigureAwait(false);

        string text1 = string.Join(" ", await handle.GetVisibleTextsAsync(ct).ConfigureAwait(false));
        Assert.Contains("Step One", text1, StringComparison.Ordinal);

        string secondData = $$"""
            {
              "version": "1.0",
              "updateDataModel": {
                "surfaceId": "{{surfaceId}}",
                "path": "/message",
                "value": "Step Two"
              }
            }
            """;
        await handle.ProcessMessagesAsync([secondData], ct).ConfigureAwait(false);
        await handle.RefreshAsync(ct).ConfigureAwait(false);

        string text2 = string.Join(" ", await handle.GetVisibleTextsAsync(ct).ConfigureAwait(false));
        Assert.Contains("Step Two", text2, StringComparison.Ordinal);
        Assert.DoesNotContain("Step One", text2, StringComparison.Ordinal);
    }

    private static async Task DeleteAndRecreateSameSurfaceIdAsync(IA2UiRendererTestDriver driver, CancellationToken ct)
    {
        string surfaceId = NewSurfaceId("recreate");
        string createFirst = $$"""
            {
              "version": "1.0",
              "createSurface": {
                "surfaceId": "{{surfaceId}}",
                "catalogId": "{{BasicCatalogV1}}",
                "components": [
                  { "id": "root", "component": "Text", "text": "Version One" }
                ]
              }
            }
            """;

        IRenderedSurfaceHandle handle = await driver.MountAsync(
            [createFirst],
            new RendererDriverOptions { SurfaceId = surfaceId },
            ct
        ).ConfigureAwait(false);
        await using var _ = handle.ConfigureAwait(false);

        Assert.Contains("Version One", string.Join(" ", await handle.GetVisibleTextsAsync(ct).ConfigureAwait(false)), StringComparison.Ordinal);

        string deletePayload = $$"""
            {
              "version": "1.0",
              "deleteSurface": {
                "surfaceId": "{{surfaceId}}"
              }
            }
            """;
        await handle.ProcessMessagesAsync([deletePayload], ct).ConfigureAwait(false);
        await handle.RefreshAsync(ct).ConfigureAwait(false);

        Assert.Null(handle.Surface);
        Assert.DoesNotContain("Version One", string.Join(" ", await handle.GetVisibleTextsAsync(ct).ConfigureAwait(false)), StringComparison.Ordinal);

        string createSecond = $$"""
            {
              "version": "1.0",
              "createSurface": {
                "surfaceId": "{{surfaceId}}",
                "catalogId": "{{BasicCatalogV1}}",
                "components": [
                  { "id": "root", "component": "Text", "text": "Version Two" }
                ]
              }
            }
            """;
        await handle.ProcessMessagesAsync([createSecond], ct).ConfigureAwait(false);
        await handle.RefreshAsync(ct).ConfigureAwait(false);

        Assert.NotNull(handle.Surface);
        Assert.Equal(surfaceId, handle.Surface.SurfaceId);
        Assert.Contains("Version Two", string.Join(" ", await handle.GetVisibleTextsAsync(ct).ConfigureAwait(false)), StringComparison.Ordinal);
    }

    private static async Task MissingSurfaceIntegrityErrorAsync(IA2UiRendererTestDriver driver, CancellationToken ct)
    {
        string missingSurfaceId = NewSurfaceId("missing");
        string updateMissing = $$"""
            {
              "version": "1.0",
              "updateComponents": {
                "surfaceId": "{{missingSurfaceId}}",
                "components": [
                  { "id": "root", "component": "Text", "text": "Orphan" }
                ]
              }
            }
            """;

        RendererDriverOptions options = new()
        {
            SurfaceId = missingSurfaceId,
            SurfaceManagerOptions = new SurfaceManagerOptions
            {
                ErrorHandlingMode = A2UiErrorHandlingMode.ReportOnly,
            },
        };

        IRenderedSurfaceHandle handle = await driver.MountAsync([updateMissing], options, ct).ConfigureAwait(false);
        await using var _ = handle.ConfigureAwait(false);
        Assert.Null(handle.Surface);

        RendererToAgentMessage errorMsg = Assert.Single(handle.Errors, e => e.Error?.SurfaceId == missingSurfaceId);
        Assert.Equal(A2UiProtocol.Version10, errorMsg.Version);
        Assert.NotNull(errorMsg.Error);
        Assert.Equal(A2UiErrorCodes.IntegrityError, errorMsg.Error.Code);
    }

    private static async Task ReactiveRpcDedupeAndSettleAsync(IA2UiRendererTestDriver driver, CancellationToken ct)
    {
        const string RpcCatalogId = "https://example.com/rpc-catalog.json";
        string surfaceId = NewSurfaceId("rpc");

        using RpcHandler rpcHandler = new();
        rpcHandler.RegisterFunction(new FunctionDefinition
        {
            Name = "fetchRemoteGreeting",
            CatalogId = RpcCatalogId,
            AllowedCallers = AllowedCallers.RendererOrAgent,
            RequiresUserActivation = false,
        });

        List<CallAgentFunction> emittedCalls = [];
        rpcHandler.MessageOutbound += msg =>
        {
            if (msg.CallAgentFunction is { } call)
            {
                emittedCalls.Add(call);
            }
        };

        string payload = $$"""
            {
              "version": "1.0",
              "createSurface": {
                "surfaceId": "{{surfaceId}}",
                "catalogId": "{{BasicCatalogV1}}",
                "components": [
                  {
                    "id": "root",
                    "component": "Text",
                    "text": {
                      "@call": "fetchRemoteGreeting",
                      "catalogId": "{{RpcCatalogId}}"
                    }
                  }
                ]
              }
            }
            """;

        RendererDriverOptions options = new()
        {
            SurfaceId = surfaceId,
            RpcHandler = rpcHandler,
        };

        IRenderedSurfaceHandle handle = await driver.MountAsync([payload], options, ct).ConfigureAwait(false);
        await using var _ = handle.ConfigureAwait(false);
        CallAgentFunction initialCall = Assert.Single(emittedCalls);

        // Re-rendering while the RPC call is still in-flight must deduplicate.
        await handle.RefreshAsync(ct).ConfigureAwait(false);
        Assert.Single(emittedCalls);

        rpcHandler.HandleAgentFunctionResponse(new FunctionResponse
        {
            FunctionCallId = initialCall.FunctionCallId,
            Value = JsonSerializer.SerializeToElement("Hello from async RPC!"),
        });

        bool settled = false;
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(5));
        while (!timeoutCts.IsCancellationRequested)
        {
            await handle.RefreshAsync(ct).ConfigureAwait(false);
            string joined = string.Join(" ", await handle.GetVisibleTextsAsync(ct).ConfigureAwait(false));
            if (joined.Contains("Hello from async RPC!", StringComparison.Ordinal))
            {
                settled = true;
                break;
            }

            await Task.Delay(25, timeoutCts.Token).ConfigureAwait(false);
        }

        Assert.True(settled, "Expected async RPC result 'Hello from async RPC!' to settle into rendered UI.");
    }

    private static async Task TelemetrySpanAndLogsAsync(IA2UiRendererTestDriver driver, CancellationToken ct)
    {
        string surfaceId = NewSurfaceId("telemetry");
        string payload = $$"""
            {
              "version": "1.0",
              "createSurface": {
                "surfaceId": "{{surfaceId}}",
                "catalogId": "{{BasicCatalogV1}}",
                "components": [
                  { "id": "root", "component": "Column", "children": ["okText", "unknownNode"] },
                  { "id": "okText", "component": "Text", "text": "Telemetry OK" },
                  { "id": "unknownNode", "component": "NotARealComponent" }
                ]
              }
            }
            """;

        RendererDriverOptions options = new()
        {
            SurfaceId = surfaceId,
            CaptureLogs = true,
            CaptureActivities = true,
        };

        IRenderedSurfaceHandle handle = await driver.MountAsync([payload], options, ct).ConfigureAwait(false);
        await using var _ = handle.ConfigureAwait(false);
        await handle.RefreshAsync(ct).ConfigureAwait(false);

        Activity renderSpan = Assert.Single(
            handle.Activities,
            a =>
                string.Equals(a.Source.Name, driver.RendererActivitySourceName, StringComparison.Ordinal)
                && string.Equals(a.OperationName, "Renderer.Render", StringComparison.Ordinal)
                && Equals(a.GetTagItem("a2ui.surface_id"), surfaceId)
        );
        Assert.Equal(BasicCatalogV1, renderSpan.GetTagItem("a2ui.catalog_id"));

        TestLogEntry unknownWarning = Assert.Single(
            handle.Logs,
            e =>
                e.Level == LogLevel.Warning
                && e.Properties.TryGetValue("ComponentType", out object? compType)
                && Equals(compType, "NotARealComponent")
                && e.Properties.TryGetValue("ComponentId", out object? compId)
                && Equals(compId, "unknownNode")
        );
        Assert.NotNull(unknownWarning);
    }
}
