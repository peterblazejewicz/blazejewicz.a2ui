using System.Text.Json;

namespace Blazejewicz.A2Ui.Composer.Tests;

internal sealed class FakeComposerTransport : IComposerBridgeTransport
{
    private Func<string, ValueTask>? _inbound;

    public List<string> CallOrder { get; } = [];
    public IReadOnlyList<string> AllowedOrigins { get; private set; } = [];
    public int MaxInboundMessageBytes { get; private set; }
    public List<JsonDocument> PostedMessages { get; } = [];
    public List<(bool ContentReady, int? Height, int? Width)> ResizeReports { get; } = [];
    public List<string> ThemeUpdates { get; } = [];
    public bool Disposed { get; private set; }

    public ValueTask InitializeAsync(
        IReadOnlyList<string> allowedOrigins,
        int maxInboundMessageBytes,
        Func<string, ValueTask> onInboundMessageJson,
        CancellationToken cancellationToken = default
    )
    {
        this.CallOrder.Add("initialize");
        this.AllowedOrigins = allowedOrigins;
        this.MaxInboundMessageBytes = maxInboundMessageBytes;
        this._inbound = onInboundMessageJson;
        return ValueTask.CompletedTask;
    }

    public ValueTask PostMessageAsync(string messageJson, CancellationToken cancellationToken = default)
    {
        var doc = JsonDocument.Parse(messageJson);
        string? type = doc.RootElement.TryGetProperty("type", out JsonElement t) ? t.GetString() : null;
        this.CallOrder.Add($"post:{type}");
        this.PostedMessages.Add(doc);
        return ValueTask.CompletedTask;
    }

    public ValueTask ReportSurfaceResizeAsync(
        bool contentReady,
        int? explicitHeight = null,
        int? explicitWidth = null,
        CancellationToken cancellationToken = default
    )
    {
        this.CallOrder.Add($"resize:{contentReady}");
        this.ResizeReports.Add((contentReady, explicitHeight, explicitWidth));
        return ValueTask.CompletedTask;
    }

    public ValueTask SetDocumentThemeAsync(string theme, CancellationToken cancellationToken = default)
    {
        this.ThemeUpdates.Add(theme);
        return ValueTask.CompletedTask;
    }

    public ValueTask SimulateInboundAsync(string json) =>
        this._inbound?.Invoke(json) ?? ValueTask.CompletedTask;

    public ValueTask DisposeAsync()
    {
        this.Disposed = true;
        foreach (JsonDocument doc in this.PostedMessages)
        {
            doc.Dispose();
        }

        this.PostedMessages.Clear();
        return ValueTask.CompletedTask;
    }

    public JsonElement? FindLastByType(string type)
    {
        for (int i = this.PostedMessages.Count - 1; i >= 0; i--)
        {
            JsonElement root = this.PostedMessages[i].RootElement;
            if (root.TryGetProperty("type", out JsonElement t) && t.GetString() == type)
            {
                return root;
            }
        }

        return null;
    }
}
