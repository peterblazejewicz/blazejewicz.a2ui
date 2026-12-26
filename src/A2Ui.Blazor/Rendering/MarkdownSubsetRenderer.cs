using Blazejewicz.A2Ui.Core.Rendering;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Blazejewicz.A2Ui.Blazor.Rendering;

/// <summary>
/// Pure-C# renderer for the restricted A2UI Markdown subset emitting Blazor <see cref="RenderTreeBuilder"/>
/// frames directly from <see cref="MarkdownSubsetParser"/> without raw HTML injection.
/// </summary>
public static class MarkdownSubsetRenderer
{
    private static readonly string[] s_headingTags = ["h1", "h2", "h3", "h4", "h5", "h6"];

    /// <summary>
    /// Creates a <see cref="RenderFragment"/> that renders the supported Markdown subset into Blazor elements.
    /// </summary>
    /// <param name="markdown">The input Markdown text, or <see langword="null"/>.</param>
    /// <returns>A <see cref="RenderFragment"/> emitting escaped text and allowed semantic elements.</returns>
    public static RenderFragment Render(string? markdown)
    {
        return builder => RenderTo(builder, markdown);
    }

    /// <summary>
    /// Parses <paramref name="markdown"/> via <see cref="MarkdownSubsetParser"/> and emits corresponding
    /// <see cref="RenderTreeBuilder"/> frames directly onto <paramref name="builder"/>.
    /// </summary>
    /// <param name="builder">The target Blazor render tree builder.</param>
    /// <param name="markdown">The input Markdown text, or <see langword="null"/>.</param>
    public static void RenderTo(RenderTreeBuilder builder, string? markdown)
    {
        ArgumentNullException.ThrowIfNull(builder);

        MarkdownDocument document = MarkdownSubsetParser.Parse(markdown);
        foreach (MarkdownBlock block in document.Blocks)
        {
            builder.OpenRegion(0);
            switch (block)
            {
                case MarkdownBlock.Heading heading:
                    builder.OpenElement(1, s_headingTags[heading.Level - 1]);
                    RenderInlines(builder, heading.Inlines);
                    builder.CloseElement();
                    break;

                case MarkdownBlock.List list:
                    if (list.IsOrdered)
                    {
                        builder.OpenElement(2, "ol");
                        foreach (IReadOnlyList<MarkdownInline> item in list.Items)
                        {
                            builder.OpenElement(3, "li");
                            RenderInlines(builder, item);
                            builder.CloseElement();
                        }

                        builder.CloseElement();
                    }
                    else
                    {
                        builder.OpenElement(4, "ul");
                        foreach (IReadOnlyList<MarkdownInline> item in list.Items)
                        {
                            builder.OpenElement(5, "li");
                            RenderInlines(builder, item);
                            builder.CloseElement();
                        }

                        builder.CloseElement();
                    }

                    break;

                case MarkdownBlock.Paragraph paragraph:
                    builder.OpenElement(6, "p");
                    RenderInlines(builder, paragraph.Inlines);
                    builder.CloseElement();
                    break;
            }

            builder.CloseRegion();
        }
    }

    private static void RenderInlines(RenderTreeBuilder builder, IReadOnlyList<MarkdownInline> inlines)
    {
        foreach (MarkdownInline inline in inlines)
        {
            builder.OpenRegion(0);
            switch (inline)
            {
                case MarkdownInline.Text text:
                    builder.AddContent(1, text.Value);
                    break;

                case MarkdownInline.Code code:
                    builder.OpenElement(2, "code");
                    builder.AddContent(3, code.Value);
                    builder.CloseElement();
                    break;

                case MarkdownInline.Strong strong:
                    builder.OpenElement(4, "strong");
                    RenderInlines(builder, strong.Children);
                    builder.CloseElement();
                    break;

                case MarkdownInline.Emphasis emphasis:
                    builder.OpenElement(5, "em");
                    RenderInlines(builder, emphasis.Children);
                    builder.CloseElement();
                    break;
            }

            builder.CloseRegion();
        }
    }
}
