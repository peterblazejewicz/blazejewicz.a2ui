using Blazejewicz.A2Ui.Blazor.Tests.Fixtures.Quickstart;
using Blazejewicz.A2Ui.Gallery.Shared.Snippets;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Blazejewicz.A2Ui.Blazor.Tests;

public sealed class QuickstartSnippetTests : BunitContext
{
    [Fact]
    public void BlazorQuickstartSnippet_RendersAndRevisitsHelloSurface()
    {
        Assert.Contains("AddA2UiBlazor()", GalleryHostCodeSamples.BlazorQuickstartCSharp, StringComparison.Ordinal);

        this.JSInterop.Mode = JSRuntimeMode.Loose;
        this.Services.AddA2UiBlazor();
        this.Renderer.SetRendererInfo(new("WebAssembly", true));

        IRenderedComponent<HelloQuickstartPage> first = this.Render<HelloQuickstartPage>();
        Assert.Contains("Hello A2UI!", first.Markup, StringComparison.Ordinal);

        this.Renderer.DisposeComponents();

        IRenderedComponent<HelloQuickstartPage> second = this.Render<HelloQuickstartPage>();
        Assert.Contains("Hello A2UI!", second.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void BlazorQuickstartSnippets_MatchFixtureAndAllDocs()
    {
        string repoRoot = FindRepoRoot();
        string expectedDi = NormalizeLineEndings(GalleryHostCodeSamples.BlazorQuickstartCSharp);
        string expectedRazor = NormalizeLineEndings(GalleryHostCodeSamples.BlazorQuickstartRazor);

        string fixtureRazor = NormalizeLineEndings(
            File.ReadAllText(Path.Combine(repoRoot, "tests/A2Ui.Blazor.Tests/Fixtures/Quickstart/HelloQuickstartPage.razor")));
        Assert.Equal(fixtureRazor, expectedRazor);

        foreach (string relativeDoc in new[] { "README.md", "docs/getting-started.md", "src/PackageReadme.md" })
        {
            string markdown = NormalizeLineEndings(File.ReadAllText(Path.Combine(repoRoot, relativeDoc)));
            List<string> csharpBlocks = ExtractFencedBlocks(markdown, "csharp");
            List<string> razorBlocks = ExtractFencedBlocks(markdown, "razor");

            Assert.Contains(expectedDi, csharpBlocks);
            Assert.Contains(expectedRazor, razorBlocks);
        }
    }

    private static List<string> ExtractFencedBlocks(string markdown, string language)
    {
        var blocks = new List<string>();
        string fenceOpen = $"```{language}\n";
        int index = 0;
        while ((index = markdown.IndexOf(fenceOpen, index, StringComparison.Ordinal)) >= 0)
        {
            int contentStart = index + fenceOpen.Length;
            int contentEnd = markdown.IndexOf("\n```", contentStart, StringComparison.Ordinal);
            if (contentEnd < 0)
            {
                break;
            }

            blocks.Add(markdown[contentStart..contentEnd].TrimEnd('\n'));
            index = contentEnd + 4;
        }

        return blocks;
    }

    private static string NormalizeLineEndings(string text) =>
        text.Replace("\r\n", "\n", StringComparison.Ordinal).Trim();

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "A2Ui.slnx")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate repository root containing A2Ui.slnx.");
    }
}
