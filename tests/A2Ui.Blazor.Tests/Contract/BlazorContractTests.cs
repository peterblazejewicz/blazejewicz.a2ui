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
