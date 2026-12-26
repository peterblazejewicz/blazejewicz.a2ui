using System.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Blazejewicz.A2Ui.Blazor.Rendering;

/// <summary>
/// Pure-C# renderer for the restricted A2UI Markdown subset emitting Blazor <see cref="RenderTreeBuilder"/>
/// frames directly without raw HTML injection.
/// </summary>
public static class MarkdownSubsetRenderer
{
    private const int MaxInlineDepth = 8;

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
    /// Parses <paramref name="markdown"/> and emits corresponding <see cref="RenderTreeBuilder"/> frames
    /// directly onto <paramref name="builder"/>. Raw HTML is emitted literally as plain text; Markdown links
    /// and images emit only their label or alt text without <c>&lt;a&gt;</c> or <c>&lt;img&gt;</c> elements.
    /// </summary>
    /// <param name="builder">The target Blazor render tree builder.</param>
    /// <param name="markdown">The input Markdown text, or <see langword="null"/>.</param>
    public static void RenderTo(RenderTreeBuilder builder, string? markdown)
    {
        ArgumentNullException.ThrowIfNull(builder);

        if (string.IsNullOrEmpty(markdown))
        {
            return;
        }

        int position = 0;
        int length = markdown.Length;

        while (position < length)
        {
            ReadOnlySpan<char> line = ReadLine(markdown, ref position);
            if (line.IsWhiteSpace())
            {
                continue;
            }

            if (TryParseHeading(line, out int level, out string headingContent))
            {
                builder.OpenRegion(0);
                RenderHeading(builder, level, headingContent);
                builder.CloseRegion();
                continue;
            }

            if (TryParseUnorderedListItem(line, out string unorderedItem))
            {
                List<string> items = [unorderedItem];
                while (position < length)
                {
                    int savedPosition = position;
                    ReadOnlySpan<char> nextLine = ReadLine(markdown, ref position);
                    if (!TryParseUnorderedListItem(nextLine, out string nextItem))
                    {
                        position = savedPosition;
                        break;
                    }

                    items.Add(nextItem);
                }

                builder.OpenRegion(0);
                RenderList(builder, items, ordered: false);
                builder.CloseRegion();
                continue;
            }

            if (TryParseOrderedListItem(line, out string orderedItem))
            {
                List<string> items = [orderedItem];
                while (position < length)
                {
                    int savedPosition = position;
                    ReadOnlySpan<char> nextLine = ReadLine(markdown, ref position);
                    if (!TryParseOrderedListItem(nextLine, out string nextItem))
                    {
                        position = savedPosition;
                        break;
                    }

                    items.Add(nextItem);
                }

                builder.OpenRegion(0);
                RenderList(builder, items, ordered: true);
                builder.CloseRegion();
                continue;
            }

            StringBuilder paragraph = new();
            paragraph.Append(line.Trim());
            while (position < length)
            {
                int savedPosition = position;
                ReadOnlySpan<char> nextLine = ReadLine(markdown, ref position);
                if (
                    nextLine.IsWhiteSpace()
                    || TryParseHeading(nextLine, out _, out _)
                    || TryParseUnorderedListItem(nextLine, out _)
                    || TryParseOrderedListItem(nextLine, out _)
                )
                {
                    position = savedPosition;
                    break;
                }

                paragraph.Append(' ');
                paragraph.Append(nextLine.Trim());
            }

            builder.OpenRegion(0);
            RenderParagraph(builder, paragraph.ToString());
            builder.CloseRegion();
        }
    }

    private static void RenderHeading(RenderTreeBuilder builder, int level, string text)
    {
        builder.OpenElement(0, s_headingTags[level - 1]);
        builder.OpenRegion(1);
        RenderInline(builder, text, 0);
        builder.CloseRegion();
        builder.CloseElement();
    }

