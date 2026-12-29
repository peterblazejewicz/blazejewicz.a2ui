using Avalonia.Headless.XUnit;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.CustomCatalog.Sample;
using Blazejewicz.A2Ui.CustomCatalog.Sample.Avalonia;
using Blazejewicz.A2Ui.Renderer.ContractTests.Contracts;
using Blazejewicz.A2Ui.Renderer.ContractTests.E2e;
using Blazejewicz.A2Ui.Renderer.ContractTests.Suites;
using Xunit;

namespace Blazejewicz.A2Ui.Avalonia.Tests.Contract;

/// <summary>
/// Executes shared cross-renderer contract, telemetry, accessibility/security, golden gallery,
/// and end-to-end conformance suites against the headless Avalonia renderer.
/// </summary>
public sealed class AvaloniaContractTests
{
    private static readonly AvaloniaHeadlessTestDriver s_driver = new();
    private static readonly AvaloniaHeadlessTestDriver s_customCatalogDriver = new(static o => o.AddSampleCustomCatalog());
    private static readonly AvaloniaHeadlessTestDriver s_mismatchedCatalogDriver = new(static o =>
        o.RegisterCatalog(
            SampleCustomCatalog.CatalogId,
            static sub => sub.Register(new MetricCardCatalogEntry()),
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

    public static TheoryData<RendererContractCase> E2eCases =>
        ToTheoryData(E2eScenarioRunner.LoadAll());

    public static TheoryData<RendererContractCase> AdapterParityCases =>
        ToTheoryData(AdapterConformanceParityContractSuite.All);

    public static TheoryData<RendererContractCase> CustomCatalogCases =>
        ToTheoryData(CustomCatalogContractSuite.All);

    public static TheoryData<RendererContractCase> BehavioralParityCases =>
        ToTheoryData(BasicCatalogBehavioralParityContractSuite.All);

    [AvaloniaTheory]
    [MemberData(nameof(BasicControlsCases))]
    public async Task BasicControls_ContractAsync(RendererContractCase testCase)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await testCase.Run(s_driver, ct).ConfigureAwait(false);
    }

    [AvaloniaTheory]
    [MemberData(nameof(LifecycleAndTelemetryCases))]
    public async Task LifecycleAndTelemetry_ContractAsync(RendererContractCase testCase)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await testCase.Run(s_driver, ct).ConfigureAwait(false);
    }

    [AvaloniaTheory]
    [MemberData(nameof(AccessibilityAndSecurityCases))]
    public async Task AccessibilityAndSecurity_ContractAsync(RendererContractCase testCase)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await testCase.Run(s_driver, ct).ConfigureAwait(false);
    }

    [AvaloniaTheory]
    [MemberData(nameof(GoldenGalleryCases))]
    public async Task GoldenGallery_ContractAsync(RendererContractCase testCase)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await testCase.Run(s_driver, ct).ConfigureAwait(false);
    }

    [AvaloniaTheory]
    [MemberData(nameof(E2eCases))]
    public async Task E2e_ConformanceAsync(RendererContractCase testCase)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await testCase.Run(s_driver, ct).ConfigureAwait(false);
    }

    [AvaloniaTheory]
    [MemberData(nameof(AdapterParityCases))]
    public async Task AdapterParity_ContractAsync(RendererContractCase testCase)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await testCase.Run(s_driver, ct).ConfigureAwait(false);
    }

    [AvaloniaTheory]
    [MemberData(nameof(CustomCatalogCases))]
    public async Task CustomCatalog_ContractAsync(RendererContractCase testCase)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await testCase.Run(s_customCatalogDriver, ct).ConfigureAwait(false);
    }

    [AvaloniaTheory]
    [MemberData(nameof(BehavioralParityCases))]
    public async Task BasicCatalogBehavioralParity_ContractAsync(RendererContractCase testCase)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await testCase.Run(s_driver, ct).ConfigureAwait(false);
    }

    [AvaloniaFact]
    public Task CustomCatalog_MismatchedProtocolVersion_RejectedAsync() =>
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
