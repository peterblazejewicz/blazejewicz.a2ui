using System.Globalization;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using Blazejewicz.A2Ui.Core.Rendering;

namespace Blazejewicz.A2Ui.Avalonia.Catalog.Entries;

/// <summary>
/// Renders the restricted A2UI Markdown subset (<c>F-RND-16</c>) onto Avalonia controls
/// using the shared <see cref="MarkdownSubsetParser"/> with zero raw HTML execution.
/// Preserves the single-<see cref="TextBlock"/> fast path for plain text or single blocks,
/// and renders multi-block documents or lists as a vertical <see cref="StackPanel"/>.
/// </summary>
internal static class AvaloniaMarkdownHelper
{
    internal const string DocumentClass = "MarkdownDocument";
    private const string InlineCodeClass = "InlineCode";
    private const char VariationSelector16 = '\uFE0F';
    internal static readonly FontFamily EmojiFontFamily = new("Segoe UI Emoji, Apple Color Emoji, Noto Color Emoji");

    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="document"/> should be rendered
    /// as a stacked multi-block container instead of a single <see cref="TextBlock"/>.
    /// </summary>
    public static bool RequiresBlockContainer(MarkdownDocument document) =>
        document.Blocks.Count > 1 || (document.Blocks.Count == 1 && document.Blocks[0] is MarkdownBlock.List);

    internal static string ResolveEffectiveVariantClass(MarkdownDocument document, string variantClass) =>
        document.Blocks.Count == 1
        && document.Blocks[0] is MarkdownBlock.Heading heading
        && string.Equals(variantClass, "Body", StringComparison.Ordinal)
            ? $"Heading{Math.Clamp(heading.Level, 1, 5)}"
            : variantClass;

    /// <summary>
    /// Builds a single <see cref="TextBlock"/> or a stacked multi-block <see cref="StackPanel"/>
    /// for <paramref name="text"/>. Stores space-delimited semantic tags in <see cref="Control.Tag"/>.
    /// </summary>
    public static Control CreateControl(
        string text,
        string variantClass,
        FontFamily? monospaceFont = null
    )
    {
        MarkdownDocument document = MarkdownSubsetParser.Parse(text);
        if (!RequiresBlockContainer(document))
        {
            var tb = new TextBlock { TextWrapping = TextWrapping.Wrap };
            ApplyDocumentToTextBlock(tb, document, text, monospaceFont);
            tb.Classes.Add(ResolveEffectiveVariantClass(document, variantClass));
            return tb;
        }

        var container = new StackPanel
        {
            Orientation = Orientation.Vertical,
            Classes = { DocumentClass },
        };
        PopulateBlockContainer(container, document, variantClass, monospaceFont);
        return container;
    }

    /// <summary>
    /// Applies plain text or restricted Markdown subset formatting onto <paramref name="tb"/>.
    /// Stores semantic element tags (space-delimited) in <see cref="Control.Tag"/> when Markdown is parsed.
    /// </summary>
    public static void ApplyText(TextBlock tb, string text, FontFamily? monospaceFont = null)
    {
        MarkdownDocument document = MarkdownSubsetParser.Parse(text);
        ApplyDocumentToTextBlock(tb, document, text, monospaceFont);
    }

    internal static void ApplyDocumentToTextBlock(
        TextBlock tb,
        MarkdownDocument document,
        string rawText,
        FontFamily? monospaceFont = null
    )
    {
        if (!document.HasFormatting)
        {
            if (!rawText.Contains(VariationSelector16))
            {
                tb.Inlines?.Clear();
                tb.Text = rawText;
                tb.Tag = null;
                return;
            }

            var emojiInlines = new InlineCollection();
            AppendTextRuns(emojiInlines, rawText, weight: null, style: null);
            tb.Text = null;
            tb.Inlines = emojiInlines;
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
                    AppendInlines(inlines, heading.Inlines, tags, FontWeight.Bold, FontStyle.Normal, effectiveMono, useCodePill: false);
                    break;

                case MarkdownBlock.List list:
                    tags.Add("li");
                    tags.Add("list_item");
                    foreach (IReadOnlyList<MarkdownInline> item in list.Items)
                    {
                        AppendSeparator(inlines, ref firstBlock);
                        AppendInlines(inlines, item, tags, FontWeight.Normal, FontStyle.Normal, effectiveMono, useCodePill: false);
                    }

                    break;

                case MarkdownBlock.Paragraph paragraph:
                    AppendSeparator(inlines, ref firstBlock);
                    AppendInlines(inlines, paragraph.Inlines, tags, FontWeight.Normal, FontStyle.Normal, effectiveMono, useCodePill: false);
                    break;
            }
        }

