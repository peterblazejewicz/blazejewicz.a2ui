# Telemetry and observability (`Blazejewicz.A2Ui`)

## 1. Overview

`Blazejewicz.A2Ui` instruments the core protocol SDK, AG-UI streaming parser, framework-agnostic AG-UI event bridge (`Blazejewicz.A2Ui.AgUi`), Avalonia renderer, Blazor renderer, A2UI Composer bridge (`Blazejewicz.A2Ui.Composer`), and sample apps (`Avalonia.Shell`, `Avalonia.Gallery`, and `Blazor.Gallery`) using standard .NET observability primitives:

* **Distributed tracing:** `System.Diagnostics.ActivitySource` spans across transport, surface state mutations, and UI rendering.
* **Metrics:** `System.Diagnostics.Metrics.Meter` counters and gauges for surface lifecycle, operation throughput, and error rates.
* **Structured logging:** Compile-time source-generated `[LoggerMessage]` partial methods (`Microsoft.Extensions.Logging`) for zero-allocation structured events.
* **Ambient correlation:** `ILogger.BeginScope` key-value dictionaries flowing across `AsyncLocal` boundaries.

Public OpenTelemetry registration constants are exposed per library package:

* `Blazejewicz.A2Ui.Core.A2UiTelemetry`: `ActivitySourceName` (`"A2Ui.Core"`), `MeterName` (`"A2Ui.Core"`), `SurfaceOperationsInstrumentName` (`"a2ui.surface.operations"`), `ActiveSurfacesInstrumentName` (`"a2ui.surfaces.active"`), and `ErrorsInstrumentName` (`"a2ui.errors"`).
* `Blazejewicz.AgUi.Protocol.AgUiTelemetry`: `ActivitySourceName` (`"AgUi.Protocol"`).
* `Blazejewicz.A2Ui.AgUi.A2UiAgUiTelemetry`: `ActivitySourceName` (`"A2Ui.AgUi"`).
* `Blazejewicz.A2Ui.Avalonia.A2UiAvaloniaTelemetry`: `RendererActivitySourceName` (`"A2Ui.Avalonia.Renderer"`) and `ActivitySourceName` alias (`"A2Ui.Avalonia.Renderer"`).
* `Blazejewicz.A2Ui.Blazor.A2UiBlazorTelemetry`: `ActivitySourceName` (`"A2Ui.Blazor.Renderer"`).

### OpenTelemetry Consumer Quickstart

Install `OpenTelemetry.Extensions.Hosting` (which provides `AddOpenTelemetry()`), then subscribe to only the activity sources and meter for the packages your app references:

```csharp
using Blazejewicz.A2Ui.Core;         // Always referenced transitively
using Blazejewicz.A2Ui.Blazor;       // Blazor apps only
using Blazejewicz.A2Ui.Avalonia;     // Avalonia apps only
using Blazejewicz.A2Ui.AgUi;         // AG-UI bridge apps only
using Blazejewicz.AgUi.Protocol;     // AG-UI bridge apps only
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

builder.Services.AddOpenTelemetry()
    .WithTracing(tracing => tracing
        .AddSource(A2UiTelemetry.ActivitySourceName)          // Blazejewicz.A2Ui.Core
        .AddSource(A2UiBlazorTelemetry.ActivitySourceName)    // Blazejewicz.A2Ui.Blazor
        .AddSource(A2UiAvaloniaTelemetry.ActivitySourceName)  // Blazejewicz.A2Ui.Avalonia
        .AddSource(A2UiAgUiTelemetry.ActivitySourceName)      // Blazejewicz.A2Ui.AgUi
        .AddSource(AgUiTelemetry.ActivitySourceName))         // Blazejewicz.AgUi.Protocol
    .WithMetrics(metrics => metrics
        .AddMeter(A2UiTelemetry.MeterName));                  // Blazejewicz.A2Ui.Core
```

## 2. Distributed tracing (`ActivitySource`)

Six `ActivitySource` instances instrument execution across the solution:

