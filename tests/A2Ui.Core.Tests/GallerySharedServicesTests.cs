using System;
using System.Buffers.Text;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.Gallery.Shared.Corpus;
using Blazejewicz.A2Ui.Gallery.Shared.KitchenSink;
using Blazejewicz.A2Ui.Gallery.Shared.Payloads;
using Blazejewicz.A2Ui.Gallery.Shared.Snippets;
using Blazejewicz.A2Ui.Gallery.Shared.Telemetry;

namespace Blazejewicz.A2Ui.Core.Tests;

// The telemetry collector records the whole process, so no other test may run at the same time.
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class GallerySharedServicesCollection
{
    public const string Name = "GallerySharedServices";
}

[Collection(GallerySharedServicesCollection.Name)]
public sealed class GallerySharedServicesTests
{
    [Fact]
    public void GalleryCorpusLoader_LoadAll_Returns79NormalizedExamplesAndRoundTripsJson()
    {
        // Act
        IReadOnlyList<GalleryExampleItem> items = GalleryCorpusLoader.LoadAll();

        // Assert
        Assert.Equal(79, items.Count);
        Assert.Equal(7, items.Count(i => !i.IsBasic && i.ProtocolVersion == A2UiProtocol.Version091));
        Assert.Equal(36, items.Count(i => i.IsBasic && i.ProtocolVersion == A2UiProtocol.Version091));
        Assert.Equal(36, items.Count(i => i.IsBasic && i.ProtocolVersion == "v1.0"));

        Assert.All(items, item =>
        {
            Assert.False(string.IsNullOrWhiteSpace(item.Id));
            Assert.False(string.IsNullOrWhiteSpace(item.Name));
            Assert.False(string.IsNullOrWhiteSpace(item.Title));
            Assert.False(string.IsNullOrWhiteSpace(item.Filename));
            Assert.False(string.IsNullOrWhiteSpace(item.Description));
            Assert.NotEmpty(item.RawJsonMessages);
        });

        // Verify leading-digit stripping and envelope description parsing against golden examples.
        GalleryExampleItem simpleText = Assert.Single(items, i => i.Name == "minimal/1_simple_text.json");
        Assert.Equal("Simple Text", simpleText.Title);
        Assert.Equal("example_1", simpleText.Id);
        Assert.Equal("Basic text rendering", simpleText.Description);

        // Non-v1.0 examples without createSurface must have one synthesized at index 0.
        Assert.All(
            items.Where(i => i.ProtocolVersion == A2UiProtocol.Version091),
            item =>
            {
                using JsonDocument firstDoc = JsonDocument.Parse(item.RawJsonMessages[0]);
                Assert.True(firstDoc.RootElement.TryGetProperty("createSurface", out _), $"Missing createSurface in {item.Name}");
            });

        // AOT-safe GalleryJsonContext round-trip.
        string json = JsonSerializer.Serialize(items, GalleryJsonContext.Default.IReadOnlyListGalleryExampleItem);
        GalleryExampleItem[]? roundTripped = JsonSerializer.Deserialize(json, GalleryJsonContext.Default.GalleryExampleItemArray);
        Assert.NotNull(roundTripped);
        Assert.Equal(79, roundTripped.Length);
        Assert.Equal(items[0].Name, roundTripped[0].Name);
        Assert.Equal(items[^1].Name, roundTripped[^1].Name);
    }

    [Fact]
    public void GalleryCorpusLoader_LoadAll_MissingDirectory_ReturnsEmptyList()
    {
        // Arrange
        string missingDir = Path.Combine(Path.GetTempPath(), "a2ui-missing-specs-" + Guid.NewGuid().ToString("N"));

        // Act
        IReadOnlyList<GalleryExampleItem> items = GalleryCorpusLoader.LoadAll(missingDir);

        // Assert
        Assert.Empty(items);
    }

