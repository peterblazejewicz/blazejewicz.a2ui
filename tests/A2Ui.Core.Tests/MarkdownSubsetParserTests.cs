using System.Linq;
using Blazejewicz.A2Ui.Core.Rendering;

namespace Blazejewicz.A2Ui.Core.Tests;

public sealed class MarkdownSubsetParserTests
{
    [Fact]
    public void Parse_PlainText_HasFormattingFalse()
    {
        MarkdownDocument doc = MarkdownSubsetParser.Parse("Hello, Minimal Catalog!");

        Assert.False(doc.HasFormatting);
        MarkdownBlock.Paragraph p = Assert.IsType<MarkdownBlock.Paragraph>(Assert.Single(doc.Blocks));
        MarkdownInline.Text text = Assert.IsType<MarkdownInline.Text>(Assert.Single(p.Inlines));
        Assert.Equal("Hello, Minimal Catalog!", text.Value);
    }

    [Fact]
    public void Parse_HeadingsWithLeadingSpaces_ParsesLevelAndContent()
    {
        MarkdownDocument doc = MarkdownSubsetParser.Parse("  ## Sub Title\n# Main Title");

        Assert.True(doc.HasFormatting);
        Assert.Equal(2, doc.Blocks.Count);

        MarkdownBlock.Heading h2 = Assert.IsType<MarkdownBlock.Heading>(doc.Blocks[0]);
        Assert.Equal(2, h2.Level);
        Assert.Equal("Sub Title", Assert.IsType<MarkdownInline.Text>(Assert.Single(h2.Inlines)).Value);

        MarkdownBlock.Heading h1 = Assert.IsType<MarkdownBlock.Heading>(doc.Blocks[1]);
        Assert.Equal(1, h1.Level);
        Assert.Equal("Main Title", Assert.IsType<MarkdownInline.Text>(Assert.Single(h1.Inlines)).Value);
    }

    [Fact]
    public void Parse_UnorderedAndOrderedLists_SupportAllMarkers()
    {
        MarkdownDocument doc = MarkdownSubsetParser.Parse("- A\n+ B\n* C\n\n1. One\n2) Two");

        Assert.True(doc.HasFormatting);
        Assert.Equal(2, doc.Blocks.Count);

        MarkdownBlock.List unordered = Assert.IsType<MarkdownBlock.List>(doc.Blocks[0]);
        Assert.False(unordered.IsOrdered);
        Assert.Equal(3, unordered.Items.Count);

        MarkdownBlock.List ordered = Assert.IsType<MarkdownBlock.List>(doc.Blocks[1]);
        Assert.True(ordered.IsOrdered);
        Assert.Equal(2, ordered.Items.Count);
    }

    [Fact]
    public void Parse_UnclosedStrong_DoesNotFallThroughToEmphasis()
    {
        MarkdownDocument doc = MarkdownSubsetParser.Parse("**bold without close *trailing*");

        MarkdownBlock.Paragraph p = Assert.IsType<MarkdownBlock.Paragraph>(Assert.Single(doc.Blocks));
        Assert.DoesNotContain(p.Inlines, static i => i is MarkdownInline.Strong);
        Assert.Contains(p.Inlines, static i => i is MarkdownInline.Emphasis);
        Assert.Equal("**bold without close ", Assert.IsType<MarkdownInline.Text>(p.Inlines[0]).Value);
    }

    [Fact]
    public void Parse_RawHtml_PreservedLiterallyWithoutFormattingFlag()
    {
        MarkdownDocument doc = MarkdownSubsetParser.Parse("Hello <span>world</span>");

        Assert.False(doc.HasFormatting);
        MarkdownBlock.Paragraph p = Assert.IsType<MarkdownBlock.Paragraph>(Assert.Single(doc.Blocks));
        Assert.Equal("Hello <span>world</span>", Assert.IsType<MarkdownInline.Text>(Assert.Single(p.Inlines)).Value);
    }

    [Fact]
    public void Parse_LinkAndImage_StripUrlsAndSetHasFormatting()
    {
        MarkdownDocument doc = MarkdownSubsetParser.Parse("See [Docs](https://example.com) and ![Photo](https://example.com/a.png)");

        Assert.True(doc.HasFormatting);
        MarkdownBlock.Paragraph p = Assert.IsType<MarkdownBlock.Paragraph>(Assert.Single(doc.Blocks));
        string flattened = string.Concat(p.Inlines.OfType<MarkdownInline.Text>().Select(static t => t.Value));
        Assert.Equal("See Docs and Photo", flattened);
    }

    [Fact]
    public void Parse_DeeplyNestedEmphasis_RespectsMaxInlineDepth()
    {
        string input = new string('*', 20) + "deep" + new string('*', 20);
        MarkdownDocument doc = MarkdownSubsetParser.Parse(input);

        Assert.NotEmpty(doc.Blocks);
    }
}