| `ActivitySource` Name | Public Constant | Defined In | Span Name(s) | Kind | Key Tags |
|-----------------------|-----------------|------------|--------------|------|----------|
| `A2Ui.Core` | `A2UiTelemetry.ActivitySourceName` | `src/A2Ui.Core/Diagnostics.cs` | `Surface.CreateSurface`<br/>`Surface.UpdateComponents`<br/>`Surface.UpdateDataModel`<br/>`Surface.DeleteSurface`<br/>`Surface.CallRendererFunction`<br/>`Surface.AgentFunctionResponse` | `Internal` | `a2ui.surface_id`, `a2ui.message_type` |
| `AgUi.Protocol` | `AgUiTelemetry.ActivitySourceName` | `src/AgUi.Protocol/Diagnostics.cs` | `ToolCallArgs.Complete` | `Internal` | `a2ui.tool_call_id`, `a2ui.total_length` |
| `A2Ui.Avalonia.Renderer` | `A2UiAvaloniaTelemetry.RendererActivitySourceName` (`ActivitySourceName` alias) | `src/A2Ui.Avalonia/Diagnostics.cs` | `Renderer.Render` | `Internal` | `a2ui.surface_id`, `a2ui.catalog_id` |
| `A2Ui.Blazor.Renderer` | `A2UiBlazorTelemetry.ActivitySourceName` | `src/A2Ui.Blazor/Diagnostics.cs` | `Renderer.Render` | `Internal` | `a2ui.surface_id`, `a2ui.catalog_id` |
| `A2Ui.AgUi` | `A2UiAgUiTelemetry.ActivitySourceName` | `src/A2Ui.AgUi/Diagnostics.cs` | `EventBridge.ProcessLoop`<br/>`EventBridge.DispatchEvent` | `Consumer`<br/>`Internal` | `a2ui.event_type`, `a2ui.event_index` |
| `A2Ui.Shell.A2AClient` | *(none; sample app)* | `samples/A2Ui.Avalonia.Shell/Diagnostics.cs` | `A2A.SendMessage` | `Client` | `http.method`, `http.url`, `http.status_code`, `http.response_content_length`, `a2a.correlation_id`, `a2a.message_id`, `a2ui.message_count` |

### Span hierarchy and error semantics

* **Context propagation:** When `A2AAgentClient.SendInternalAsync` starts `A2A.SendMessage`, `Activity.Current` flows automatically to downstream `Surface.<Op>` and `Renderer.Render` child spans.
* **Error status:**
  * `SurfaceManager.TryProcess`, `DispatchOperation` / `ExecuteOperationCore`, and `ReportValidationFailure` (used by `Process(A2UiMessage)`, `Process(AgentToRendererMessage)`, `Process(A2UiOperation)`, `Process(string)`, `Process(JsonElement)`, and `TryProcess(...)`) call `RecordActivityError` to set `Activity.SetStatus(ActivityStatusCode.Error, ...)` on diagnostic/validation failures and call `Activity.AddException(...)` when throwing (or when `diagnostic.Cause` is present on caught data-model/parse exceptions), in addition to recording `a2ui.status = "error"` on `a2ui.surface.operations` and incrementing `a2ui.errors` with `a2ui.error.code`.
  * `A2UiRenderer.Render` (`Renderer.Render`), `AgentEventBridge.ProcessLoopAsync` (`Blazejewicz.A2Ui.AgUi`, `EventBridge.ProcessLoop`), and `A2AAgentClient.SendInternalAsync` (`A2A.SendMessage`) catch exceptions where `ex is not OperationCanceledException`, call `Activity.SetStatus(ActivityStatusCode.Error, ex.Message)` and `Activity.AddException(ex)`, and rethrow.
  * `A2UiSurface.BeginRenderActivity` (`Blazejewicz.A2Ui.Blazor`, `Renderer.Render`) calls `Activity.SetStatus(ActivityStatusCode.Error, ex.Message)` and `Activity.AddException(ex)` when a `v1.0` surface specifies an unregistered catalog (`A2UiCatalogException`).
  * Normal cancellation (`OperationCanceledException`) does not set error status.
  * `ToolCallArgsAccumulator.TryComplete` (`ToolCallArgs.Complete`) validates `toolCallId` before starting the span and does not set error status.

## 3. Metrics (`System.Diagnostics.Metrics.Meter`)

`Blazejewicz.A2Ui.Core` publishes low-cardinality OpenTelemetry metrics via the `"A2Ui.Core"` meter (`A2UiTelemetry.MeterName`):

| Instrument Name | Public Constant | Type | Unit | Tags | Description |
|-----------------|-----------------|------|------|------|-------------|
| `a2ui.surface.operations` | `A2UiTelemetry.SurfaceOperationsInstrumentName` | `Counter<long>` | `{operation}` | `a2ui.operation.type` (`createSurface`, `updateComponents`, `updateDataModel`, `deleteSurface`, `callRendererFunction`, `agentFunctionResponse`), `a2ui.status` (`ok`, `error`) | Number of A2UI surface and RPC operations processed. |
| `a2ui.surfaces.active` | `A2UiTelemetry.ActiveSurfacesInstrumentName` | `UpDownCounter<int>` | `{surface}` | *(none)* | Number of currently active A2UI surfaces (`+1` on surface creation, `-1` on actual deletion, `-N` on `Clear()`). |
| `a2ui.errors` | `A2UiTelemetry.ErrorsInstrumentName` | `Counter<long>` | `{error}` | `a2ui.error.code` (`INTEGRITY_ERROR`, `CATALOG_NOT_FOUND`, `DATA_ERROR`, etc.) | Number of A2UI protocol or operational errors reported. |

