using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Renderer.ContractTests.Contracts;
using Xunit;

namespace Blazejewicz.A2Ui.Renderer.ContractTests.Suites;

/// <summary>
/// Renderer-agnostic cross-renderer contract suite exercising a 2-component custom
/// <c>@catalogId</c> catalog (<c>MetricCard</c> and <c>RatingBar</c>) alongside Basic Catalog v1,
/// plus negative safety rejections for unregistered catalogs, unknown components, and version mismatches.
/// </summary>
public static class CustomCatalogContractSuite
{
    /// <summary>Sample custom catalog identifier shared between the sample and contract tests.</summary>
    public const string SampleCatalogId = "https://blazejewicz.dev/a2ui/samples/metrics/v1/catalog.json";

    private const string BasicCatalogV1 = A2UiProtocol.BasicCatalogIdV10;

    /// <summary>Gets all custom catalog cross-renderer contract scenarios.</summary>
    public static IReadOnlyList<RendererContractCase> All { get; } =
    [
        new("MixedSurface_RendersBasicAndCustomComponents", MixedSurfaceRendersAsync),
        new("ReactiveUpdates_UpdateMetricCardAndRatingBar", ReactiveUpdatesAsync),
        new("RatingBar_InteractiveSelectionWritesAndDispatchesCustomCatalogId", RatingBarInteractiveAsync),
        new("Accessibility_AppliesCustomCatalogAttributes", AccessibilityAttributesAsync),
        new("Negative_UnregisteredCatalogId_FailsSafelyWithoutBasicFallback", UnregisteredCatalogRejectedAsync),
        new("Negative_UnknownComponentInRegisteredCatalog_FailsSafely", UnknownComponentRejectedAsync),
    ];

    private static string NewSurfaceId(string slug) => $"{slug}-{Guid.NewGuid():N}";

    private static string CreateMixedSurfacePayload(string surfaceId) =>
        $$$$$$"""
        {
          "version": "1.0",
          "createSurface": {
            "surfaceId": "{{{{{{surfaceId}}}}}}",
            "catalogId": "{{{{{{BasicCatalogV1}}}}}}",
            "dataModel": {
              "metric": { "title": "Latency", "value": "42", "unit": "ms", "trend": "down" },
              "rating": 3
            },
            "components": [
              { "id": "root", "component": "Column", "children": ["heading", "metric_card", "rating_bar"] },
              { "id": "heading", "component": "Text", "text": "Service Overview" },
              {
                "id": "metric_card",
                "component": "MetricCard",
                "@catalogId": "{{{{{{SampleCatalogId}}}}}}",
                "title": { "@path": "/metric/title" },
                "value": { "@path": "/metric/value" },
                "unit": { "@path": "/metric/unit" },
                "trend": "down",
                "child": "metric_note",
                "@accessibility": { "label": "Latency summary card", "description": "Average request latency" }
              },
              { "id": "metric_note", "component": "Text", "text": "P95 target < 50ms" },
              {
                "id": "rating_bar",
                "component": "RatingBar",
                "@catalogId": "{{{{{{SampleCatalogId}}}}}}",
                "label": "Satisfaction",
                "value": { "@path": "/rating" },
                "max": 5,
                "action": { "event": { "name": "rate_service", "context": { "rating": { "@path": "/rating" } } } },
                "@accessibility": { "label": "Service rating control" }
              }
            ]
          }
        }
        """;

