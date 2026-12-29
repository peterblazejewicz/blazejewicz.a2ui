using System.Text.RegularExpressions;
using Blazejewicz.A2Ui.Blazor.Components;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.Gallery.Shared.Snippets;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Blazejewicz.A2Ui.Blazor.Tests;

public sealed partial class QuickstartSnippetTests : BunitContext
{
    [Fact]
    public void BlazorQuickstartSnippet_RendersHelloSurface()
    {
        Assert.Contains("AddA2UiBlazor()", GalleryHostCodeSamples.BlazorQuickstartCSharp, StringComparison.Ordinal);

        Match surfaceIdMatch = SurfaceIdAttrRegex().Match(GalleryHostCodeSamples.BlazorQuickstartRazor);
        Assert.True(surfaceIdMatch.Success, "Expected <A2UiSurface SurfaceId=\"...\" /> in BlazorQuickstartRazor.");
        string surfaceId = surfaceIdMatch.Groups[1].Value;

        MatchCollection processCalls = ProcessJsonRegex().Matches(GalleryHostCodeSamples.BlazorQuickstartRazor);
        Assert.Equal(2, processCalls.Count);

        this.JSInterop.Mode = JSRuntimeMode.Loose;
        this.Services.AddA2UiBlazor();
        this.Renderer.SetRendererInfo(new("WebAssembly", true));
        var surfaces = this.Services.GetRequiredService<SurfaceManager>();

        foreach (Match call in processCalls)
        {
            surfaces.Process(call.Groups[1].Value);
        }

        IRenderedComponent<A2UiSurface> cut = this.Render<A2UiSurface>(p => p.Add(c => c.SurfaceId, surfaceId));
        Assert.Contains("Hello A2UI!", cut.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void BlazorQuickstartSnippets_MatchReadmeAndGettingStartedExactly()
    {
        string repoRoot = FindRepoRoot();
        string expectedDi = NormalizeLineEndings(GalleryHostCodeSamples.BlazorQuickstartCSharp);
        string expectedRazor = NormalizeLineEndings(GalleryHostCodeSamples.BlazorQuickstartRazor);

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

    [GeneratedRegex("""<A2UiSurface\s+SurfaceId="([^"]+)"\s*/>""", RegexOptions.CultureInvariant)]
    private static partial Regex SurfaceIdAttrRegex();

    [GeneratedRegex("""Surfaces\.Process\(\"\"\"(.*?)\"\"\"\);""", RegexOptions.CultureInvariant | RegexOptions.Singleline)]
    private static partial Regex ProcessJsonRegex();
}
