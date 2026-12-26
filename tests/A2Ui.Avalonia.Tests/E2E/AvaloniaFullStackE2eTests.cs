using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using AGUI.Abstractions;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Blazejewicz.A2Ui.AgUi;
using Blazejewicz.A2Ui.Avalonia.Controls;
using Blazejewicz.A2Ui.Avalonia.Shell.Models;
using Blazejewicz.A2Ui.Avalonia.Shell.Services;
using Blazejewicz.A2Ui.Avalonia.Shell.ViewModels;
using Blazejewicz.A2Ui.Avalonia.Tests.Integration;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Actions;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.AgUi.Protocol.Transport;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using CoreUserActionEventArgs = Blazejewicz.A2Ui.Core.Actions.UserActionEventArgs;

namespace Blazejewicz.A2Ui.Avalonia.Tests.E2E;

public sealed class AvaloniaFullStackE2eTests
{
    private const string EndpointUrl = "http://localhost:19090/agent";

    [AvaloniaFact]
    public async Task AgUiChunkedSseStream_RendersLiveSurface_AndSubmitsTypedActionPayloadAsync()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;

        const string InitialJsonl =
            $$$$$$"""
            {"version":"1.0","createSurface":{"surfaceId":"booking-e2e","catalogId":"{{{{{{A2UiProtocol.BasicCatalogIdV10}}}}}}"}}
            {"version":"1.0","updateComponents":{"surfaceId":"booking-e2e","components":[{"id":"root","component":"Column","children":["status_txt","guest_input","btn_submit"]},{"id":"status_txt","component":"Text","text":{"@path":"/status"}},{"id":"guest_input","component":"TextField","label":"Guest name","value":{"@path":"/guestName"}},{"id":"btn_label","component":"Text","text":"Confirm"},{"id":"btn_submit","component":"Button","child":"btn_label","variant":"primary","action":{"event":{"name":"submit_guest","context":{"guestName":{"@path":"/guestName"}}}}}]}}
            {"version":"1.0","updateDataModel":{"surfaceId":"booking-e2e","value":{"status":"Draft","guestName":""}}}
            """;

        const string UpdatedJsonl =
            """{"version":"1.0","updateDataModel":{"surfaceId":"booking-e2e","path":"/status","value":"Confirmed for Ada Lovelace"}}""";

        string[] initialEvents = BuildToolCallSseEvents("run-1", "tc-init", "render_ui", InitialJsonl, splitArgs: true);
        string[] updateEvents = BuildToolCallSseEvents("run-2", "tc-ack", "update_surface", UpdatedJsonl, splitArgs: false);

        using var handler = new FakeAgentHttpHandler((_, callIndex, _) =>
            Task.FromResult(
                callIndex == 0
                    ? FakeAgentHttpHandler.SseResponse(initialEvents, chunkSize: 19)
                    : FakeAgentHttpHandler.SseResponse(updateEvents, chunkSize: 23)
            )
        );
        using var http = new HttpClient(handler);

        var manager = new SurfaceManager();
        using var bridge = new AgentEventBridge(manager, AvaloniaUiDispatcher.Instance);
        using var surfaceHost = new A2UiSurface();
        CoreUserActionEventArgs? capturedAction = null;

        manager.SurfaceCreated += (_, e) => surfaceHost.Surface = e.Surface;
        surfaceHost.UserAction += (_, e) => capturedAction = e;

