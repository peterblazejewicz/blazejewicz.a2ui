using Avalonia.Headless.XUnit;
using Xunit;

namespace Blazejewicz.A2Ui.Avalonia.Tests.Integration;

public sealed class AllExamplesSmokeTests
{
    // Full corpus replay for minimal, basic, and v1.0 examples runs in
    // Contract/AvaloniaContractTests.cs via GoldenGalleryContractSuite.
    // Keep the 00_*.json smoke fixtures verified directly here.
    public static IEnumerable<object[]> SmokeBasicExamples()
    {
        string dir = Path.Combine(AppContext.BaseDirectory, "Specs", "basic");
        if (!Directory.Exists(dir))
        {
            yield break;
        }

        foreach (string f in Directory.GetFiles(dir, "00_*.json").Order())
        {
            yield return [Path.Combine("basic", Path.GetFileName(f))];
        }
    }

    [AvaloniaTheory]
    [MemberData(nameof(SmokeBasicExamples))]
    public void Example_LoadsAndRenders_WithoutException(string specPath)
    {
        RenderResult result = GalleryTestHelper.ReplayExample(specPath);

        Assert.NotNull(result.RootControl);
        Assert.NotEmpty(result.Surface.Components);
        Assert.Empty(result.WarningsAndErrors ?? []);
    }
}
