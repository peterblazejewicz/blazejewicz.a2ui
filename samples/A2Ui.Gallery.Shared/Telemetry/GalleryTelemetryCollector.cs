using System.Diagnostics;
using System.Diagnostics.Metrics;
using Blazejewicz.A2Ui.Core;

namespace Blazejewicz.A2Ui.Gallery.Shared.Telemetry;

/// <summary>Single captured diagnostic span entry displayed in the gallery telemetry panel.</summary>
public sealed record GalleryTelemetryEntry(
    DateTimeOffset TimestampUtc,
    string SourceName,
    string Name,
    double DurationMs,
    string? SurfaceId,
    string? CatalogId,
    string Status
);

/// <summary>Immutable snapshot of captured telemetry spans and cumulative metric counters.</summary>
public sealed record GalleryTelemetrySnapshot(
    IReadOnlyList<GalleryTelemetryEntry> Entries,
    long ErrorCount,
    long SurfaceOperationCount,
    long ActiveSurfaces
);

/// <summary>
/// In-process diagnostic listener subscribing to the five A2UI library <see cref="ActivitySource"/>s
/// and the <c>A2Ui.Core</c> <see cref="Meter"/> without any network exporter.
/// </summary>
public sealed class GalleryTelemetryCollector : IDisposable
{
    /// <summary>Maximum number of span entries retained in the ring buffer (oldest evicted first).</summary>
    public const int MaxEntries = 100;

    private static readonly HashSet<string> s_sourceNames = new(StringComparer.Ordinal)
    {
        A2UiTelemetry.ActivitySourceName,
        "A2Ui.Avalonia.Renderer",
        "A2Ui.Blazor.Renderer",
        "A2Ui.AgUi",
        "AgUi.Protocol",
    };

    private readonly Lock _lock = new();
    private readonly LinkedList<GalleryTelemetryEntry> _entries = [];
    private readonly ActivityListener _activityListener;
    private readonly MeterListener _meterListener;

    private long _errorCount;
    private long _surfaceOperationCount;
    private long _activeSurfaces;

    /// <summary>Raised whenever a new span or metric measurement is recorded.</summary>
    public event Action? Updated;

    /// <summary>Starts listening to A2UI <see cref="ActivitySource"/> and <see cref="Meter"/> streams.</summary>
    public GalleryTelemetryCollector()
    {
        this._activityListener = new ActivityListener
        {
            ShouldListenTo = static source => s_sourceNames.Contains(source.Name),
            Sample = static (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = this.OnActivityStopped,
        };
        ActivitySource.AddActivityListener(this._activityListener);

        this._meterListener = new MeterListener
        {
            InstrumentPublished = static (instrument, listener) =>
            {
                if (string.Equals(instrument.Meter.Name, A2UiTelemetry.MeterName, StringComparison.Ordinal)
                    && instrument.Name is A2UiTelemetry.ErrorsInstrumentName
                        or A2UiTelemetry.SurfaceOperationsInstrumentName
                        or A2UiTelemetry.ActiveSurfacesInstrumentName)
                {
                    listener.EnableMeasurementEvents(instrument);
                }
            },
        };
        this._meterListener.SetMeasurementEventCallback<long>(this.OnLongMeasurement);
        this._meterListener.SetMeasurementEventCallback<int>(this.OnIntMeasurement);
        this._meterListener.Start();
    }

    /// <summary>Returns a thread-safe snapshot ordered newest-first.</summary>
    public GalleryTelemetrySnapshot GetSnapshot()
    {
        lock (this._lock)
        {
            return new GalleryTelemetrySnapshot(
                [.. this._entries],
                this._errorCount,
                this._surfaceOperationCount,
                this._activeSurfaces
            );
        }
    }

    /// <summary>Clears captured span entries and resets local metric counters.</summary>
    public void Clear()
    {
        lock (this._lock)
        {
            this._entries.Clear();
            this._errorCount = 0;
            this._surfaceOperationCount = 0;
            this._activeSurfaces = 0;
        }

        this.Updated?.Invoke();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        this._activityListener.Dispose();
        this._meterListener.Dispose();
    }

    private void OnActivityStopped(Activity activity)
    {
        string? surfaceId = activity.GetTagItem("a2ui.surface_id")?.ToString();
        string? catalogId = activity.GetTagItem("a2ui.catalog_id")?.ToString();
        DateTimeOffset endUtc = activity.StartTimeUtc == default
            ? DateTimeOffset.UtcNow
            : new DateTimeOffset(activity.StartTimeUtc + activity.Duration, TimeSpan.Zero);

        var entry = new GalleryTelemetryEntry(
            TimestampUtc: endUtc,
            SourceName: activity.Source.Name,
            Name: activity.OperationName,
            DurationMs: activity.Duration.TotalMilliseconds,
            SurfaceId: surfaceId,
            CatalogId: catalogId,
            Status: activity.Status.ToString()
        );

        lock (this._lock)
        {
            this._entries.AddFirst(entry);
            while (this._entries.Count > MaxEntries)
            {
                this._entries.RemoveLast();
            }
        }

        this.Updated?.Invoke();
    }

    private void OnLongMeasurement(
        Instrument instrument,
        long measurement,
        ReadOnlySpan<KeyValuePair<string, object?>> tags,
        object? state
    )
    {
        lock (this._lock)
        {
            switch (instrument.Name)
            {
                case A2UiTelemetry.ErrorsInstrumentName:
                    this._errorCount += measurement;
                    break;
                case A2UiTelemetry.SurfaceOperationsInstrumentName:
                    this._surfaceOperationCount += measurement;
                    break;
                case A2UiTelemetry.ActiveSurfacesInstrumentName:
                    this._activeSurfaces += measurement;
                    break;
                default:
                    return;
            }
        }

        this.Updated?.Invoke();
    }

    private void OnIntMeasurement(
        Instrument instrument,
        int measurement,
        ReadOnlySpan<KeyValuePair<string, object?>> tags,
        object? state
    ) => this.OnLongMeasurement(instrument, measurement, tags, state);
}
