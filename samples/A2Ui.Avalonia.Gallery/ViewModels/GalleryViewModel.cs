using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using Avalonia.Styling;
using Blazejewicz.A2Ui.Avalonia.Gallery.Models;
using Blazejewicz.A2Ui.Avalonia.Gallery.Services;
using Blazejewicz.A2Ui.Core.Actions;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Rendering;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.Gallery.Shared.KitchenSink;
using Blazejewicz.A2Ui.Gallery.Shared.Payloads;
using Blazejewicz.A2Ui.Gallery.Shared.Snippets;
using Blazejewicz.A2Ui.Gallery.Shared.Telemetry;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using CoreUserActionEventArgs = Blazejewicz.A2Ui.Core.Actions.UserActionEventArgs;

namespace Blazejewicz.A2Ui.Avalonia.Gallery.ViewModels;

public sealed partial class GalleryViewModel : ObservableObject, IDisposable
{
    private readonly SurfaceManager _manager;
    private readonly GalleryDataLoader _dataLoader;
    private readonly ILogger<GalleryViewModel> _logger;
    private readonly GalleryTelemetryCollector? _telemetryCollector;
    private readonly List<DemoItem> _allItems = [];

    public GalleryViewModel(
        SurfaceManager manager,
        GalleryDataLoader dataLoader,
        ILogger<GalleryViewModel> logger,
        GalleryTelemetryCollector? telemetryCollector = null
    )
    {
        this._manager = manager;
        this._dataLoader = dataLoader;
        this._logger = logger;
        this._telemetryCollector = telemetryCollector;

        this._manager.SurfaceCreated += this.OnSurfaceCreated;
        this._manager.SurfaceDeleted += this.OnSurfaceDeleted;
        this._manager.ComponentsUpdated += this.OnComponentsUpdated;
        this._manager.DataModelUpdated += this.OnDataModelUpdated;
        this._manager.DiagnosticReported += this.OnDiagnosticReported;
    }

    // ── State ──────────────────────────────────────────────

    [ObservableProperty]
    private string _selectedProtocolVersion = "v1.0";

    [ObservableProperty]
    private string _searchText = string.Empty;