        var window = new Window { Width = 800, Height = 600, Content = surfaceHost };
        window.Show();
        bridge.Start();
        try
        {
            using var startContent = new StringContent("""{"prompt":"Open booking"}""", Encoding.UTF8, "application/json");
            using HttpResponseMessage initResponse = await http.PostAsync(EndpointUrl, startContent, ct).ConfigureAwait(true);
            await PumpSseStreamAsync(initResponse, bridge, ct).ConfigureAwait(true);

            Surface surface = Assert.IsType<Surface>(manager.GetSurface("booking-e2e"));
            Control rootControl = Assert.IsAssignableFrom<Control>(surfaceHost.Content);
            List<TextBlock> initialTexts = GalleryTestHelper.FindAll<TextBlock>(rootControl);
            Assert.Contains(initialTexts, tb => tb.Text == "Draft");

            TextBox guestBox = Assert.Single(GalleryTestHelper.FindAll<TextBox>(rootControl));
            Button submitButton = Assert.Single(GalleryTestHelper.FindAll<Button>(rootControl));

            guestBox.Focus();
            window.KeyTextInput("Ada Lovelace");
            Dispatcher.UIThread.RunJobs();

            Assert.Equal("Ada Lovelace", surface.DataModel.Resolve(DynamicValue.FromPath("/guestName")));

            submitButton.Focus();
            window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();

            Assert.NotNull(capturedAction);
            string actionJson = A2UiActionSerializer.Serialize(capturedAction, surface);

            using var actionContent = new StringContent(actionJson, Encoding.UTF8, A2UiProtocol.MimeType);
            using HttpResponseMessage actionResponse = await http.PostAsync(EndpointUrl, actionContent, ct).ConfigureAwait(true);
            await PumpSseStreamAsync(actionResponse, bridge, ct).ConfigureAwait(true);

            IReadOnlyList<string> bodies = handler.RecordedBodies;
            Assert.Equal(2, bodies.Count);

            using JsonDocument postedDoc = JsonDocument.Parse(bodies[1]);
            JsonElement actionRoot = postedDoc.RootElement;
            Assert.Equal("1.0", actionRoot.GetProperty("version").GetString());
            JsonElement actionObj = actionRoot.GetProperty("action");
            Assert.Equal("submit_guest", actionObj.GetProperty("name").GetString());
            Assert.Equal("booking-e2e", actionObj.GetProperty("surfaceId").GetString());
            Assert.Equal("btn_submit", actionObj.GetProperty("sourceComponentId").GetString());
            Assert.Equal("Ada Lovelace", actionObj.GetProperty("context").GetProperty("guestName").GetString());

            Control updatedRoot = Assert.IsAssignableFrom<Control>(surfaceHost.Content);
            List<TextBlock> updatedTexts = GalleryTestHelper.FindAll<TextBlock>(updatedRoot);
            Assert.Contains(updatedTexts, tb => tb.Text == "Confirmed for Ada Lovelace");
        }
        finally
        {
            window.Close();
            await bridge.DisposeAsync().ConfigureAwait(true);
        }
    }

    [AvaloniaFact]
    public async Task A2AAgentClientAndShellViewModel_RoundTrip_UpdatesRenderedSurfaceAndPostsActionAsync()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;

        const string CreateSurfaceJson =
            $$$"""{"version":"1.0","createSurface":{"surfaceId":"greeting-e2e","catalogId":"{{{A2UiProtocol.BasicCatalogIdV10}}}","sendDataModel":true}}""";
        const string UpdateComponentsJson =
            """{"version":"1.0","updateComponents":{"surfaceId":"greeting-e2e","components":[{"id":"root","component":"Column","children":["greeting_txt","name_input","btn_confirm"]},{"id":"greeting_txt","component":"Text","text":{"@path":"/greeting"}},{"id":"name_input","component":"TextField","label":"Your name","value":{"@path":"/name"}},{"id":"btn_text","component":"Text","text":"Send"},{"id":"btn_confirm","component":"Button","child":"btn_text","action":{"event":{"name":"confirm_name","context":{"name":{"@path":"/name"}}}}}]}}""";
        const string InitialDataJson =
            """{"version":"1.0","updateDataModel":{"surfaceId":"greeting-e2e","value":{"greeting":"Waiting","name":""}}}""";
        const string ReplyDataJson =
            """{"version":"1.0","updateDataModel":{"surfaceId":"greeting-e2e","path":"/greeting","value":"Welcome, Grace"}}""";

        using var handler = new FakeAgentHttpHandler((_, callIndex, _) =>
            Task.FromResult(
                callIndex == 0
                    ? FakeAgentHttpHandler.A2UiJsonRpcTaskResponse(
                        "ctx-e2e-1",
                        CreateSurfaceJson,
                        UpdateComponentsJson,
                        InitialDataJson
                    )
                    : FakeAgentHttpHandler.A2UiJsonRpcTaskResponse("ctx-e2e-1", ReplyDataJson)
            )
        );
        using var http = new HttpClient(handler);
        var manager = new SurfaceManager();
        var client = new A2AAgentClient(
            http,
            new AgentConfig(EndpointUrl, "Test Agent", "Ask..."),
            NullLogger<A2AAgentClient>.Instance,
            manager
        );
        using var vm = new ShellViewModel(client, manager, NullLogger<ShellViewModel>.Instance);
        using var surfaceHost = new A2UiSurface();
        CoreUserActionEventArgs? capturedAction = null;
        surfaceHost.UserAction += (_, e) => capturedAction = e;

        var window = new Window { Width = 800, Height = 600, Content = surfaceHost };
        window.Show();
        try
        {
            vm.PromptText = "Open greeting form";
            await vm.SendCommand.ExecuteAsync(ct).ConfigureAwait(true);

            Assert.Single(vm.Surfaces);
            surfaceHost.Surface = vm.Surfaces[0];
            Dispatcher.UIThread.RunJobs();

            Control rootControl = Assert.IsAssignableFrom<Control>(surfaceHost.Content);
            Assert.Contains(GalleryTestHelper.FindAll<TextBlock>(rootControl), tb => tb.Text == "Waiting");

            TextBox nameBox = Assert.Single(GalleryTestHelper.FindAll<TextBox>(rootControl));
            Button confirmButton = Assert.Single(GalleryTestHelper.FindAll<Button>(rootControl));

            nameBox.Focus();
            window.KeyTextInput("Grace");
            Dispatcher.UIThread.RunJobs();

            confirmButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, confirmButton));
            Dispatcher.UIThread.RunJobs();

            Assert.NotNull(capturedAction);
            await vm.HandleUserActionAsync(capturedAction, ct).ConfigureAwait(true);
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(2, handler.RecordedBodies.Count);
            using JsonDocument secondRequestDoc = JsonDocument.Parse(handler.RecordedBodies[1]);
            JsonElement message = secondRequestDoc.RootElement.GetProperty("params").GetProperty("message");
            Assert.Equal("ctx-e2e-1", message.GetProperty("contextId").GetString());

            JsonElement dataPart = message.GetProperty("parts")[0];
            Assert.Equal("data", dataPart.GetProperty("kind").GetString());
            Assert.Equal(A2UiProtocol.MimeType, dataPart.GetProperty("metadata").GetProperty("mimeType").GetString());

            JsonElement payload = dataPart.GetProperty("data");
            Assert.Equal("1.0", payload.GetProperty("version").GetString());
            Assert.Equal("confirm_name", payload.GetProperty("action").GetProperty("name").GetString());
            Assert.Equal("Grace", payload.GetProperty("action").GetProperty("context").GetProperty("name").GetString());

            Control updatedRoot = Assert.IsAssignableFrom<Control>(surfaceHost.Content);
            Assert.Contains(GalleryTestHelper.FindAll<TextBlock>(updatedRoot), tb => tb.Text == "Welcome, Grace");
        }
        finally
        {
            window.Close();
        }
    }

    private static async Task PumpSseStreamAsync(
        HttpResponseMessage response,
        AgentEventBridge bridge,
        CancellationToken ct
    )
    {
        response.EnsureSuccessStatusCode();
        using Stream stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(true);
        await foreach (BaseEvent evt in SseEventParser.ParseAsync(stream, cancellationToken: ct).ConfigureAwait(true))
        {
            await bridge.WriteEventAsync(evt, ct).ConfigureAwait(true);
        }

        await bridge.FlushAsync(ct).ConfigureAwait(true);
        Dispatcher.UIThread.RunJobs();
    }

    private static string[] BuildToolCallSseEvents(
        string runId,
        string toolCallId,
        string toolCallName,
        string jsonlPayload,
        bool splitArgs
    )
    {
        var events = new List<string>
        {
            new JsonObject
            {
                ["type"] = "RUN_STARTED",
                ["threadId"] = "thread-e2e",
                ["runId"] = runId,
            }.ToJsonString(),
            new JsonObject
            {
                ["type"] = "TOOL_CALL_START",
                ["toolCallId"] = toolCallId,
                ["toolCallName"] = toolCallName,
            }.ToJsonString(),
        };

        if (splitArgs && jsonlPayload.Length > 40)
        {
            int midpoint = jsonlPayload.Length / 2;
            events.Add(
                new JsonObject
                {
                    ["type"] = "TOOL_CALL_ARGS",
                    ["toolCallId"] = toolCallId,
                    ["delta"] = jsonlPayload[..midpoint],
                }.ToJsonString()
            );
            events.Add(
                new JsonObject
                {
                    ["type"] = "TOOL_CALL_ARGS",
                    ["toolCallId"] = toolCallId,
                    ["delta"] = jsonlPayload[midpoint..],
                }.ToJsonString()
            );
        }
        else
        {
            events.Add(
                new JsonObject
                {
                    ["type"] = "TOOL_CALL_ARGS",
                    ["toolCallId"] = toolCallId,
                    ["delta"] = jsonlPayload,
                }.ToJsonString()
            );
        }

        events.Add(
            new JsonObject
            {
                ["type"] = "TOOL_CALL_END",
                ["toolCallId"] = toolCallId,
            }.ToJsonString()
        );
        events.Add(
            new JsonObject
            {
                ["type"] = "RUN_FINISHED",
                ["threadId"] = "thread-e2e",
                ["runId"] = runId,
            }.ToJsonString()
        );

        return [.. events];
    }
}
