namespace Blazejewicz.A2Ui.Core.Functions;

/// <summary>
/// Closed inclusive Unicode scalar range <c>[Start, End]</c>.
/// </summary>
internal readonly record struct CodePointRange(int Start, int End);

/// <summary>
/// Zero-width anchor kinds supported by the A2UI regex dialect.
/// </summary>
internal enum AnchorKind
{
    /// <summary>Start of input (^).</summary>
    Start,
    /// <summary>End of input ($).</summary>
    End,
    /// <summary>ASCII word boundary (\b).</summary>
    WordBoundary,
    /// <summary>ASCII not-word boundary (\B).</summary>
    NotWordBoundary,
}

/// <summary>
/// Abstract syntax tree node for the A2UI portable regex subset.
/// </summary>
internal abstract record RegexNode;

/// <summary>Empty pattern node.</summary>
internal sealed record EmptyNode : RegexNode;

/// <summary>Character set node containing normalized Unicode code point ranges.</summary>
internal sealed record CharSetNode(IReadOnlyList<CodePointRange> Ranges) : RegexNode;

/// <summary>Group node wrapping a child expression.</summary>
internal sealed record GroupNode(bool Capturing, RegexNode Child) : RegexNode;

/// <summary>Lookahead assertion node.</summary>
internal sealed record LookaheadNode(bool Negated, RegexNode Child) : RegexNode;

/// <summary>Zero-width anchor node.</summary>
internal sealed record AnchorNode(AnchorKind Anchor) : RegexNode;

/// <summary>Concatenation of sequential expressions.</summary>
internal sealed record ConcatNode(IReadOnlyList<RegexNode> Items) : RegexNode;

/// <summary>Alternation of branches.</summary>
internal sealed record AltNode(IReadOnlyList<RegexNode> Branches) : RegexNode;

/// <summary>Quantified repetition node.</summary>
internal sealed record RepeatNode(RegexNode Child, int Min, int? Max, bool Lazy) : RegexNode;

public static partial class RegexSubset
{
    private const int SurrogateStart = 0xd800;
    private const int SurrogateEnd = 0xdfff;
    private const int MaxCodePoint = 0x10ffff;

    /// <summary>
    /// Normalizes, sorts, merges, and strips UTF-16 surrogates from code-point intervals.
    /// </summary>
    internal static List<CodePointRange> NormalizeRanges(IEnumerable<CodePointRange> ranges)
    {
        var split = new List<CodePointRange>();
        foreach (var r in ranges)
        {
            split.AddRange(ExcludeSurrogates(r));
        }

        if (split.Count <= 1)
        {
            return split;
        }

        split.Sort((a, b) => a.Start != b.Start ? a.Start.CompareTo(b.Start) : a.End.CompareTo(b.End));

        var merged = new List<CodePointRange> { split[0] };
        for (int i = 1; i < split.Count; i++)
        {
            var prev = merged[^1];
            var curr = split[i];
            if (curr.Start <= prev.End + 1)
            {
                merged[^1] = new CodePointRange(prev.Start, Math.Max(prev.End, curr.End));
            }
            else
            {
                merged.Add(curr);
            }
        }

        return merged;
    }

    /// <summary>
    /// Computes the complement of ranges over all Unicode scalar values (U+0000..U+10FFFF excluding surrogates).
    /// </summary>
    internal static List<CodePointRange> ComplementRanges(IReadOnlyList<CodePointRange> ranges)
    {
        var withSurrogates = new List<CodePointRange>(ranges) { new(SurrogateStart, SurrogateEnd) };
        var excluded = NormalizeRanges(withSurrogates);
        var result = new List<CodePointRange>();
        int cursor = 0;

        foreach (var r in excluded)
        {
            if (r.Start > cursor)
            {
                result.Add(new CodePointRange(cursor, r.Start - 1));
            }

            cursor = r.End + 1;
        }

        if (cursor <= MaxCodePoint)
        {
            result.Add(new CodePointRange(cursor, MaxCodePoint));
        }

        var finalResult = new List<CodePointRange>();
        foreach (var r in result)
        {
            finalResult.AddRange(ExcludeSurrogates(r));
        }

        return finalResult;
    }

    /// <summary>
    /// Returns true if two normalized CodePointRange lists share at least one code point.
    /// </summary>
    internal static bool RangesOverlap(IReadOnlyList<CodePointRange> a, IReadOnlyList<CodePointRange> b)
    {
        int i = 0;
        int j = 0;
        while (i < a.Count && j < b.Count)
        {
            if (a[i].End < b[j].Start)
            {
                i++;
            }
            else if (b[j].End < a[i].Start)
            {
                j++;
            }
            else
            {
                return true;
            }
        }

        return false;
    }

    private static List<CodePointRange> ExcludeSurrogates(CodePointRange r)
    {
        if (r.Start > r.End)
        {
            return [];
        }

        if (r.End < SurrogateStart || r.Start > SurrogateEnd)
        {
            return [r];
        }

        var outList = new List<CodePointRange>();
        if (r.Start < SurrogateStart)
        {
            outList.Add(new CodePointRange(r.Start, SurrogateStart - 1));
        }

        if (r.End > SurrogateEnd)
        {
            outList.Add(new CodePointRange(SurrogateEnd + 1, r.End));
        }

        return outList;
    }

