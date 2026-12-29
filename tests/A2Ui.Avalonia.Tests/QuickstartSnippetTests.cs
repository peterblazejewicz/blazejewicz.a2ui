using System.Text.RegularExpressions;
using System.Xml.Linq;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Blazejewicz.A2Ui.Avalonia.Controls;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.Gallery.Shared.Snippets;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Blazejewicz.A2Ui.Avalonia.Tests;

public sealed partial class QuickstartSnippetTests
{
    [AvaloniaFact]
    public void AvaloniaQuickstartSnippet_RendersHelloSurface()
    {
        Match surfaceIdMatch = GetSurfaceRegex().Match(GalleryHostCodeSamples.AvaloniaQuickstartCSharp);
        Assert.True(surfaceIdMatch.Success, "Expected surfaces.GetSurface(\"...\") in AvaloniaQuickstartCSharp.");
        string surfaceId = surfaceIdMatch.Groups[1].Value;

        MatchCollection processCalls = ProcessJsonRegex().Matches(GalleryHostCodeSamples.AvaloniaQuickstartCSharp);
        Assert.Equal(2, processCalls.Count);

        XElement axaml = XElement.Parse(GalleryHostCodeSamples.AvaloniaQuickstartAxaml);
        XNamespace a2uiNs = "using:Blazejewicz.A2Ui.Avalonia.Controls";
        Assert.Equal(a2uiNs + "A2UiSurface", axaml.Name);
        Assert.Equal("{Binding HostServices}", axaml.Attribute(a2uiNs + "A2UiSurface.HostServices")?.Value);
        Assert.Equal("{Binding Surface}", axaml.Attribute("Surface")?.Value);

        using ServiceProvider hostServices = new ServiceCollection().AddA2UiAvalonia().BuildServiceProvider();
        var surfaces = hostServices.GetRequiredService<SurfaceManager>();
        foreach (Match call in processCalls)
        {
            surfaces.Process(call.Groups[1].Value);
        }

        Surface? surface = surfaces.GetSurface(surfaceId);
        Assert.NotNull(surface);

        var control = new A2UiSurface();
        A2UiSurface.SetHostServices(control, hostServices);
        control.Surface = surface;

        var window = new Window { Content = control, Width = 400, Height = 200 };
        window.Show();
        try
        {
            string[] texts = [.. control.GetVisualDescendants().OfType<TextBlock>().Select(static tb => tb.Text ?? string.Empty)];
            Assert.Contains("Hello A2UI!", texts);
        }
        finally
        {
            window.Close();
        }
    }

    [Fact]
    public void AvaloniaQuickstartSnippets_MatchReadmeAndGettingStartedExactly()
    {
        string repoRoot = FindRepoRoot();
        string expectedCSharp = NormalizeLineEndings(GalleryHostCodeSamples.AvaloniaQuickstartCSharp);
        string expectedAxaml = NormalizeLineEndings(GalleryHostCodeSamples.AvaloniaQuickstartAxaml);

        foreach (string relativeDoc in new[] { "README.md", "docs/getting-started.md", "src/PackageReadme.md" })
        {
            string markdown = NormalizeLineEndings(File.ReadAllText(Path.Combine(repoRoot, relativeDoc)));
            List<string> csharpBlocks = ExtractFencedBlocks(markdown, "csharp");
            List<string> xmlBlocks = ExtractFencedBlocks(markdown, "xml");

            Assert.Contains(expectedCSharp, csharpBlocks);
            Assert.Contains(expectedAxaml, xmlBlocks);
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

    [GeneratedRegex("""surfaces\.GetSurface\("([^"]+)"\)""", RegexOptions.CultureInvariant)]
    private static partial Regex GetSurfaceRegex();

    [GeneratedRegex("""surfaces\.Process\(\"\"\"(.*?)\"\"\"\);""", RegexOptions.CultureInvariant | RegexOptions.Singleline)]
    private static partial Regex ProcessJsonRegex();
}