### Metric cardinality rule

* High-cardinality identifiers such as `a2ui.surface_id` are attached **only** to `Activity` spans and structured log scopes — **never** to metric tags. Metric dimensions are strictly bounded to protocol operation names, status values, and canonical error codes.

## 4. Structured logging (`[LoggerMessage]`)

All log events are emitted through source-generated `[LoggerMessage]` delegates with stable `EventId` values and structured property templates.

### Library Loggers (`src/`)

| Logger Class | Category (`ILogger<T>`) | EventIds | Diagnostic Scope |
|--------------|-------------------------|----------|------------------|
| `SurfaceManagerLog` | `Blazejewicz.A2Ui.Core.Surfaces.SurfaceManager` | `1`–`11` | Surface creation/deletion/clearing (`Information`), component/data-model updates and message dispatch (`Debug`), duplicate/unknown/missing-root/validation/data-model warnings (`Warning`). |
| `FunctionLog` | `Blazejewicz.A2Ui.Core.Functions.FunctionRegistry` | `1`–`2` | Unknown function lookup and function evaluation errors (`Warning`). |
| `RpcHandler.Log` | `Blazejewicz.A2Ui.Core.Rpc.RpcHandler` | `1`–`3` | Unhandled renderer function execution exception (`1`, `Error`), outbound RPC transport/handler dispatch failure (`2`, `Error`), and async renderer function execution/dispatch failure (`3`, `Error`). |
| `SseLog` | Caller `ILogger` (`SseEventParser.ParseAsync`) | `1` | Malformed or unknown SSE event line skipped (`Warning`). |
| `ToolCallArgsAccumulatorLog` | `Blazejewicz.AgUi.Protocol.ToolCallArgsAccumulator` | `1`–`4` | Tool-call accumulation start/completion (`Debug`), delta progress (`Trace`), and orphaned incomplete calls (`Warning`). |
| `CatalogRegistryLog` | `Blazejewicz.A2Ui.Core.Rendering.CatalogRegistry<TEntry>` | `1`–`2` | Control registration (`Debug`) and unknown component lookup misses (`Warning`). |
| `CheckEvaluator` | Evaluation context `ILogger` (`Blazejewicz.A2Ui.Core.Rendering.CheckEvaluator`) | `1` | Check condition evaluation failure warnings (`Warning`). |
| `ActionDispatcherLog` | Evaluation context `ILogger` (`Blazejewicz.A2Ui.Core.Rendering.ActionDispatcher`) | `15` | Component action evaluation failure warnings (`Warning`). |
| `EvaluationLog` | Evaluation session `ILogger` (`Blazejewicz.A2Ui.Core.Rendering.SurfaceEvaluationSession`) | `1`–`10` | Recursion depth, expression/function resolution, `formatString`, data-model write-back, and async RPC observation failure warnings (`Warning`). |
| `ImageLoaderLog` | `Blazejewicz.A2Ui.Avalonia.HttpA2UiImageLoader` | `1`–`4` | Oversized image skips (`1`), image load failures (`2`), blocked redirects (`3`), and blocked resolved relative URLs (`4`) (`Warning`). |
| `MediaLog` | `Blazejewicz.A2Ui.Avalonia.Catalog.Entries.ImageCatalogEntry` | `2` | Image loading failures caught by `ImageCatalogEntry` (`Warning`). |
| `ComposerSessionLog` | `Blazejewicz.A2Ui.Composer.ComposerBridgeSession` | `1`–`2` | Oversized inbound Composer messages dropped (`1`) and inbound deserialization failures (`2`) (`Warning`). |
| `RendererLog` | `Blazejewicz.A2Ui.Avalonia.A2UiRenderer` | `1`, `11`–`14` | Component rendering and template expansion (`Debug`); parent detach, unknown component, and cycle detection (`Warning`). |
| `BlazorRendererLog` | `Blazejewicz.A2Ui.Blazor.Components.A2UiSurface` *(passed to `A2UiNode` and catalog components via `A2UiComponentContext.Logger`)* | `1`–`6` | `1`: `RenderComponent` (`Debug`); `2`: `UnknownComponentTypeRendered` (`Warning`); `3`: `CyclicReferenceDetected` (`Warning`); `4`: `DispatcherActionFailed` (`Error`); `5`: `BlockedUnsafeUrl` (`Warning`); `6`: `InvalidSvgPath` (`Warning`). |
| `BridgeLog` | `Blazejewicz.A2Ui.AgUi.AgentEventBridge` | `1`–`10` | Processing loop start/completion (`Information`), event and tool-call dispatch (`Debug`), malformed/invalid message skips and missing tool-call IDs (`Warning`), and subscriber, UI dispatch, or stream failures (`Error`). |