    private static void RenderList(RenderTreeBuilder builder, List<string> items, bool ordered)
    {
        if (ordered)
        {
            builder.OpenElement(5, "ol");
            foreach (string item in items)
            {
                builder.OpenElement(6, "li");
                builder.OpenRegion(7);
                RenderInline(builder, item, 0);
                builder.CloseRegion();
                builder.CloseElement();
            }

            builder.CloseElement();
            return;
        }

        builder.OpenElement(2, "ul");
        foreach (string item in items)
        {
            builder.OpenElement(3, "li");
            builder.OpenRegion(4);
            RenderInline(builder, item, 0);
            builder.CloseRegion();
            builder.CloseElement();
        }

        builder.CloseElement();
    }

    private static void RenderParagraph(RenderTreeBuilder builder, string text)
    {
        builder.OpenElement(8, "p");
        builder.OpenRegion(9);
        RenderInline(builder, text, 0);
        builder.CloseRegion();
        builder.CloseElement();
    }

    private static void RenderInline(RenderTreeBuilder builder, string text, int depth)
    {
        if (text.Length == 0)
        {
            return;
        }

        if (depth >= MaxInlineDepth)
        {
            builder.AddContent(0, text);
            return;
        }

        int plainStart = 0;
        int index = 0;
        int length = text.Length;

        while (index < length)
        {
            char ch = text[index];

            if (ch == '`')
            {
                int closeTick = text.IndexOf('`', index + 1);
                if (closeTick > index + 1)
                {
                    builder.OpenRegion(0);
                    FlushPlainText(builder, text, plainStart, index);
                    builder.OpenElement(2, "code");
                    builder.AddContent(3, text[(index + 1)..closeTick]);
                    builder.CloseElement();
                    builder.CloseRegion();
                    index = closeTick + 1;
                    plainStart = index;
                    continue;
                }
            }
            else if (ch == '*' && index + 1 < length && text[index + 1] == '*')
            {
                int closeStrong = FindClosingStrong(text, index + 2);
                if (closeStrong > index + 2)
                {
                    builder.OpenRegion(0);
                    FlushPlainText(builder, text, plainStart, index);
                    builder.OpenElement(4, "strong");
                    builder.OpenRegion(5);
                    RenderInline(builder, text[(index + 2)..closeStrong], depth + 1);
                    builder.CloseRegion();
                    builder.CloseElement();
                    builder.CloseRegion();
                    index = closeStrong + 2;
                    plainStart = index;
                    continue;
                }

                index += 2;
                continue;
            }
            else if (ch == '*')
            {
                int closeEm = FindClosingEmphasis(text, index + 1);
                if (closeEm > index + 1)
                {
                    builder.OpenRegion(0);
                    FlushPlainText(builder, text, plainStart, index);
                    builder.OpenElement(6, "em");
                    builder.OpenRegion(7);
                    RenderInline(builder, text[(index + 1)..closeEm], depth + 1);
                    builder.CloseRegion();
                    builder.CloseElement();
                    builder.CloseRegion();
                    index = closeEm + 1;
                    plainStart = index;
                    continue;
                }
            }
            else if (
                ch is '!' or '['
                && TryParseLinkOrImage(text, index, out int labelStart, out int labelEnd, out int endIndex)
            )
            {
                builder.OpenRegion(0);
                FlushPlainText(builder, text, plainStart, index);
                builder.OpenRegion(8);
                RenderInline(builder, text[labelStart..labelEnd], depth + 1);
                builder.CloseRegion();
                builder.CloseRegion();
                index = endIndex;
                plainStart = index;
                continue;
            }

            index++;
        }

        builder.OpenRegion(0);
        FlushPlainText(builder, text, plainStart, length);
        builder.CloseRegion();
    }

    private static void FlushPlainText(RenderTreeBuilder builder, string text, int start, int end)
    {
        if (end > start)
        {
            builder.AddContent(1, text[start..end]);
        }
    }

    private static ReadOnlySpan<char> ReadLine(string text, ref int position)
    {
        int start = position;
        int length = text.Length;
        while (position < length && text[position] is not '\r' and not '\n')
        {
            position++;
        }

        ReadOnlySpan<char> line = text.AsSpan(start, position - start);
        if (position < length)
        {
            if (text[position] == '\r' && position + 1 < length && text[position + 1] == '\n')
            {
                position += 2;
            }
            else
            {
                position++;
            }
        }

        return line;
    }

