using Blazejewicz.A2Ui.Blazor.E2E.Tests.Drivers;
using Blazejewicz.A2Ui.Blazor.E2E.Tests.Fixtures;
using Blazejewicz.A2Ui.Renderer.ContractTests.Contracts;
using Blazejewicz.A2Ui.Renderer.ContractTests.E2e;
using Xunit;

namespace Blazejewicz.A2Ui.Blazor.E2E.Tests.Suites;

/// <summary>
/// Executes upstream A2UI end-to-end conformance scenarios against the live Kestrel
/// Blazor InteractiveServer gallery host using Playwright Chromium.
/// </summary>
[Collection("PlaywrightE2E")]
[Trait("Category", "E2E")]
public sealed class UpstreamConformanceE2eTests(
    BlazorGalleryWebFactory factory,
    PlaywrightHostFixture browserFixture
)
{
    private readonly BlazorGalleryWebFactory _factory = factory;
    private readonly PlaywrightHostFixture _browserFixture = browserFixture;

    public static TheoryData<RendererContractCase> E2eCases =>
        ToTheoryData(E2eScenarioRunner.LoadAll());

    [Theory]
    [MemberData(nameof(E2eCases))]
    public Task UpstreamConformance_SatisfiesScenario(RendererContractCase testCase)
    {
        ArgumentNullException.ThrowIfNull(testCase);

        var driver = new PlaywrightRendererTestDriver(this._factory, this._browserFixture, testCase.Name);
        return testCase.Run(driver, TestContext.Current.CancellationToken);
    }

    private static TheoryData<RendererContractCase> ToTheoryData(IReadOnlyList<RendererContractCase> cases)
    {
        TheoryData<RendererContractCase> data = [];
        foreach (RendererContractCase testCase in cases)
        {
            data.Add(testCase);
        }

        return data;
    }
}