    private static async Task MixedSurfaceRendersAsync(IA2UiRendererTestDriver driver, CancellationToken ct)
    {
        string sid = NewSurfaceId("custom-mixed");
        IRenderedSurfaceHandle handle = await driver.MountAsync([CreateMixedSurfacePayload(sid)], cancellationToken: ct).ConfigureAwait(false);
        await using (handle.ConfigureAwait(false))
        {
            await handle.RefreshAsync(ct).ConfigureAwait(false);

            Assert.NotNull(await handle.FindNodeAsync("heading", cancellationToken: ct).ConfigureAwait(false));
            Assert.NotNull(await handle.FindNodeAsync("metric_card", cancellationToken: ct).ConfigureAwait(false));
            Assert.NotNull(await handle.FindNodeAsync("metric_note", cancellationToken: ct).ConfigureAwait(false));
            Assert.NotNull(await handle.FindNodeAsync("rating_bar", cancellationToken: ct).ConfigureAwait(false));

            string joined = string.Join(" ", await handle.GetVisibleTextsAsync(ct).ConfigureAwait(false));
            Assert.Contains("Service Overview", joined, StringComparison.Ordinal);
            Assert.Contains("Latency", joined, StringComparison.Ordinal);
            Assert.Contains("42", joined, StringComparison.Ordinal);
            Assert.Contains("ms", joined, StringComparison.Ordinal);
            Assert.Contains("P95 target < 50ms", joined, StringComparison.Ordinal);
        }
    }

    private static async Task ReactiveUpdatesAsync(IA2UiRendererTestDriver driver, CancellationToken ct)
    {
        string sid = NewSurfaceId("custom-reactive");
        IRenderedSurfaceHandle handle = await driver.MountAsync([CreateMixedSurfacePayload(sid)], cancellationToken: ct).ConfigureAwait(false);
        await using (handle.ConfigureAwait(false))
        {
            await handle.RefreshAsync(ct).ConfigureAwait(false);

            string update = $$$"""
                {
                  "version": "1.0",
                  "updateDataModel": {
                    "surfaceId": "{{{sid}}}",
                    "path": "/metric/value",
                    "value": "19"
                  }
                }
                """;
            await handle.ProcessMessagesAsync([update], ct).ConfigureAwait(false);
            await handle.RefreshAsync(ct).ConfigureAwait(false);

            string joined = string.Join(" ", await handle.GetVisibleTextsAsync(ct).ConfigureAwait(false));
            Assert.Contains("19", joined, StringComparison.Ordinal);
        }
    }

    private static async Task RatingBarInteractiveAsync(IA2UiRendererTestDriver driver, CancellationToken ct)
    {
        string sid = NewSurfaceId("custom-rating");
        IRenderedSurfaceHandle handle = await driver.MountAsync([CreateMixedSurfacePayload(sid)], cancellationToken: ct).ConfigureAwait(false);
        await using (handle.ConfigureAwait(false))
        {
            await handle.RefreshAsync(ct).ConfigureAwait(false);

            // Buttons are rendered in ascending order 1..max, so clicking the component activates rating 1.
            await handle.ClickAsync("rating_bar", cancellationToken: ct).ConfigureAwait(false);
            await handle.RefreshAsync(ct).ConfigureAwait(false);

            Assert.NotNull(handle.Surface);
            Assert.True(handle.Surface.DataModel.TryGetValue("/rating", out System.Text.Json.JsonElement ratingEl));
            Assert.Equal(1, ratingEl.GetInt32());

            Assert.Single(handle.Actions);
            Assert.Equal("rate_service", handle.Actions[0].ActionName);
            Assert.Equal("rating_bar", handle.Actions[0].ComponentId);
            Assert.Equal(SampleCatalogId, handle.Actions[0].CatalogId);
            Assert.Equal(1, handle.Actions[0].Context["rating"].GetInt32());
        }
    }

    private static async Task AccessibilityAttributesAsync(IA2UiRendererTestDriver driver, CancellationToken ct)
    {
        string sid = NewSurfaceId("custom-a11y");
        IRenderedSurfaceHandle handle = await driver.MountAsync([CreateMixedSurfacePayload(sid)], cancellationToken: ct).ConfigureAwait(false);
        await using (handle.ConfigureAwait(false))
        {
            await handle.RefreshAsync(ct).ConfigureAwait(false);

            RenderedNodeSnapshot? card = await handle.FindNodeAsync("metric_card", cancellationToken: ct).ConfigureAwait(false);
            RenderedNodeSnapshot? rating = await handle.FindNodeAsync("rating_bar", cancellationToken: ct).ConfigureAwait(false);

            Assert.NotNull(card);
            Assert.Equal("Latency summary card", card.Accessibility.Label);
            Assert.NotNull(rating);
            Assert.Equal("Service rating control", rating.Accessibility.Label);
        }
    }

