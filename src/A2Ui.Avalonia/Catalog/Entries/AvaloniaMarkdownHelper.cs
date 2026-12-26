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
    /// <summary>
    /// Applies plain text or restricted Markdown subset formatting onto <paramref name="tb"/>.
    /// Stores semantic element tags (space-delimited) in <see cref="Control.Tag"/> when Markdown is parsed.
    /// </summary>
    public static void ApplyText(TextBlock tb, string text, FontFamily? monospaceFont = null)
    {
        MarkdownDocument document = MarkdownSubsetParser.Parse(text);
        if (!document.HasFormatting)
        {
            tb.Inlines?.Clear();
            tb.Text = text;
            tb.Tag = null;
            return;
        }

        FontFamily effectiveMono = ResolveMonospaceFont(tb, monospaceFont);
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
                    AppendInlines(inlines, heading.Inlines, tags, FontWeight.Bold, FontStyle.Normal, effectiveMono);
                    break;

                case MarkdownBlock.List list:
                    tags.Add("li");
                    tags.Add("list_item");
                    foreach (IReadOnlyList<MarkdownInline> item in list.Items)
                    {
                        AppendSeparator(inlines, ref firstBlock);
                        AppendInlines(inlines, item, tags, FontWeight.Normal, FontStyle.Normal, effectiveMono);
                    }

                    break;

                case MarkdownBlock.Paragraph paragraph:
                    AppendSeparator(inlines, ref firstBlock);
                    AppendInlines(inlines, paragraph.Inlines, tags, FontWeight.Normal, FontStyle.Normal, effectiveMono);
                    break;
            }
        }

        tb.Text = null;
        tb.Inlines = inlines;
        tb.Tag = tags.Count > 0 ? string.Join(' ', tags) : null;
    }

    private static FontFamily ResolveMonospaceFont(TextBlock tb, FontFamily? configured)
    {
        if (configured is not null)
        {
            return configured;
        }

        if (tb.TryFindResource("A2UiMonospaceFontFamily", out object? resource) && resource is FontFamily font)
        {
            return font;
        }

        return A2UiAvaloniaOptions.DefaultMonospaceFontFamily;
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
        FontStyle style,
        FontFamily monoFont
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
                            FontFamily = monoFont,
                            FontWeight = weight,
                            FontStyle = style,
                        }
                    );
                    break;

                case MarkdownInline.Strong strong:
                    tags.Add("strong");
                    AppendInlines(inlines, strong.Children, tags, FontWeight.Bold, style, monoFont);
                    break;

                case MarkdownInline.Emphasis emphasis:
                    tags.Add("em");
                    tags.Add("emphasis");
                    AppendInlines(inlines, emphasis.Children, tags, weight, FontStyle.Italic, monoFont);
                    break;
            }
        }
    }
}