    [Fact]
    public void GalleryCorpusLoader_BareArrayFile_SynthesizesCreateSurfaceAndFallbackDescription()
    {
        // Arrange
        string tempRoot = Path.Combine(Path.GetTempPath(), "a2ui-corpus-test-" + Guid.NewGuid().ToString("N"));
        string basicDir = Path.Combine(tempRoot, "basic");
        Directory.CreateDirectory(basicDir);
        string filePath = Path.Combine(basicDir, "09_bare_demo.json");
        File.WriteAllText(
            filePath,
            """[{"version":"v0.9","updateComponents":{"surfaceId":"09_bare_demo","components":[{"id":"root","component":"Text","text":"Hi"}]}}]""");

        try
        {
            // Act
            IReadOnlyList<GalleryExampleItem> items = GalleryCorpusLoader.LoadAll(tempRoot);

            // Assert
            GalleryExampleItem item = Assert.Single(items);
            Assert.Equal("09_bare_demo", item.Id);
            Assert.Equal("Bare Demo", item.Title);
            Assert.Equal("Source: 09_bare_demo.json", item.Description);
            Assert.Equal(2, item.RawJsonMessages.Count);
            using JsonDocument doc = JsonDocument.Parse(item.RawJsonMessages[0]);
            Assert.True(doc.RootElement.TryGetProperty("createSurface", out JsonElement cs));
            Assert.Equal("09_bare_demo", cs.GetProperty("surfaceId").GetString());
        }
        finally
        {
            Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public void GalleryPayloadCodec_EncodeDecode_RoundTripsUnpaddedBase64UrlForAllRemainders()
    {
        // Test byte-length remainders 0, 1, and 2 (mod 3) plus URL-safe characters.
        string[] payloads =
        [
            """{"a":"x"}""",
            """{"a":"xy"}""",
            """{"a":"xyz"}""",
            """{"version":"1.0","text":"?>?>?~~~"}""",
        ];

        foreach (string json in payloads)
        {
            string token = GalleryPayloadCodec.Encode(json);
            Assert.DoesNotContain('=', token);
            Assert.DoesNotContain('+', token);
            Assert.DoesNotContain('/', token);

            GalleryPayloadDecodeResult result = GalleryPayloadCodec.Decode(token);
            Assert.True(result.IsSuccess);
            Assert.Equal(json, result.PayloadJson);
            Assert.Equal(GalleryPayloadError.None, result.Error);
        }
    }

    [Theory]
    [InlineData("https://peterblazejewicz.github.io/blazejewicz.a2ui/playground/#payload={TOKEN}")]
    [InlineData("#payload={TOKEN}")]
    [InlineData("#payload={TOKEN}&preset=composer")]
    [InlineData("{TOKEN}")]
    public void GalleryPayloadCodec_Decode_AcceptsUrlFragmentAndRawToken(string template)
    {
        // Arrange
        const string Json = """[{"version":"1.0","deleteSurface":{"surfaceId":"s1"}}]""";
        string token = GalleryPayloadCodec.Encode(Json);
        string input = template.Replace("{TOKEN}", token, StringComparison.Ordinal);

        // Act
        GalleryPayloadDecodeResult result = GalleryPayloadCodec.Decode(input);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(Json, result.PayloadJson);
    }

    [Fact]
    public void GalleryPayloadCodec_Decode_EnforcesExact64KiBDecodedLimit()
    {
        // Arrange
        const string Prefix = """{"pad":""" + "\"";
        const string Suffix = "\"}";
        int overhead = Encoding.UTF8.GetByteCount(Prefix) + Encoding.UTF8.GetByteCount(Suffix);

        string exact64KiB = Prefix + new string('a', GalleryPayloadCodec.MaxDecodedBytes - overhead) + Suffix;
        Assert.Equal(GalleryPayloadCodec.MaxDecodedBytes, Encoding.UTF8.GetByteCount(exact64KiB));

        string over64KiB = Prefix + new string('a', GalleryPayloadCodec.MaxDecodedBytes - overhead + 1) + Suffix;
        Assert.Equal(GalleryPayloadCodec.MaxDecodedBytes + 1, Encoding.UTF8.GetByteCount(over64KiB));

        // Act
        string overEncoded = Base64Url.EncodeToString(Encoding.UTF8.GetBytes(over64KiB));
        GalleryPayloadDecodeResult okResult = GalleryPayloadCodec.Decode(GalleryPayloadCodec.Encode(exact64KiB));
        GalleryPayloadDecodeResult tooLargeResult = GalleryPayloadCodec.Decode(overEncoded);

        // Assert
        Assert.Throws<ArgumentException>(() => GalleryPayloadCodec.Encode(over64KiB));
        Assert.True(okResult.IsSuccess);
        Assert.False(tooLargeResult.IsSuccess);
        Assert.Equal(GalleryPayloadError.ExceedsMaxSize, tooLargeResult.Error);
    }

    [Fact]
    public void GalleryPayloadCodec_Decode_RejectsEmptyStandardBase64InvalidUtf8AndInvalidJson()
    {
        // Arrange: standard padded base64 with '+'/'/'/'=' must fail strict base64url decode.
        string standardBase64 = Convert.ToBase64String(Encoding.UTF8.GetBytes("""{"v":"?>?"}"""));
        string invalidUtf8 = Base64Url.EncodeToString([0xFF, 0xFE, 0xFD]);

        // Act & Assert
        Assert.Equal(GalleryPayloadError.EmptyPayload, GalleryPayloadCodec.Decode("").Error);
        Assert.Equal(GalleryPayloadError.EmptyPayload, GalleryPayloadCodec.Decode("#payload=").Error);
        Assert.Equal(GalleryPayloadError.InvalidBase64Url, GalleryPayloadCodec.Decode("#payload=!!!not-base64!!!").Error);
        Assert.Equal(GalleryPayloadError.InvalidBase64Url, GalleryPayloadCodec.Decode(standardBase64).Error);
        Assert.Equal(GalleryPayloadError.InvalidBase64Url, GalleryPayloadCodec.Decode(invalidUtf8).Error);
        Assert.Equal(GalleryPayloadError.InvalidJson, GalleryPayloadCodec.Decode(GalleryPayloadCodec.Encode("not json {")).Error);
    }

    [Fact]
    public void GalleryPayloadCodec_BuildPlaygroundUrl_ContainsEncodedFragment()
    {
        // Arrange
        const string Json = """{"version":"1.0"}""";

        // Act
        string url = GalleryPayloadCodec.BuildPlaygroundUrl(Json);

        // Assert
        Assert.StartsWith(GalleryPayloadCodec.DefaultPlaygroundUrl + "#payload=", url, StringComparison.Ordinal);
        GalleryPayloadDecodeResult roundTrip = GalleryPayloadCodec.Decode(url);
        Assert.True(roundTrip.IsSuccess);
        Assert.Equal(Json, roundTrip.PayloadJson);
    }

    [Fact]
    public void GalleryTelemetryCollector_CapturesAll5SourcesMetricsAndCapsAt100Entries()
    {
        // Arrange
        string runId = Guid.NewGuid().ToString("N");
        using var collector = new GalleryTelemetryCollector();
        string[] sourceNames =
        [
            A2UiTelemetry.ActivitySourceName,
            "A2Ui.Avalonia.Renderer",
            "A2Ui.Blazor.Renderer",
            "A2Ui.AgUi",
            "AgUi.Protocol",
        ];

        const string MeterName = A2UiTelemetry.MeterName;
        using var meter = new Meter(MeterName);
        Counter<long> errors = meter.CreateCounter<long>(A2UiTelemetry.ErrorsInstrumentName);
        Counter<long> ops = meter.CreateCounter<long>(A2UiTelemetry.SurfaceOperationsInstrumentName);
        UpDownCounter<int> active = meter.CreateUpDownCounter<int>(A2UiTelemetry.ActiveSurfacesInstrumentName);

        // Act: verify all 5 source names and span tags are captured individually before eviction.
        foreach (string sourceName in sourceNames)
        {
            using var source = new ActivitySource(sourceName);
            using Activity? activity = source.StartActivity($"Verify.{runId}");
            activity?.SetTag("a2ui.surface_id", $"s-verify-{runId}-{sourceName}");
            activity?.SetTag("a2ui.catalog_id", A2UiProtocol.BasicCatalogIdV10);
            activity?.SetStatus(ActivityStatusCode.Ok);
        }

        GalleryTelemetrySnapshot fiveSnapshot = collector.GetSnapshot();
        foreach (string sourceName in sourceNames)
        {
            GalleryTelemetryEntry entry = Assert.Single(
                fiveSnapshot.Entries,
                e => e.SourceName == sourceName && e.Name == $"Verify.{runId}");
            Assert.Equal($"s-verify-{runId}-{sourceName}", entry.SurfaceId);
            Assert.Equal(A2UiProtocol.BasicCatalogIdV10, entry.CatalogId);
            Assert.Equal("Ok", entry.Status);
            Assert.True(entry.DurationMs >= 0);
        }

        // Emit 105 spans and confirm the ring buffer never exceeds 100 entries.
        using (var coreSource = new ActivitySource(A2UiTelemetry.ActivitySourceName))
        {
            for (int i = 0; i < 105; i++)
            {
                using Activity? activity = coreSource.StartActivity($"Span.{runId}.{i}");
                activity?.SetTag("a2ui.surface_id", $"s-{runId}-{i}");
            }
        }

        errors.Add(3);
        ops.Add(7);
        active.Add(2);
        active.Add(-1);

        GalleryTelemetrySnapshot snapshot = collector.GetSnapshot();

        // Assert
        Assert.Equal(GalleryTelemetryCollector.MaxEntries, snapshot.Entries.Count);
        Assert.Contains(snapshot.Entries, e => e.Name == $"Span.{runId}.104");
        Assert.DoesNotContain(snapshot.Entries, e => e.Name == $"Span.{runId}.0");
        Assert.Equal(3, snapshot.ErrorCount);
        Assert.Equal(7, snapshot.SurfaceOperationCount);
        Assert.Equal(1, snapshot.ActiveSurfaces);

        collector.Clear();
        GalleryTelemetrySnapshot cleared = collector.GetSnapshot();
        Assert.DoesNotContain(cleared.Entries, e => e.Name == $"Span.{runId}.104");
        Assert.Equal(0, cleared.ErrorCount);
        Assert.Equal(0, cleared.SurfaceOperationCount);
        Assert.Equal(0, cleared.ActiveSurfaces);
    }

    [Fact]
    public void GalleryKitchenSink_AllBasicCatalogAndCustomMessagesPassStrictV10Validation()
    {
        // Act
        IReadOnlyList<string> componentNames = GalleryKitchenSink.LoadBasicCatalogComponentNames();
        IReadOnlyList<string> basicMessages = GalleryKitchenSink.CreateBasicCatalogMessages();
        IReadOnlyList<string> customMessages = GalleryKitchenSink.CreateCustomCatalogDemoMessages();

        // Assert: process every Basic Catalog v1 message through strict SurfaceManager (ThrowOnError).
        Assert.Equal(18, componentNames.Count);
        var basicManager = new SurfaceManager();
        foreach (string msg in basicMessages)
        {
            basicManager.Process(msg);
        }

        Surface? basicSurface = basicManager.GetSurface("kitchen-sink-basic");
        Assert.NotNull(basicSurface);
        string joinedBasic = string.Join('\n', basicMessages);
        foreach (string componentName in componentNames)
        {
            Assert.Contains($"\"component\":\"{componentName}\"", joinedBasic.Replace(" ", "", StringComparison.Ordinal), StringComparison.Ordinal);
        }

        // Assert: process every custom catalog demo message through strict SurfaceManager.
        var customManager = new SurfaceManager();
        foreach (string msg in customMessages)
        {
            customManager.Process(msg);
        }

        Surface? customSurface = customManager.GetSurface("sample-metrics");
        Assert.NotNull(customSurface);
        string joinedCustom = string.Join('\n', customMessages);
        Assert.Contains("MetricCard", joinedCustom, StringComparison.Ordinal);
        Assert.Contains("RatingBar", joinedCustom, StringComparison.Ordinal);
    }

    [Fact]
    public void GalleryHostCodeSamples_ProvidesNonEmptyBlazorAndAvaloniaSnippets()
    {
        // Act & Assert
        Assert.Contains("AddA2UiBlazor", GalleryHostCodeSamples.BlazorQuickstartCSharp, StringComparison.Ordinal);
        Assert.Contains("A2UiSurface", GalleryHostCodeSamples.BlazorQuickstartRazor, StringComparison.Ordinal);
        Assert.Contains("AddA2UiAvalonia", GalleryHostCodeSamples.AvaloniaQuickstartCSharp, StringComparison.Ordinal);
        Assert.Contains("A2UiSurface", GalleryHostCodeSamples.AvaloniaQuickstartAxaml, StringComparison.Ordinal);
    }
}