        tb.Text = null;
        tb.Inlines = inlines;
        tb.Tag = tags.Count > 0 ? string.Join(' ', tags) : null;
    }

    internal static void PopulateBlockContainer(
        StackPanel container,
        MarkdownDocument document,
        string bodyVariantClass,
        FontFamily? monospaceFont = null
    )
    {
        container.Children.Clear();
        var tags = new HashSet<string>(StringComparer.Ordinal);

        foreach (MarkdownBlock block in document.Blocks)
        {
            switch (block)
            {
                case MarkdownBlock.Heading heading:
                {
                    tags.Add($"h{heading.Level}");
                    tags.Add("heading");
                    int level = Math.Clamp(heading.Level, 1, 5);
                    var headingTb = new TextBlock
                    {
                        TextWrapping = TextWrapping.Wrap,
                        Classes = { $"Heading{level}" },
                    };
                    var inlines = new InlineCollection();
                    AppendInlines(inlines, heading.Inlines, tags, FontWeight.Bold, FontStyle.Normal, monospaceFont, useCodePill: true);
                    headingTb.Inlines = inlines;
                    container.Children.Add(headingTb);
                    break;
                }

                case MarkdownBlock.List list:
                {
                    tags.Add("li");
                    tags.Add("list_item");
                    var listPanel = new StackPanel
                    {
                        Orientation = Orientation.Vertical,
                        Classes = { "MarkdownList" },
                    };
                    foreach (IReadOnlyList<MarkdownInline> item in list.Items)
                    {
                        var row = new Grid
                        {
                            ColumnDefinitions = new ColumnDefinitions("Auto,*"),
                            Classes = { "MarkdownListItem" },
                        };
                        var bullet = new TextBlock
                        {
                            Text = "\u2022",
                            Classes = { bodyVariantClass, "MarkdownBullet" },
                        };
                        Grid.SetColumn(bullet, 0);

                        var itemTb = new TextBlock
                        {
                            TextWrapping = TextWrapping.Wrap,
                            Classes = { bodyVariantClass },
                        };
                        var inlines = new InlineCollection();
                        AppendInlines(inlines, item, tags, FontWeight.Normal, FontStyle.Normal, monospaceFont, useCodePill: true);
                        itemTb.Inlines = inlines;
                        Grid.SetColumn(itemTb, 1);

                        row.Children.Add(bullet);
                        row.Children.Add(itemTb);
                        listPanel.Children.Add(row);
                    }

                    container.Children.Add(listPanel);
                    break;
                }

                case MarkdownBlock.Paragraph paragraph:
                {
                    var paragraphTb = new TextBlock
                    {
                        TextWrapping = TextWrapping.Wrap,
                        Classes = { bodyVariantClass },
                    };
                    var inlines = new InlineCollection();
                    AppendInlines(inlines, paragraph.Inlines, tags, FontWeight.Normal, FontStyle.Normal, monospaceFont, useCodePill: true);
                    paragraphTb.Inlines = inlines;
                    container.Children.Add(paragraphTb);
                    break;
                }
            }
        }

        container.Tag = tags.Count > 0 ? string.Join(' ', tags) : null;
    }

    private static FontFamily ResolveMonospaceFont(TextBlock tb, FontFamily? configured)
    {
        if (configured is not null)
        {
            return configured;
        }

        if (tb.TryFindResource("A2UiFontFamilyMono", out object? resource) && resource is FontFamily font)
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
        FontFamily? monoFont,
        bool useCodePill
    )
    {
        foreach (MarkdownInline node in nodes)
        {
            switch (node)
            {
                case MarkdownInline.Text text:
                    AppendTextRuns(inlines, text.Value, weight, style);
                    break;

                case MarkdownInline.Code code:
                    tags.Add("code");
                    if (useCodePill)
                    {
                        var codeText = new TextBlock
                        {
                            Text = code.Value,
                            FontWeight = weight,
                            FontStyle = style,
                        };
                        if (monoFont is not null)
                        {
                            codeText.FontFamily = monoFont;
                        }

                        var badge = new Border
                        {
                            Classes = { InlineCodeClass },
                            Child = codeText,
                        };
                        inlines.Add(new InlineUIContainer(badge) { BaselineAlignment = BaselineAlignment.Center });
                    }
                    else
                    {
                        inlines.Add(
                            new Run(code.Value)
                            {
                                FontFamily = monoFont ?? A2UiAvaloniaOptions.DefaultMonospaceFontFamily,
                                FontWeight = weight,
                                FontStyle = style,
                            }
                        );
                    }

                    break;

                case MarkdownInline.Strong strong:
                    tags.Add("strong");
                    AppendInlines(inlines, strong.Children, tags, FontWeight.Bold, style, monoFont, useCodePill);
                    break;

                case MarkdownInline.Emphasis emphasis:
                    tags.Add("em");
                    tags.Add("emphasis");
                    AppendInlines(inlines, emphasis.Children, tags, weight, FontStyle.Italic, monoFont, useCodePill);
                    break;
            }
        }
    }

    private static void AppendTextRuns(
        InlineCollection inlines,
        string text,
        FontWeight? weight,
        FontStyle? style
    )
    {
        if (!text.Contains(VariationSelector16))
        {
            inlines.Add(CreateRun(text, fontFamily: null, weight, style));
            return;
        }

        int plainStart = 0;
        TextElementEnumerator enumerator = StringInfo.GetTextElementEnumerator(text);
        while (enumerator.MoveNext())
        {
            string element = enumerator.GetTextElement();
            if (!element.Contains(VariationSelector16))
            {
                continue;
            }

            int elementStart = enumerator.ElementIndex;
            if (elementStart > plainStart)
            {
                inlines.Add(CreateRun(text[plainStart..elementStart], fontFamily: null, weight, style));
            }

            inlines.Add(CreateRun(element, EmojiFontFamily, weight, style));
            plainStart = elementStart + element.Length;
        }

        if (plainStart < text.Length)
        {
            inlines.Add(CreateRun(text[plainStart..], fontFamily: null, weight, style));
        }
    }

    private static Run CreateRun(string text, FontFamily? fontFamily, FontWeight? weight, FontStyle? style)
    {
        var run = new Run(text);
        if (fontFamily is not null)
        {
            run.FontFamily = fontFamily;
        }

        if (weight.HasValue)
        {
            run.FontWeight = weight.Value;
        }

        if (style.HasValue)
        {
            run.FontStyle = style.Value;
        }

        return run;
    }
}
