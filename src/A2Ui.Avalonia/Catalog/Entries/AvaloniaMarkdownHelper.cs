using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace Blazejewicz.A2Ui.Avalonia.Catalog.Entries;

/// <summary>
/// Minimal pure-C# renderer for the restricted A2UI Markdown subset (F-RND-16)
/// producing Avalonia <see cref="Inline"/> runs with zero raw HTML execution.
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
        if (!MayContainMarkdown(text))
        {
            tb.Inlines?.Clear();
            tb.Text = text;
            tb.Tag = null;
            return;
        }

        var tags = new HashSet<string>(StringComparer.Ordinal);
        var inlines = new InlineCollection();
        bool changedSyntax = false;

        string[] lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        bool firstLine = true;
        foreach (string rawLine in lines)
        {
            if (string.IsNullOrWhiteSpace(rawLine))
            {
                continue;
            }

            if (!firstLine)
            {
                inlines.Add(new Run(" "));
            }

            firstLine = false;
            ReadOnlySpan<char> line = rawLine.AsSpan().Trim();

            if (TryParseHeading(line, out int level, out string headingText))
            {
                changedSyntax = true;
                tags.Add($"h{level}");
                tags.Add("heading");
                AppendInlines(inlines, headingText, tags, FontWeight.Bold, FontStyle.Normal, ref changedSyntax);
                continue;
            }

            if (TryParseUnorderedListItem(line, out string unorderedItem))
            {
                changedSyntax = true;
                tags.Add("li");
                tags.Add("list_item");
                AppendInlines(inlines, unorderedItem, tags, FontWeight.Normal, FontStyle.Normal, ref changedSyntax);
                continue;
            }

            if (TryParseOrderedListItem(line, out string orderedItem))
            {
                changedSyntax = true;
                tags.Add("li");
                tags.Add("list_item");
                AppendInlines(inlines, orderedItem, tags, FontWeight.Normal, FontStyle.Normal, ref changedSyntax);
                continue;
            }

            AppendInlines(inlines, line.ToString(), tags, FontWeight.Normal, FontStyle.Normal, ref changedSyntax);
        }

        if (!changedSyntax && tags.Count == 0)
        {
            tb.Inlines?.Clear();
            tb.Text = text;
            tb.Tag = null;
            return;
        }

        tb.Text = null;
        tb.Inlines = inlines;
        tb.Tag = tags.Count > 0 ? string.Join(' ', tags) : null;
    }

    private static bool MayContainMarkdown(string text)
    {
        if (text.Contains('*') || text.Contains('`') || text.Contains('\n') || text.Contains('\r'))
        {
            return true;
        }

        if (text.StartsWith('#') || text.StartsWith("- ", StringComparison.Ordinal))
        {
            return true;
        }

        return text.Contains("](", StringComparison.Ordinal);
    }

    private static void AppendInlines(
        InlineCollection inlines,
        string text,
        HashSet<string> tags,
        FontWeight weight,
        FontStyle style,
        ref bool changedSyntax
    )
    {
        int plainStart = 0;
        int i = 0;

        void Flush(int end)
        {
            if (end > plainStart)
            {
                inlines.Add(new Run(text[plainStart..end]) { FontWeight = weight, FontStyle = style });
            }
        }

        while (i < text.Length)
        {
            char ch = text[i];

            if (ch == '`')
            {
                int close = text.IndexOf('`', i + 1);
                if (close > i + 1)
                {
                    Flush(i);
                    changedSyntax = true;
                    tags.Add("code");
                    inlines.Add(
                        new Run(text[(i + 1)..close])
                        {
                            FontFamily = s_monoFont,
                            FontWeight = weight,
                            FontStyle = style,
                        }
                    );
                    i = close + 1;
                    plainStart = i;
                    continue;
                }
            }
            else if (ch == '*' && i + 1 < text.Length && text[i + 1] == '*')
            {
                int close = text.IndexOf("**", i + 2, StringComparison.Ordinal);
                if (close > i + 2)
                {
                    Flush(i);
                    changedSyntax = true;
                    tags.Add("strong");
                    AppendInlines(inlines, text[(i + 2)..close], tags, FontWeight.Bold, style, ref changedSyntax);
                    i = close + 2;
                    plainStart = i;
                    continue;
                }
            }
            else if (ch == '*')
            {
                int close = text.IndexOf('*', i + 1);
                if (close > i + 1)
                {
                    Flush(i);
                    changedSyntax = true;
                    tags.Add("em");
                    tags.Add("emphasis");
                    AppendInlines(inlines, text[(i + 1)..close], tags, weight, FontStyle.Italic, ref changedSyntax);
                    i = close + 1;
                    plainStart = i;
                    continue;
                }
            }
            else if (
                ch is '!' or '['
                && TryParseLinkOrImage(text, i, out int labelStart, out int labelEnd, out int endIndex)
            )
            {
                Flush(i);
                changedSyntax = true;
                AppendInlines(inlines, text[labelStart..labelEnd], tags, weight, style, ref changedSyntax);
                i = endIndex;
                plainStart = i;
                continue;
            }

            i++;
        }

        Flush(text.Length);
    }

    private static bool TryParseHeading(ReadOnlySpan<char> line, out int level, out string content)
    {
        level = 0;
        content = string.Empty;

        int i = 0;
        while (i < line.Length && i < 6 && line[i] == '#')
        {
            i++;
        }

        if (i == 0 || i >= line.Length || line[i] != ' ')
        {
            return false;
        }

        level = i;
        content = line[(i + 1)..].Trim().ToString();
        return true;
    }

    private static bool TryParseUnorderedListItem(ReadOnlySpan<char> line, out string content)
    {
        if (line.Length >= 2 && (line[0] is '-' or '*' or '+') && line[1] == ' ')
        {
            content = line[2..].Trim().ToString();
            return true;
        }

        content = string.Empty;
        return false;
    }

    private static bool TryParseOrderedListItem(ReadOnlySpan<char> line, out string content)
    {
        int i = 0;
        while (i < line.Length && char.IsAsciiDigit(line[i]))
        {
            i++;
        }

        if (i > 0 && i + 1 < line.Length && line[i] is '.' or ')' && line[i + 1] == ' ')
        {
            content = line[(i + 2)..].Trim().ToString();
            return true;
        }

        content = string.Empty;
        return false;
    }

    private static bool TryParseLinkOrImage(
        string text,
        int start,
        out int labelStart,
        out int labelEnd,
        out int endIndex
    )
    {
        labelStart = 0;
        labelEnd = 0;
        endIndex = 0;

        int openBracket = text[start] == '!' ? start + 1 : start;
        if (openBracket >= text.Length || text[openBracket] != '[')
        {
            return false;
        }

        int closeBracket = text.IndexOf(']', openBracket + 1);
        if (closeBracket < 0 || closeBracket + 1 >= text.Length || text[closeBracket + 1] != '(')
        {
            return false;
        }

        int closeParen = text.IndexOf(')', closeBracket + 2);
        if (closeParen < 0)
        {
            return false;
        }

        labelStart = openBracket + 1;
        labelEnd = closeBracket;
        endIndex = closeParen + 1;
        return true;
    }
}
