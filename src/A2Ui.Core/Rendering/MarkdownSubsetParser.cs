using System.Text;

namespace Blazejewicz.A2Ui.Core.Rendering;

/// <summary>
/// Parsed representation of the restricted A2UI Markdown subset (<c>F-RND-16</c>).
/// </summary>
/// <param name="Blocks">Ordered block-level nodes parsed from the source text.</param>
/// <param name="HasFormatting">
/// <see langword="true"/> when any Markdown construct (heading, list, code span, emphasis, strong,
/// or stripped link/image syntax) was recognized; <see langword="false"/> for plain text.
/// </param>
public sealed record MarkdownDocument(IReadOnlyList<MarkdownBlock> Blocks, bool HasFormatting);

/// <summary>
/// Closed union of block-level nodes produced by <see cref="MarkdownSubsetParser"/>.
/// </summary>
public abstract record MarkdownBlock
{
    private MarkdownBlock() { }

    /// <summary>A heading block (<c>#</c> through <c>######</c>).</summary>
    /// <param name="Level">Heading level from 1 to 6.</param>
    /// <param name="Inlines">Parsed inline content of the heading.</param>
    public sealed record Heading(int Level, IReadOnlyList<MarkdownInline> Inlines) : MarkdownBlock;

    /// <summary>A plain paragraph block.</summary>
    /// <param name="Inlines">Parsed inline content of the paragraph.</param>
    public sealed record Paragraph(IReadOnlyList<MarkdownInline> Inlines) : MarkdownBlock;

    /// <summary>An unordered or ordered list block.</summary>
    /// <param name="IsOrdered"><see langword="true"/> for ordered lists; <see langword="false"/> for unordered lists.</param>
    /// <param name="Items">Parsed inline content for each list item.</param>
    public sealed record List(bool IsOrdered, IReadOnlyList<IReadOnlyList<MarkdownInline>> Items) : MarkdownBlock;
}

/// <summary>
/// Closed union of inline-level nodes produced by <see cref="MarkdownSubsetParser"/>.
/// </summary>
public abstract record MarkdownInline
{
    private MarkdownInline() { }

    /// <summary>Literal plain text (including escaped raw HTML emitted verbatim).</summary>
    /// <param name="Value">Text content.</param>
    public sealed record Text(string Value) : MarkdownInline;

    /// <summary>Inline code span delimited by backticks.</summary>
    /// <param name="Value">Literal code text.</param>
    public sealed record Code(string Value) : MarkdownInline;

    /// <summary>Strong emphasis span (<c>**...**</c>).</summary>
    /// <param name="Children">Nested inline nodes.</param>
    public sealed record Strong(IReadOnlyList<MarkdownInline> Children) : MarkdownInline;

    /// <summary>Emphasis span (<c>*...*</c>).</summary>
    /// <param name="Children">Nested inline nodes.</param>
    public sealed record Emphasis(IReadOnlyList<MarkdownInline> Children) : MarkdownInline;
}

/// <summary>
/// Shared, AOT-compatible pure-C# parser for the restricted A2UI Markdown subset (<c>F-RND-16</c>).
/// Raw HTML is preserved literally as <see cref="MarkdownInline.Text"/>; link and image syntax
/// (<c>[label](url)</c>, <c>![alt](url)</c>) emits only the label/alt text with no target URL.
/// </summary>
public static class MarkdownSubsetParser
{
    private const int MaxInlineDepth = 8;

    /// <summary>
    /// Parses <paramref name="markdown"/> into an immutable <see cref="MarkdownDocument"/>.
    /// </summary>
    /// <param name="markdown">The input text, or <see langword="null"/>.</param>
    /// <returns>The parsed document AST.</returns>
    public static MarkdownDocument Parse(string? markdown)
    {
        if (string.IsNullOrEmpty(markdown))
        {
            return new MarkdownDocument([], HasFormatting: false);
        }

        List<MarkdownBlock> blocks = [];
        bool hasFormatting = false;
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
                hasFormatting = true;
                blocks.Add(new MarkdownBlock.Heading(level, ParseInlines(headingContent, 0, ref hasFormatting)));
                continue;
            }

            if (TryParseUnorderedListItem(line, out string unorderedItem))
            {
                hasFormatting = true;
                List<IReadOnlyList<MarkdownInline>> items = [ParseInlines(unorderedItem, 0, ref hasFormatting)];
                while (position < length)
                {
                    int savedPosition = position;
                    ReadOnlySpan<char> nextLine = ReadLine(markdown, ref position);
                    if (!TryParseUnorderedListItem(nextLine, out string nextItem))
                    {
                        position = savedPosition;
                        break;
                    }

                    items.Add(ParseInlines(nextItem, 0, ref hasFormatting));
                }

                blocks.Add(new MarkdownBlock.List(IsOrdered: false, items));
                continue;
            }

            if (TryParseOrderedListItem(line, out string orderedItem))
            {
                hasFormatting = true;
                List<IReadOnlyList<MarkdownInline>> items = [ParseInlines(orderedItem, 0, ref hasFormatting)];
                while (position < length)
                {
                    int savedPosition = position;
                    ReadOnlySpan<char> nextLine = ReadLine(markdown, ref position);
                    if (!TryParseOrderedListItem(nextLine, out string nextItem))
                    {
                        position = savedPosition;
                        break;
                    }

                    items.Add(ParseInlines(nextItem, 0, ref hasFormatting));
                }

                blocks.Add(new MarkdownBlock.List(IsOrdered: true, items));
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

            blocks.Add(new MarkdownBlock.Paragraph(ParseInlines(paragraph.ToString(), 0, ref hasFormatting)));
        }

        return new MarkdownDocument(blocks, hasFormatting);
    }

    private static List<MarkdownInline> ParseInlines(string text, int depth, ref bool hasFormatting)
    {
        List<MarkdownInline> result = [];
        if (text.Length == 0)
        {
            return result;
        }

        if (depth >= MaxInlineDepth)
        {
            result.Add(new MarkdownInline.Text(text));
            return result;
        }

        int plainStart = 0;
        int index = 0;
        int length = text.Length;

        void Flush(int end)
        {
            if (end > plainStart)
            {
                result.Add(new MarkdownInline.Text(text[plainStart..end]));
            }
        }

        while (index < length)
        {
            char ch = text[index];

            if (ch == '`')
            {
                int closeTick = text.IndexOf('`', index + 1);
                if (closeTick > index + 1)
                {
                    Flush(index);
                    hasFormatting = true;
                    result.Add(new MarkdownInline.Code(text[(index + 1)..closeTick]));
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
                    Flush(index);
                    hasFormatting = true;
                    result.Add(new MarkdownInline.Strong(ParseInlines(text[(index + 2)..closeStrong], depth + 1, ref hasFormatting)));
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
                    Flush(index);
                    hasFormatting = true;
                    result.Add(new MarkdownInline.Emphasis(ParseInlines(text[(index + 1)..closeEm], depth + 1, ref hasFormatting)));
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
                Flush(index);
                hasFormatting = true;
                result.AddRange(ParseInlines(text[labelStart..labelEnd], depth + 1, ref hasFormatting));
                index = endIndex;
                plainStart = index;
                continue;
            }

            index++;
        }

        Flush(length);
        return result;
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
        if (trimmed.Length >= 2 && trimmed[0] is '-' or '*' or '+' && trimmed[1] is ' ' or '\t')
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

        if (digits > 0 && digits + 1 < trimmed.Length && trimmed[digits] is '.' or ')' && trimmed[digits + 1] is ' ' or '\t')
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