### Sample Application Loggers (`samples/`)

| Logger Class | Category (`ILogger<T>`) | EventIds | Diagnostic Scope |
|--------------|-------------------------|----------|------------------|
| `A2AAgentClientLog` | `Blazejewicz.A2Ui.Avalonia.Shell.Services.A2AAgentClient` | `1`–`7`, `9`–`10` | Request start (`Information`), agent card and message extraction (`Debug`), empty/malformed responses (`Warning`), and transport or agent errors (`Error`). |
| `LoggingHttpMessageHandlerLog` | `Blazejewicz.A2Ui.Avalonia.Shell.Services.LoggingHttpMessageHandler` | `1`–`3` | HTTP request start and completion timing/byte counts (`Debug`) and transport failures (`Warning`). |
| `RequestSummaryLoggerLog` | `Blazejewicz.A2Ui.Avalonia.Shell.Services.RequestSummaryLogger` | `1` | Single-line request completion summary (`Information`) derived from stopped `A2A.SendMessage` activities. |
| `ShellViewModelLog` | `Blazejewicz.A2Ui.Avalonia.Shell.ViewModels.ShellViewModel` | `1`–`11` | Inbound message dispatch (`Debug`), query/action completion counts and action dispatch without user prompt text (`Information`), batch/agent-card/unknown-surface warnings (`Warning`), and query/action errors (`Error`). |
| `ShellWindowLog` | `Blazejewicz.A2Ui.Avalonia.Shell.Views.ShellWindow` | `1`–`2` | Shell initialization and user action handling failures (`Error`). |
| `GalleryDataLoaderLog` | `Blazejewicz.A2Ui.Avalonia.Gallery.Services.GalleryDataLoader` | `1` | `SpecsDirectoryEmpty`: no golden spec examples found in the `Specs` directory (`Warning`). |
| `GalleryViewModelLog` | `Blazejewicz.A2Ui.Avalonia.Gallery.ViewModels.GalleryViewModel` | `1` | Unexpected message processing failures (`Error`). |
| `GalleryWindowLog` | `Blazejewicz.A2Ui.Avalonia.Gallery.Views.GalleryWindow` | `1`–`2` | Missing `SurfaceHost` control warning (`Warning`) and gallery initialization failure (`Error`). |

### Ambient scope correlation (`BeginScope`)

* **Transport scope (`A2AAgentClient.SendInternalAsync`):** Attaches `CorrelationId` (`Guid.NewGuid().ToString("N")`) and `MessageId` to all logs emitted during an agent round-trip.
* **Surface scope (`SurfaceManager.Process`):** Attaches `SurfaceId` and `MessageType` to all logs emitted while processing a message envelope.

## 5. Sensitive data policy

| Log Level | Permitted Payload Content |
|-----------|---------------------------|
| `Information` and above | Structural metadata only (IDs, counts, status codes, durations). No user prompt text, form values, or raw JSON payloads. |
| `Debug` | Truncated previews only (first 200 characters of text queries). |
| `Trace` | Full wire payloads for local diagnostic debugging only. |
| Never | Authentication headers, API keys, and bearer tokens are never logged at any level. |

## 6. Testing telemetry (`Blazejewicz.A2Ui.TestHelpers`)

`Blazejewicz.A2Ui.TestHelpers` provides thread-safe in-memory capture utilities (`TestLoggerProvider` and `TestActivityListener`) used across core, AG-UI bridge, Avalonia renderer, and Blazor renderer test suites (`A2Ui.Core.Tests/TelemetryScenarioTests.cs`, `A2Ui.Core.Tests/RpcHandlerTests.cs`, `A2Ui.AgUi.Tests/AgentEventBridgeTests.cs`, `A2Ui.Avalonia.Tests/TelemetryScenarioTests.cs`, `A2Ui.Avalonia.Tests/ShellParityTests.cs`, and `A2Ui.Blazor.Tests/BlazorReactivityAndTelemetryTests.cs`) to assert telemetry contracts:

```csharp
using var loggerProvider = new TestLoggerProvider();
using var loggerFactory = loggerProvider.CreateFactory();
using var activityListener = new TestActivityListener("A2Ui.Core");

var surfaceManager = new SurfaceManager(loggerFactory);
surfaceManager.Process(createSurfaceMessage);

var log = Assert.Single(loggerProvider.Entries, e => e.EventId.Id == 1);
Assert.Equal("main-surface", log.Properties["SurfaceId"]);

var span = Assert.Single(
    activityListener.StoppedActivities,
    a => a.OperationName == "Surface.CreateSurface" && Equals(a.GetTagItem("a2ui.surface_id"), "main-surface"));
Assert.Equal(ActivityStatusCode.Unset, span.Status);
```