    public ObservableCollection<string> AvailableProtocolVersions { get; } = ["v1.0", "v0.9.1"];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TotalMessageCount))]
    [NotifyPropertyChangedFor(nameof(CanAdvance))]
    private DemoItem? _selectedItem;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanAdvance))]
    [NotifyPropertyChangedFor(nameof(SurfacePlaceholder))]
    [NotifyPropertyChangedFor(nameof(ShowPlaceholder))]
    [NotifyCanExecuteChangedFor(nameof(StepOneCommand))]
    [NotifyCanExecuteChangedFor(nameof(StepAllCommand))]
    private int _processedMessageCount;

    [ObservableProperty]
    private string _currentDataModelJson = "{}";

    [ObservableProperty]
    private string _liveJsonText = string.Empty;

    [ObservableProperty]
    private string _payloadLinkInput = string.Empty;

    [ObservableProperty]
    private string? _payloadErrorMessage;

    [ObservableProperty]
    private string? _shareStatusMessage;

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ThemeToggleLabel))]
    [NotifyPropertyChangedFor(nameof(ActiveThemeVariant))]
    private bool _isDarkTheme;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PresetToggleLabel))]
    private bool _useComposerPreset;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FluentThemeToggleLabel))]
    private bool _useClassicFluentTheme;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CustomCatalogToggleLabel))]
    private bool _useCustomCatalog;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SurfacePlaceholder))]
    [NotifyPropertyChangedFor(nameof(ShowPlaceholder))]
    private Surface? _activeSurface;

    [ObservableProperty]
    private GalleryTelemetrySnapshot _telemetrySnapshot = new([], 0, 0, 0);

    /// <summary>
    /// Tracks whether the active surface has renderable components.
    /// Set to true when ComponentsUpdated fires; reset on surface change.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowPlaceholder))]
    private bool _hasComponents;

    public ObservableCollection<DemoItem> DemoItems { get; } = [];
    public ObservableCollection<string> ActionLogs { get; } = [];
    public ObservableCollection<string> TelemetryLogs { get; } = [];

    // ── Computed ───────────────────────────────────────────

    public int TotalMessageCount => this.SelectedItem?.MessageCount ?? 0;

    public string ThemeToggleLabel => this.IsDarkTheme ? "Light mode" : "Dark mode";

    public string PresetToggleLabel => this.UseComposerPreset ? "Preset: Composer" : "Preset: Fluent 2";

    public string FluentThemeToggleLabel => this.UseClassicFluentTheme ? "Theme: Fluent" : "Theme: Fluent 2";

    public string CustomCatalogToggleLabel => this.UseCustomCatalog ? "Custom Catalog: On" : "Custom Catalog: Off";

    public ThemeVariant ActiveThemeVariant => this.IsDarkTheme ? ThemeVariant.Dark : ThemeVariant.Light;

    public string BlazorHostCode =>
        GalleryHostCodeSamples.BlazorQuickstartCSharp + "\n\n" + GalleryHostCodeSamples.BlazorQuickstartRazor;

    public string AvaloniaHostCode =>
        GalleryHostCodeSamples.AvaloniaQuickstartCSharp + "\n\n" + GalleryHostCodeSamples.AvaloniaQuickstartAxaml;

    public string TelemetrySummary =>
        $"Errors: {this.TelemetrySnapshot.ErrorCount}  |  Ops: {this.TelemetrySnapshot.SurfaceOperationCount}  |  Active: {this.TelemetrySnapshot.ActiveSurfaces}  |  Spans: {this.TelemetrySnapshot.Entries.Count}/{GalleryTelemetryCollector.MaxEntries}";

    public bool CanAdvance =>
        this.SelectedItem is not null && this.ProcessedMessageCount < this.SelectedItem.MessageCount;

    public bool ShowPlaceholder => this.ActiveSurface is null || !this.HasComponents;

    public string SurfacePlaceholder =>
        this.ProcessedMessageCount == 0
            ? "Surface not initialized. Click '+1 Message' to begin."
            : "Loading surface...";

    // ── Commands ──────────────────────────────────────────

    [RelayCommand(CanExecute = nameof(CanAdvance))]
    private void StepOne() => this.AdvanceMessages(count: 1);

    [RelayCommand(CanExecute = nameof(CanAdvance))]
    private void StepAll() => this.AdvanceMessages(all: true);

    [RelayCommand]
    private void Reset() => this.ResetSurface();

    [RelayCommand]
    private void ToggleTheme() => this.IsDarkTheme = !this.IsDarkTheme;

    [RelayCommand]
    private void TogglePreset() => this.UseComposerPreset = !this.UseComposerPreset;

    [RelayCommand]
    private void ToggleFluentTheme() => this.UseClassicFluentTheme = !this.UseClassicFluentTheme;

    [RelayCommand]
    private void ToggleCustomCatalog()
    {
        this.UseCustomCatalog = !this.UseCustomCatalog;
        if (this.UseCustomCatalog)
        {
            this.LoadMessagesItem(
                id: "sample-metrics",
                title: "Custom Catalog Sample (MetricCard & RatingBar)",
                description: "Mixed Basic Catalog v1 and custom @catalogId components.",
                messages: GalleryKitchenSink.CreateCustomCatalogDemoMessages());
        }
        else if (this.DemoItems.Count > 0)
        {
            this.SelectedItem = this.DemoItems[0];
        }
    }

    [RelayCommand]
    private void LoadKitchenSink()
    {
        this.UseCustomCatalog = false;
        IReadOnlyList<string> messages = GalleryKitchenSink.CreateBasicCatalogMessages();
        int componentCount = GalleryKitchenSink.LoadBasicCatalogComponentNames().Count;
        this.LoadMessagesItem(
            id: "kitchen-sink-basic",
            title: "Kitchen Sink — All Basic Catalog v1 Components",
            description: $"Dynamically derived from catalogs/basic/v1/catalog.json ({componentCount} components).",
            messages: messages);
    }

    [RelayCommand]
    private void ApplyLiveJson()
    {
        this.ShareStatusMessage = null;
        if (!GalleryPayloadCodec.TryParseMessages(this.LiveJsonText, out IReadOnlyList<string> messages, out string? error))
        {
            this.PayloadErrorMessage = error;
            return;
        }

        this.PayloadErrorMessage = null;
        this.UseCustomCatalog = false;
        this.LoadMessagesItem(
            id: "live-json",
            title: "Live JSON Playground",
            description: $"{messages.Count} message(s) loaded from editor.",
            messages: messages);
    }

    [RelayCommand]
    private void LoadPayloadLink()
    {
        this.ShareStatusMessage = null;
        GalleryPayloadDecodeResult result = GalleryPayloadCodec.Decode(this.PayloadLinkInput);
        if (!result.IsSuccess || result.PayloadJson is null)
        {
            this.PayloadErrorMessage = result.ErrorMessage ?? "Invalid #payload= link.";
            return;
        }

        this.LiveJsonText = result.PayloadJson;
        this.ApplyLiveJson();
    }

    public string BuildShareablePlaygroundUrl()
    {
        string url = GalleryPayloadCodec.BuildPlaygroundUrl(this.LiveJsonText);
        this.PayloadLinkInput = url;
        this.ShareStatusMessage = "Shareable /playground/#payload= URL generated.";
        return url;
    }

    [RelayCommand]
    private void RefreshTelemetry()
    {
        if (this._telemetryCollector is null)
        {
            return;
        }

        this.TelemetrySnapshot = this._telemetryCollector.GetSnapshot();
        this.OnPropertyChanged(nameof(this.TelemetrySummary));
        this.TelemetryLogs.Clear();
        foreach (GalleryTelemetryEntry entry in this.TelemetrySnapshot.Entries)
        {
            this.TelemetryLogs.Add(
                $"[{entry.SourceName}] {entry.Name} ({entry.DurationMs.ToString("F2", CultureInfo.InvariantCulture)} ms) surface={entry.SurfaceId ?? "-"} status={entry.Status}");
        }
    }

    [RelayCommand]
    private void ClearTelemetry()
    {
        this._telemetryCollector?.Clear();
        this.RefreshTelemetry();
    }

    // ── Initialization ────────────────────────────────────

    partial void OnSelectedProtocolVersionChanged(string value)
    {
        _ = value;
        this.FilterDemoItems();
    }

    partial void OnSearchTextChanged(string value)
    {
        _ = value;
        this.FilterDemoItems();
    }

    public async Task InitializeAsync(CancellationToken ct = default)
    {
        this.IsLoading = true;
        try
        {
            IReadOnlyList<DemoItem> items = await this._dataLoader.LoadAsync(ct).ConfigureAwait(true);
            this._allItems.Clear();
            this._allItems.AddRange(items);
            this.FilterDemoItems();
            this.RefreshTelemetry();
        }
        finally
        {
            this.IsLoading = false;
        }
    }

    private void FilterDemoItems()
    {
        this.ResetSurface();
        this.SelectedItem = null;
        this.DemoItems.Clear();

        var matched = this._allItems
            .Where(item =>
                item.ProtocolVersion == this.SelectedProtocolVersion
                && (string.IsNullOrWhiteSpace(this.SearchText)
                    || item.Title.Contains(this.SearchText, StringComparison.OrdinalIgnoreCase)
                    || item.Filename.Contains(this.SearchText, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        for (int i = 0; i < matched.Count; i++)
        {
            this.DemoItems.Add(matched[i] with { Title = $"{i + 1}. {StripLeadingNumber(matched[i].Title)}" });
        }

        this.SelectedItem = this.DemoItems.Count > 0 ? this.DemoItems[0] : null;
    }

    private void LoadMessagesItem(string id, string title, string description, IReadOnlyList<string> messages)
    {
        this.PayloadErrorMessage = null;
        this.LiveJsonText = "[\n" + string.Join(",\n", messages) + "\n]";
        this.SelectedItem = new DemoItem(
            Id: id,
            Title: title,
            Filename: $"{id}.json",
            Description: description,
            Messages: [],
            IsBasic: true,
            ProtocolVersion: "v1.0",
            RawJsonMessages: messages);
    }

    private static string StripLeadingNumber(string title)
    {
        int dot = title.IndexOf(". ", StringComparison.Ordinal);
        if (dot > 0 && int.TryParse(title[..dot], out _))
        {
            return title[(dot + 2)..];
        }

        return title;
    }

    // ── Item selection ────────────────────────────────────

    partial void OnSelectedItemChanged(DemoItem? value)
    {
        if (value is null)
        {
            return;
        }

        if (!string.Equals(value.Id, "sample-metrics", StringComparison.Ordinal))
        {
            this.UseCustomCatalog = false;
        }

        if (value.RawJsonMessages is { Count: > 0 } raw)
        {
            this.LiveJsonText = "[\n" + string.Join(",\n", raw) + "\n]";
        }

        this.ResetSurface();
        this.AdvanceMessages(all: true);
    }

    // ── Message processing ────────────────────────────────

    private void AdvanceMessages(bool all = false, int count = 0)
    {
        DemoItem? item = this.SelectedItem;
        if (item is null)
        {
            return;
        }

        int start = this.ProcessedMessageCount;
        int end = all ? item.MessageCount : Math.Min(start + count, item.MessageCount);

        for (int i = start; i < end; i++)
        {
            try
            {
                if (item.RawJsonMessages is { Count: > 0 } rawList && i < rawList.Count)
                {
                    this._manager.Process(rawList[i]);
                }
                else
                {
                    this._manager.Process(item.Messages[i]);
                }
            }
            catch (Exception ex) when (ex is JsonException or InvalidOperationException or A2UiMessageValidationException)
            {
                this.ActionLogs.Insert(0, $"[Error] Failed to process message {i}: {ex.Message}");
            }
            catch (Exception ex)
            {
                this.ActionLogs.Insert(
                    0,
                    $"[Error] Unexpected failure processing message {i}: {ex.GetType().Name}: {ex.Message}"
                );
                GalleryViewModelLog.UnexpectedMessageProcessingError(this._logger, ex, i);
            }
        }

        this.ProcessedMessageCount = end;
        this.RefreshTelemetry();
    }

    private void ResetSurface()
    {
        this._manager.Clear();

        this.ProcessedMessageCount = 0;
        this.CurrentDataModelJson = "{}";
        this.ActionLogs.Clear();
        this.HasComponents = false;
        this.ActiveSurface = null;
    }

    public void RefreshDataModelJson(DataModelChangedEventArgs? change = null)
    {
        if (change is not null)
        {
            this.ActionLogs.Insert(0, $"DATA: {change.SurfaceId} {change.Path}");
        }

        if (this.ActiveSurface is { } surface)
        {
            this.UpdateDataModelJson(surface);
        }

        this.RefreshTelemetry();
    }

    // ── Action logging ────────────────────────────────────

    public void LogAction(CoreUserActionEventArgs e)
    {
        string time = DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
        Surface? surface = this._manager.GetSurface(e.SurfaceId) ?? this.ActiveSurface;

        string entry;
        if (surface is not null)
        {
            string rawJson = A2UiActionSerializer.Serialize(e, surface);
            try
            {
                using JsonDocument doc = JsonDocument.Parse(rawJson);
                using var ms = new MemoryStream();
                using (var writer = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = true }))
                {
                    if (surface.SendDataModel)
                    {
                        Dictionary<string, JsonElement> metadata = A2UiActionSerializer.BuildDataModelMetadata(surface);
                        writer.WriteStartObject();
                        foreach (JsonProperty prop in doc.RootElement.EnumerateObject())
                        {
                            prop.WriteTo(writer);
                        }

                        foreach (var (key, value) in metadata)
                        {
                            writer.WritePropertyName(key);
                            value.WriteTo(writer);
                        }

                        writer.WriteEndObject();
                    }
                    else
                    {
                        doc.RootElement.WriteTo(writer);
                    }
                }

                string json = System.Text.Encoding.UTF8.GetString(ms.ToArray());
                entry = $"[{time}] Action dispatched: {e.SurfaceId}\n{json}";
            }
            catch (JsonException)
            {
                entry = $"[{time}] Action dispatched: {e.SurfaceId}\n{rawJson}";
            }
        }
        else
        {
            entry = $"[{time}] Action: {e.ActionName} on {e.SurfaceId}";
        }

        this.ActionLogs.Insert(0, entry);
        this.RefreshTelemetry();
    }

    // ── SurfaceManager event handlers ─────────────────────

    private void OnSurfaceCreated(object? sender, SurfaceCreatedEventArgs e)
    {
        this.ActiveSurface = e.Surface;
        this.HasComponents = e.Surface.Components.Count > 0;
        this.UpdateDataModelJson(e.Surface);
    }

    private void OnSurfaceDeleted(object? sender, SurfaceDeletedEventArgs e)
    {
        if (this.ActiveSurface?.SurfaceId == e.Surface.SurfaceId)
        {
            this.HasComponents = false;
            this.ActiveSurface = null;
        }
    }

    private void OnComponentsUpdated(object? sender, ComponentsUpdatedEventArgs e)
    {
        this.HasComponents = true;
        this.UpdateDataModelJson(e.Surface);
    }

    private void OnDataModelUpdated(object? sender, DataModelUpdatedEventArgs e) =>
        this.UpdateDataModelJson(e.Surface);

    private void OnDiagnosticReported(object? sender, A2UiDiagnostic diagnostic) =>
        this.ActionLogs.Insert(0, $"DIAGNOSTIC [{diagnostic.Code}]: {diagnostic.Message}");

    private void UpdateDataModelJson(Surface surface) =>
        this.CurrentDataModelJson = surface.DataModel.ToJson(indented: true);

    public void Dispose()
    {
        this._manager.SurfaceCreated -= this.OnSurfaceCreated;
        this._manager.SurfaceDeleted -= this.OnSurfaceDeleted;
        this._manager.ComponentsUpdated -= this.OnComponentsUpdated;
        this._manager.DataModelUpdated -= this.OnDataModelUpdated;
        this._manager.DiagnosticReported -= this.OnDiagnosticReported;
    }
}

internal static partial class GalleryViewModelLog
{
    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Error,
        Message = "Unexpected exception processing message {Index}"
    )]
    public static partial void UnexpectedMessageProcessingError(ILogger logger, Exception ex, int index);
}