    private static ReadOnlySpan<char> TrimLeadingSpaces(ReadOnlySpan<char> line, int maxSpaces)
    {
        int count = 0;
        while (count < line.Length && count < maxSpaces && line[count] == ' ')
        {
            count++;
        }

        return line[count..];
    }

    private static bool TryParseHeading(ReadOnlySpan<char> line, out int level, out string content)
    {
        ReadOnlySpan<char> trimmed = TrimLeadingSpaces(line, 3);
        int hashes = 0;
        while (hashes < trimmed.Length && hashes < 6 && trimmed[hashes] == '#')
        {
            hashes++;
        }

        if (hashes > 0 && hashes < trimmed.Length && trimmed[hashes] is ' ' or '\t')
        {
            level = hashes;
            content = trimmed[(hashes + 1)..].Trim().ToString();
            return true;
        }

        level = 0;
        content = string.Empty;
        return false;
    }

    private static bool TryParseUnorderedListItem(ReadOnlySpan<char> line, out string content)
    {
        ReadOnlySpan<char> trimmed = TrimLeadingSpaces(line, 3);
        if (trimmed.Length >= 2 && trimmed[0] is '-' or '*' && trimmed[1] is ' ' or '\t')
        {
            content = trimmed[2..].Trim().ToString();
            return true;
        }

        content = string.Empty;
        return false;
    }

    private static bool TryParseOrderedListItem(ReadOnlySpan<char> line, out string content)
    {
        ReadOnlySpan<char> trimmed = TrimLeadingSpaces(line, 3);
        int digits = 0;
        while (digits < trimmed.Length && char.IsAsciiDigit(trimmed[digits]))
        {
            digits++;
        }

        if (digits > 0 && digits + 1 < trimmed.Length && trimmed[digits] == '.' && trimmed[digits + 1] is ' ' or '\t')
        {
            content = trimmed[(digits + 2)..].Trim().ToString();
            return true;
        }

        content = string.Empty;
        return false;
    }

    private static int FindClosingStrong(string text, int contentStart)
    {
        int index = text.IndexOf("**", contentStart, StringComparison.Ordinal);
        if (index <= contentStart)
        {
            return -1;
        }

        while (index + 2 < text.Length && text[index + 2] == '*')
        {
            index++;
        }

        return index;
    }

    private static int FindClosingEmphasis(string text, int contentStart)
    {
        int index = contentStart;
        while (index < text.Length)
        {
            int candidate = text.IndexOf('*', index);
            if (candidate < 0)
            {
                return -1;
            }

            if (candidate + 1 < text.Length && text[candidate + 1] == '*')
            {
                index = candidate + 2;
                continue;
            }

            return candidate > contentStart ? candidate : -1;
        }

        return -1;
    }

    private static bool TryParseLinkOrImage(
        string text,
        int index,
        out int labelStart,
        out int labelEnd,
        out int endIndex
    )
    {
        int openBracketIndex = index;
        if (text[index] == '!')
        {
            if (index + 1 >= text.Length || text[index + 1] != '[')
            {
                labelStart = -1;
                labelEnd = -1;
                endIndex = -1;
                return false;
            }

            openBracketIndex = index + 1;
        }

        labelStart = openBracketIndex + 1;
        labelEnd = -1;
        endIndex = -1;

        int bracketDepth = 1;
        int cursor = labelStart;
        while (cursor < text.Length)
        {
            if (text[cursor] == '[')
            {
                bracketDepth++;
            }
            else if (text[cursor] == ']')
            {
                bracketDepth--;
                if (bracketDepth == 0)
                {
                    labelEnd = cursor;
                    break;
                }
            }

            cursor++;
        }

        if (labelEnd < 0 || labelEnd + 1 >= text.Length || text[labelEnd + 1] != '(')
        {
            return false;
        }

        int parenDepth = 1;
        cursor = labelEnd + 2;
        while (cursor < text.Length)
        {
            if (text[cursor] == '(')
            {
                parenDepth++;
            }
            else if (text[cursor] == ')')
            {
                parenDepth--;
                if (parenDepth == 0)
                {
                    endIndex = cursor + 1;
                    return true;
                }
            }

            cursor++;
        }

        return false;
    }
}