    /// <summary>
    /// Strips outer non-capturing or capturing group wrappers from node.
    /// </summary>
    internal static RegexNode Unwrap(RegexNode node)
    {
        RegexNode curr = node;
        while (curr is GroupNode g)
        {
            curr = g.Child;
        }

        return curr;
    }

    /// <summary>
    /// Returns true if node can match the empty string ("").
    /// </summary>
    internal static bool Nullable(RegexNode node) => node switch
    {
        EmptyNode or AnchorNode or LookaheadNode => true,
        CharSetNode => false,
        GroupNode g => Nullable(g.Child),
        RepeatNode r => r.Min == 0 || Nullable(r.Child),
        ConcatNode c => c.Items.All(Nullable),
        AltNode a => a.Branches.Any(Nullable),
        _ => false,
    };

    /// <summary>
    /// Returns the normalized set of code points that can start a non-empty match of node.
    /// </summary>
    internal static List<CodePointRange> First(RegexNode node) => node switch
    {
        EmptyNode or AnchorNode or LookaheadNode => [],
        CharSetNode cs => [.. cs.Ranges],
        GroupNode g => First(g.Child),
        RepeatNode r => r.Max == 0 ? [] : First(r.Child),
        AltNode a => NormalizeRanges(a.Branches.SelectMany(First)),
        ConcatNode c => FirstConcat(c.Items),
        _ => [],
    };

    private static List<CodePointRange> FirstConcat(IReadOnlyList<RegexNode> items)
    {
        var acc = new List<CodePointRange>();
        foreach (var item in items)
        {
            acc.AddRange(First(item));
            if (!Nullable(item))
            {
                break;
            }
        }

        return NormalizeRanges(acc);
    }

    /// <summary>
    /// Returns the normalized union of all character sets consumed in node outside lookaheads.
    /// </summary>
    internal static List<CodePointRange> Chars(RegexNode node) => node switch
    {
        EmptyNode or AnchorNode or LookaheadNode => [],
        CharSetNode cs => [.. cs.Ranges],
        GroupNode g => Chars(g.Child),
        RepeatNode r => r.Max == 0 ? [] : Chars(r.Child),
        ConcatNode c => NormalizeRanges(c.Items.SelectMany(Chars)),
        AltNode a => NormalizeRanges(a.Branches.SelectMany(Chars)),
        _ => [],
    };

    /// <summary>
    /// Returns true if node or any descendant contains an unbounded quantifier (Max == null).
    /// </summary>
    internal static bool HasUnbounded(RegexNode node) => node switch
    {
        EmptyNode or CharSetNode or AnchorNode => false,
        GroupNode g => HasUnbounded(g.Child),
        LookaheadNode l => HasUnbounded(l.Child),
        RepeatNode r => r.Max is null || HasUnbounded(r.Child),
        ConcatNode c => c.Items.Any(HasUnbounded),
        AltNode a => a.Branches.Any(HasUnbounded),
        _ => false,
    };

    private static List<CodePointRange> Last(RegexNode node) => node switch
    {
        EmptyNode or AnchorNode or LookaheadNode => [],
        CharSetNode cs => [.. cs.Ranges],
        GroupNode g => Last(g.Child),
        RepeatNode r => r.Max == 0 ? [] : Last(r.Child),
        AltNode a => NormalizeRanges(a.Branches.SelectMany(Last)),
        ConcatNode c => LastConcat(c.Items),
        _ => [],
    };

    private static List<CodePointRange> LastConcat(IReadOnlyList<RegexNode> items)
    {
        var acc = new List<CodePointRange>();
        for (int i = items.Count - 1; i >= 0; i--)
        {
            RegexNode item = items[i];
            acc.AddRange(Last(item));
            if (!Nullable(item))
            {
                break;
            }
        }

        return NormalizeRanges(acc);
    }

    private static List<CodePointRange> FirstWithLookahead(RegexNode node) => node switch
    {
        EmptyNode or AnchorNode => [],
        LookaheadNode l => First(l.Child),
        CharSetNode cs => [.. cs.Ranges],
        GroupNode g => FirstWithLookahead(g.Child),
        RepeatNode r => r.Max == 0 ? [] : FirstWithLookahead(r.Child),
        AltNode a => NormalizeRanges(a.Branches.SelectMany(FirstWithLookahead)),
        ConcatNode c => FirstWithLookaheadConcat(c.Items),
        _ => [],
    };

    private static List<CodePointRange> FirstWithLookaheadConcat(IReadOnlyList<RegexNode> items)
    {
        var acc = new List<CodePointRange>();
        foreach (var item in items)
        {
            acc.AddRange(FirstWithLookahead(item));
            if (!Nullable(item))
            {
                break;
            }
        }

        return NormalizeRanges(acc);
    }
}
