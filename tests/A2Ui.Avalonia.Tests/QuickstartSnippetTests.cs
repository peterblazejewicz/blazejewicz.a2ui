using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Blazejewicz.A2Ui.Gallery.Shared.Snippets;
using Xunit;

namespace Blazejewicz.A2Ui.Avalonia.Tests;

public sealed class QuickstartSnippetTests
{
    [AvaloniaFact]
    public void AvaloniaQuickstartSnippet_CompilesAndRendersHelloSurface()
    {
        var window = new MyApp.MainWindow();
        window.Show();
        try
        {
            string[] texts = [.. window.GetVisualDescendants().OfType<TextBlock>().Select(static tb => tb.Text ?? string.Empty)];
            Assert.Contains("Hello A2UI!", texts);
        }
        finally
        {
            window.Close();
        }
    }

    [Fact]
    public void AvaloniaQuickstartSnippets_MatchFixturesAndAllDocs()
    {
        string repoRoot = FindRepoRoot();
        string expectedCSharp = NormalizeLineEndings(GalleryHostCodeSamples.AvaloniaQuickstartCSharp);
        string expectedAxaml = NormalizeLineEndings(GalleryHostCodeSamples.AvaloniaQuickstartAxaml);

        string fixtureAxaml = NormalizeLineEndings(
            File.ReadAllText(Path.Combine(repoRoot, "tests/A2Ui.Avalonia.Tests/Fixtures/Quickstart/MainWindow.axaml")));
        string fixtureCSharp = NormalizeLineEndings(
            File.ReadAllText(Path.Combine(repoRoot, "tests/A2Ui.Avalonia.Tests/Fixtures/Quickstart/MainWindow.axaml.cs")));

        Assert.Equal(fixtureAxaml, expectedAxaml);
        Assert.Equal(fixtureCSharp, expectedCSharp);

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
}