    private static async Task UnregisteredCatalogRejectedAsync(IA2UiRendererTestDriver driver, CancellationToken ct)
    {
        string sid = NewSurfaceId("custom-unreg");
        string payload = $$$"""
            {
              "version": "1.0",
              "createSurface": {
                "surfaceId": "{{{sid}}}",
                "catalogId": "{{{BasicCatalogV1}}}",
                "components": [
                  { "id": "root", "component": "Text", "text": "Spoofed", "@catalogId": "https://example.com/unregistered/v1/catalog.json" }
                ]
              }
            }
            """;

        try
        {
            IRenderedSurfaceHandle handle = await driver.MountAsync([payload], cancellationToken: ct).ConfigureAwait(false);
            await using (handle.ConfigureAwait(false))
            {
                await handle.RefreshAsync(ct).ConfigureAwait(false);
                Assert.True(
                    handle.Errors.Count > 0 || (await handle.FindNodeAsync("root", cancellationToken: ct).ConfigureAwait(false))?.Text != "Spoofed",
                    "Unregistered @catalogId must not silently fall back to Basic Catalog Text."
                );
            }
        }
        catch (A2UiCatalogException)
        {
            // Expected when the renderer rejects an unregistered @catalogId immediately.
        }
    }

    private static async Task UnknownComponentRejectedAsync(IA2UiRendererTestDriver driver, CancellationToken ct)
    {
        string sid = NewSurfaceId("custom-unknown");
        string payload = $$$"""
            {
              "version": "1.0",
              "createSurface": {
                "surfaceId": "{{{sid}}}",
                "catalogId": "{{{BasicCatalogV1}}}",
                "components": [
                  { "id": "root", "component": "Text", "text": "ShouldNotFallback", "@catalogId": "{{{SampleCatalogId}}}" }
                ]
              }
            }
            """;

        IRenderedSurfaceHandle handle = await driver.MountAsync([payload], cancellationToken: ct).ConfigureAwait(false);
        await using (handle.ConfigureAwait(false))
        {
            await handle.RefreshAsync(ct).ConfigureAwait(false);
            string visible = string.Join(" ", await handle.GetVisibleTextsAsync(ct).ConfigureAwait(false));
            Assert.DoesNotContain("ShouldNotFallback", visible, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Verifies that a renderer configured with <see cref="SampleCatalogId"/> registered under a
    /// mismatched protocol version (for example <c>"0.9"</c>) rejects rendering on a <c>v1.0</c> surface
    /// without silently falling back to the Basic Catalog.
    /// </summary>
    public static async Task VerifyVersionMismatchRejectedAsync(IA2UiRendererTestDriver mismatchedDriver, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(mismatchedDriver);
        string sid = NewSurfaceId("custom-mismatch");
        string payload = $$$"""
            {
              "version": "1.0",
              "createSurface": {
                "surfaceId": "{{{sid}}}",
                "catalogId": "{{{BasicCatalogV1}}}",
                "components": [
                  { "id": "root", "component": "MetricCard", "@catalogId": "{{{SampleCatalogId}}}", "title": "MismatchTitle", "value": "99" }
                ]
              }
            }
            """;

        try
        {
            IRenderedSurfaceHandle handle = await mismatchedDriver.MountAsync([payload], cancellationToken: ct).ConfigureAwait(false);
            await using (handle.ConfigureAwait(false))
            {
                await handle.RefreshAsync(ct).ConfigureAwait(false);
                string visible = string.Join(" ", await handle.GetVisibleTextsAsync(ct).ConfigureAwait(false));
                Assert.DoesNotContain("MismatchTitle", visible, StringComparison.Ordinal);
            }
        }
        catch (A2UiCatalogException)
        {
            // Expected when the renderer throws on version mismatch.
        }
    }
}
