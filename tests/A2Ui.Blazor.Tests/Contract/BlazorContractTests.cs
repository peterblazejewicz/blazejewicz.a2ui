using Blazejewicz.A2Ui.Blazor.Catalog;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.CustomCatalog.Sample;
using Blazejewicz.A2Ui.CustomCatalog.Sample.Blazor;
using Blazejewicz.A2Ui.Renderer.ContractTests.Contracts;
using Blazejewicz.A2Ui.Renderer.ContractTests.E2e;
using Blazejewicz.A2Ui.Renderer.ContractTests.Suites;
using Xunit;

namespace Blazejewicz.A2Ui.Blazor.Tests.Contract;

/// <summary>
/// Executes the shared cross-renderer contract suites, 79 golden gallery examples,
/// and upstream E2E conformance scenarios against <see cref="BlazorBunitTestDriver"/>.
/// </summary>
public sealed class BlazorContractTests
{
    private static readonly BlazorBunitTestDriver s_driver = new();
    private static readonly BlazorBunitTestDriver s_customCatalogDriver = new(static o => o.AddSampleCustomCatalog());
    private static readonly BlazorBunitTestDriver s_mismatchedCatalogDriver = new(static o =>
        o.RegisterCatalog(
            SampleCustomCatalog.CatalogId,
            static sub => sub.Register(A2UiBlazorCatalogEntry.ForComponent<MetricCard>(SampleCustomCatalog.MetricCardType)),
            A2UiProtocol.Version09
        )
    );

    public static TheoryData<RendererContractCase> BasicControlsCases =>
        ToTheoryData(BasicControlsContractSuite.All);

    public static TheoryData<RendererContractCase> LifecycleAndTelemetryCases =>
        ToTheoryData(LifecycleAndTelemetryContractSuite.All);

    public static TheoryData<RendererContractCase> AccessibilityAndSecurityCases =>
        ToTheoryData(AccessibilityAndSecurityContractSuite.All);

    public static TheoryData<RendererContractCase> GoldenGalleryCases =>
        ToTheoryData(GoldenGalleryContractSuite.All);

    public static TheoryData<RendererContractCase> E2eScenarioCases =>
        ToTheoryData(E2eScenarioRunner.LoadAll());

    public static TheoryData<RendererContractCase> AdapterParityCases =>
        ToTheoryData(AdapterConformanceParityContractSuite.All);

    public static TheoryData<RendererContractCase> CustomCatalogCases =>
        ToTheoryData(CustomCatalogContractSuite.All);

    public static TheoryData<RendererContractCase> BehavioralParityCases =>
        ToTheoryData(BasicCatalogBehavioralParityContractSuite.All);

    [Theory]
    [MemberData(nameof(BasicControlsCases))]
    public Task BasicControls_SatisfiesContract(RendererContractCase testCase)
    {
        ArgumentNullException.ThrowIfNull(testCase);
        return testCase.Run(s_driver, TestContext.Current.CancellationToken);
    }

    [Theory]
    [MemberData(nameof(LifecycleAndTelemetryCases))]
    public Task LifecycleAndTelemetry_SatisfiesContract(RendererContractCase testCase)
    {
        ArgumentNullException.ThrowIfNull(testCase);
        return testCase.Run(s_driver, TestContext.Current.CancellationToken);
    }

    [Theory]
    [MemberData(nameof(AccessibilityAndSecurityCases))]
    public Task AccessibilityAndSecurity_SatisfiesContract(RendererContractCase testCase)
    {
        ArgumentNullException.ThrowIfNull(testCase);
        return testCase.Run(s_driver, TestContext.Current.CancellationToken);
    }

    [Theory]
    [MemberData(nameof(GoldenGalleryCases))]
    public Task GoldenGallery_SatisfiesContract(RendererContractCase testCase)
    {
        ArgumentNullException.ThrowIfNull(testCase);
        return testCase.Run(s_driver, TestContext.Current.CancellationToken);
    }

    [Theory]
    [MemberData(nameof(E2eScenarioCases))]
    public Task E2eScenarios_SatisfiesContract(RendererContractCase testCase)
    {
        ArgumentNullException.ThrowIfNull(testCase);
        return testCase.Run(s_driver, TestContext.Current.CancellationToken);
    }

    [Theory]
    [MemberData(nameof(AdapterParityCases))]
    public Task AdapterParity_SatisfiesContract(RendererContractCase testCase)
    {
        ArgumentNullException.ThrowIfNull(testCase);
        return testCase.Run(s_driver, TestContext.Current.CancellationToken);
    }

    [Theory]
    [MemberData(nameof(CustomCatalogCases))]
    public Task CustomCatalog_SatisfiesContract(RendererContractCase testCase)
    {
        ArgumentNullException.ThrowIfNull(testCase);
        return testCase.Run(s_customCatalogDriver, TestContext.Current.CancellationToken);
    }

    [Theory]
    [MemberData(nameof(BehavioralParityCases))]
    public Task BasicCatalogBehavioralParity_SatisfiesContract(RendererContractCase testCase)
    {
        ArgumentNullException.ThrowIfNull(testCase);
        return testCase.Run(s_driver, TestContext.Current.CancellationToken);
    }

    [Fact]
    public Task CustomCatalog_MismatchedProtocolVersion_Rejected() =>
        CustomCatalogContractSuite.VerifyVersionMismatchRejectedAsync(
            s_mismatchedCatalogDriver,
            TestContext.Current.CancellationToken
        );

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
