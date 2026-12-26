using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Blazejewicz.A2Ui.Core.Rendering;

namespace Blazejewicz.A2Ui.Avalonia.Catalog.Entries;

/// <summary>
/// Renders the restricted A2UI Markdown subset (<c>F-RND-16</c>) onto an Avalonia <see cref="TextBlock"/>
/// using the shared <see cref="MarkdownSubsetParser"/> with zero raw HTML execution.
/// </summary>
internal static class AvaloniaMarkdownHelper
{
    private static readonly FontFamily s_monoFont = new("Consolas, Menlo, monospace");

    /// <summary>
    /// Applies plain text or restricted Markdown subset formatting onto <paramref name="tb"/>.
    /// Stores semantic element tags (space-delimited) in <see cref="Control.Tag"/> when Markdown is parsed.
    /// </summary>
    public static void ApplyText(TextBlock tb, string text)
    {
        MarkdownDocument document = MarkdownSubsetParser.Parse(text);
        if (!document.HasFormatting)
        {
            tb.Inlines?.Clear();
            tb.Text = text;
            tb.Tag = null;
            return;
        }

        var tags = new HashSet<string>(StringComparer.Ordinal);
        var inlines = new InlineCollection();
        bool firstBlock = true;

        foreach (MarkdownBlock block in document.Blocks)
        {
            switch (block)
            {
                case MarkdownBlock.Heading heading:
                    AppendSeparator(inlines, ref firstBlock);
                    tags.Add($"h{heading.Level}");
                    tags.Add("heading");
                    AppendInlines(inlines, heading.Inlines, tags, FontWeight.Bold, FontStyle.Normal);
                    break;

                case MarkdownBlock.List list:
                    tags.Add("li");
                    tags.Add("list_item");
                    foreach (IReadOnlyList<MarkdownInline> item in list.Items)
                    {
                        AppendSeparator(inlines, ref firstBlock);
                        AppendInlines(inlines, item, tags, FontWeight.Normal, FontStyle.Normal);
                    }

                    break;

                case MarkdownBlock.Paragraph paragraph:
                    AppendSeparator(inlines, ref firstBlock);
                    AppendInlines(inlines, paragraph.Inlines, tags, FontWeight.Normal, FontStyle.Normal);
                    break;
            }
        }

        tb.Text = null;
        tb.Inlines = inlines;
        tb.Tag = tags.Count > 0 ? string.Join(' ', tags) : null;
    }

    private static void AppendSeparator(InlineCollection inlines, ref bool firstBlock)
    {
        if (!firstBlock)
        {
            inlines.Add(new Run(" "));
        }

        firstBlock = false;
    }

    private static void AppendInlines(
        InlineCollection inlines,
        IReadOnlyList<MarkdownInline> nodes,
        HashSet<string> tags,
        FontWeight weight,
        FontStyle style
    )
    {
        foreach (MarkdownInline node in nodes)
        {
            switch (node)
            {
                case MarkdownInline.Text text:
                    inlines.Add(new Run(text.Value) { FontWeight = weight, FontStyle = style });
                    break;

                case MarkdownInline.Code code:
                    tags.Add("code");
                    inlines.Add(
                        new Run(code.Value)
                        {
                            FontFamily = s_monoFont,
                            FontWeight = weight,
                            FontStyle = style,
                        }
                    );
                    break;

                case MarkdownInline.Strong strong:
                    tags.Add("strong");
                    AppendInlines(inlines, strong.Children, tags, FontWeight.Bold, style);
                    break;

                case MarkdownInline.Emphasis emphasis:
                    tags.Add("em");
                    tags.Add("emphasis");
                    AppendInlines(inlines, emphasis.Children, tags, weight, FontStyle.Italic);
                    break;
            }
        }
    }
}
