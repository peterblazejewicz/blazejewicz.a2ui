using Xunit;

namespace Blazejewicz.A2Ui.Blazor.E2E.Tests.Fixtures;

/// <summary>
/// Shared xUnit v3 collection fixture hosting one ephemeral Kestrel server and one headless Chromium browser.
/// </summary>
[CollectionDefinition("PlaywrightE2E")]
public sealed class PlaywrightCollection
    : ICollectionFixture<BlazorGalleryWebFactory>, ICollectionFixture<PlaywrightHostFixture>;
