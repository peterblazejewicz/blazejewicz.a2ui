using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace Blazejewicz.A2Ui.Core.Functions;

public static partial class RegexSubset
{
    private const int MaxZeroWidthRepeat = 16;
    private const long MaxChoiceBudget = 4096;
    private const long BudgetSentinel = MaxChoiceBudget + 1;
    private const int MaxBoundedOverlapSpan = 64;
    private const long MaxBacktrackWork = (long)MaxRegexValueCodePoints * MaxRegexValueCodePoints;
    private const long WorkSentinel = MaxBacktrackWork + 1;
    private const int MaxCacheEntries = 256;

    private static readonly ConcurrentDictionary<string, Regex> s_regexCache = new(StringComparer.Ordinal);

    private static long SaturatingMultiply(long a, long b, long sentinel = BudgetSentinel)
    {
        if (a <= 0 || b <= 0)
        {
            return 0;
        }

        if (a >= sentinel || b >= sentinel)
        {
            return sentinel;
        }

        long product = a * b;
        return product > sentinel ? sentinel : product;
    }

    private static long SaturatingPow(long factor, int exponent)
    {
        if (exponent <= 0 || factor == 1)
        {
            return 1;
        }

        if (factor <= 0)
        {
            return 0;
        }

        if (factor >= BudgetSentinel)
        {
            return BudgetSentinel;
        }

        long result = 1;
        long cur = factor;
        int e = exponent;
        while (e > 0)
        {
            if ((e & 1) != 0)
            {
                result = SaturatingMultiply(result, cur);
                if (result >= BudgetSentinel)
                {
                    return BudgetSentinel;
                }
            }

            e >>= 1;
            if (e > 0)
            {
                cur = SaturatingMultiply(cur, cur);
            }
        }

        return result;
    }

    private static List<CodePointRange> PrependFollow(
        RegexNode item,
        IReadOnlyList<CodePointRange> follow
    )
    {
        List<CodePointRange> itemFirst = FirstWithLookahead(item);
        return Nullable(item)
            ? NormalizeRanges(follow.Concat(itemFirst))
            : itemFirst;
    }

    private static long InternalAmbiguityFactor(RegexNode node, IReadOnlyList<CodePointRange> follow)
    {
        switch (node)
        {
            case EmptyNode or CharSetNode or AnchorNode:
                return 1;
            case GroupNode g:
                return InternalAmbiguityFactor(g.Child, follow);
            case LookaheadNode l:
                return InternalAmbiguityFactor(l.Child, []);
            case AltNode a:
                long maxBranch = 1;
                foreach (RegexNode branch in a.Branches)
                {
                    long f = InternalAmbiguityFactor(branch, follow);
                    if (f > maxBranch)
                    {
                        maxBranch = f;
                    }
                }

                return maxBranch;
            case ConcatNode c:
                long prod = 1;
                IReadOnlyList<CodePointRange> curFollow = follow;
                for (int i = c.Items.Count - 1; i >= 0; i--)
                {
                    RegexNode item = c.Items[i];
                    prod = SaturatingMultiply(prod, InternalAmbiguityFactor(item, curFollow));
                    if (prod >= BudgetSentinel)
                    {
                        return BudgetSentinel;
                    }

                    curFollow = PrependFollow(item, curFollow);
                }

                return prod;
            case RepeatNode r:
                if (r.Max is not int max || max == 0)
                {
                    return 1;
                }

                IReadOnlyList<CodePointRange> bodyFollow = max > 1
                    ? NormalizeRanges(follow.Concat(FirstWithLookahead(r.Child)))
                    : follow;
                long repeated = SaturatingPow(InternalAmbiguityFactor(r.Child, bodyFollow), max);
                if (max > r.Min && RangesOverlap(Chars(r.Child), follow))
                {
                    repeated = SaturatingMultiply(repeated, max - r.Min + 1);
                }

                return repeated;
            default:
                return 1;
        }
    }

    private static bool HasNestedQuantifier(RegexNode node, IReadOnlyList<CodePointRange> follow)
    {
        switch (node)
        {
            case EmptyNode or CharSetNode or AnchorNode:
                return false;
            case GroupNode g:
                return HasNestedQuantifier(g.Child, follow);
            case LookaheadNode l:
                return HasNestedQuantifier(l.Child, []);
            case AltNode a:
                foreach (RegexNode branch in a.Branches)
                {
                    if (HasNestedQuantifier(branch, follow))
                    {
                        return true;
                    }
                }

                return false;
            case ConcatNode c:
                IReadOnlyList<CodePointRange> curFollow = follow;
                for (int i = c.Items.Count - 1; i >= 0; i--)
                {
                    RegexNode item = c.Items[i];
                    if (HasNestedQuantifier(item, curFollow))
                    {
                        return true;
                    }

                    curFollow = PrependFollow(item, curFollow);
                }

                return false;
            case RepeatNode r:
                bool canConsume = Chars(r.Child).Count > 0;
                if (!canConsume && (r.Max is null || r.Max > MaxZeroWidthRepeat))
                {
                    return true;
                }

                if (r.Max is null or > 1)
                {
                    if (HasUnbounded(r.Child))
                    {
                        return true;
                    }

                    if (canConsume)
                    {
                        if (Nullable(r.Child))
                        {
                            return true;
                        }

                        IReadOnlyList<CodePointRange> bodyFollow = NormalizeRanges(follow.Concat(FirstWithLookahead(r.Child)));
                        long childFactor = InternalAmbiguityFactor(r.Child, bodyFollow);
                        if (r.Max is null)
                        {
                            if (childFactor > 1)
                            {
                                return true;
                            }
                        }
                        else
                        {
                            long totalFactor = SaturatingPow(childFactor, r.Max.Value);
                            if (r.Max.Value > r.Min && childFactor > 1 && RangesOverlap(Chars(r.Child), follow))
                            {
                                totalFactor = SaturatingMultiply(totalFactor, r.Max.Value - r.Min + 1);
                            }

                            if (totalFactor > MaxChoiceBudget)
                            {
                                return true;
                            }
                        }
                    }
                }

                IReadOnlyList<CodePointRange> childFollow = r.Max is null or > 1
                    ? NormalizeRanges(follow.Concat(FirstWithLookahead(r.Child)))
                    : follow;
                return HasNestedQuantifier(r.Child, childFollow);
            default:
                return false;
        }
    }

    private static bool BranchesOverlap(IReadOnlyList<RegexNode> branches)
    {
        var firstSets = branches.Select(b => First(Unwrap(b))).ToList();
        for (int i = 0; i < firstSets.Count; i++)
        {
            for (int j = i + 1; j < firstSets.Count; j++)
            {
                if (RangesOverlap(firstSets[i], firstSets[j]))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool ContainsOverlappingAlternation(RegexNode node) => node switch
    {
        EmptyNode or CharSetNode or AnchorNode or LookaheadNode => false,
        GroupNode g => ContainsOverlappingAlternation(g.Child),
        RepeatNode r => r.Max != 0 && ContainsOverlappingAlternation(r.Child),
        ConcatNode c => c.Items.Any(ContainsOverlappingAlternation),
        AltNode a => BranchesOverlap(a.Branches) || a.Branches.Any(ContainsOverlappingAlternation),
        _ => false,
    };

    private static long CumulativeBranchFactor(RegexNode node, IReadOnlyList<CodePointRange> follow)
    {
        switch (node)
        {
            case EmptyNode or CharSetNode or AnchorNode or LookaheadNode:
                return 1;
            case GroupNode g:
                return CumulativeBranchFactor(g.Child, follow);
            case AltNode a:
                long sum = 0;
                foreach (RegexNode branch in a.Branches)
                {
                    sum += CumulativeBranchFactor(branch, follow);
                    if (sum >= BudgetSentinel)
                    {
                        return BudgetSentinel;
                    }
                }

                return sum;
            case ConcatNode c:
                long prod = 1;
                IReadOnlyList<CodePointRange> curFollow = follow;
                for (int i = c.Items.Count - 1; i >= 0; i--)
                {
                    RegexNode item = c.Items[i];
                    prod = SaturatingMultiply(prod, CumulativeBranchFactor(item, curFollow));
                    if (prod >= BudgetSentinel)
                    {
                        return BudgetSentinel;
                    }

                    curFollow = PrependFollow(item, curFollow);
                }

                return prod;
            case RepeatNode r:
                if (r.Max is not int max)
                {
                    return CumulativeBranchFactor(r.Child, NormalizeRanges(follow.Concat(FirstWithLookahead(r.Child))));
                }

                if (max == 0)
                {
                    return 1;
                }

                IReadOnlyList<CodePointRange> bodyFollow = max > 1
                    ? NormalizeRanges(follow.Concat(FirstWithLookahead(r.Child)))
                    : follow;
                long repeated = SaturatingPow(CumulativeBranchFactor(r.Child, bodyFollow), max);
                if (max > r.Min && RangesOverlap(Chars(r.Child), follow))
                {
                    repeated = SaturatingMultiply(repeated, max - r.Min + 1);
                }

                return repeated;
            default:
                return 1;
        }
    }

    private static bool HasOverlappingAlternation(RegexNode node, IReadOnlyList<CodePointRange> follow)
    {
        switch (node)
        {
            case EmptyNode or CharSetNode or AnchorNode:
                return false;
            case GroupNode g:
                return HasOverlappingAlternation(g.Child, follow);
            case LookaheadNode l:
                return HasOverlappingAlternation(l.Child, []);
            case AltNode a:
                foreach (RegexNode branch in a.Branches)
                {
                    if (HasOverlappingAlternation(branch, follow))
                    {
                        return true;
                    }
                }

                return false;
            case ConcatNode c:
                IReadOnlyList<CodePointRange> curFollow = follow;
                for (int i = c.Items.Count - 1; i >= 0; i--)
                {
                    RegexNode item = c.Items[i];
                    if (HasOverlappingAlternation(item, curFollow))
                    {
                        return true;
                    }

                    curFollow = PrependFollow(item, curFollow);
                }

                return false;
            case RepeatNode r:
                if (ContainsOverlappingAlternation(r.Child))
                {
                    if (r.Max is null)
                    {
                        return true;
                    }

                    if (r.Max.Value > 1 && CumulativeBranchFactor(r, follow) > MaxChoiceBudget)
                    {
                        return true;
                    }
                }

                IReadOnlyList<CodePointRange> childFollow = r.Max is null or > 1
                    ? NormalizeRanges(follow.Concat(FirstWithLookahead(r.Child)))
                    : follow;
                return HasOverlappingAlternation(r.Child, childFollow);
            default:
                return false;
        }
    }

    private static bool ConcatHasAdjacentOverlap(IReadOnlyList<RegexNode> items)
    {
        for (int i = 0; i < items.Count; i++)
        {
            if (Unwrap(items[i]) is not RepeatNode rx)
            {
                continue;
            }

            bool xUnbounded = rx.Max is null;
            bool xLargeBounded = rx.Max is int xMax && xMax - rx.Min > MaxBoundedOverlapSpan;
            if (!xUnbounded && !xLargeBounded)
            {
                continue;
            }

            List<CodePointRange> xLast = Last(rx.Child);
            List<CodePointRange>? xChars = null;
            for (int j = i + 1; j < items.Count; j++)
            {
                if (Unwrap(items[j]) is RepeatNode ry)
                {
                    bool yUnbounded = ry.Max is null;
                    bool yLargeBounded = ry.Max is int yMax && yMax - ry.Min > MaxBoundedOverlapSpan;
                    if (yUnbounded && RangesOverlap(xLast, Chars(ry.Child)))
                    {
                        return true;
                    }

                    if (xUnbounded && yLargeBounded && RangesOverlap(xChars ??= Chars(rx.Child), First(ry.Child)))
                    {
                        return true;
                    }
                }

                if (!Nullable(items[j]))
                {
                    break;
                }
            }
        }

        return false;
    }

    private static bool HasAdjacentOverlap(RegexNode node) => node switch
    {
        EmptyNode or CharSetNode or AnchorNode => false,
        GroupNode g => HasAdjacentOverlap(g.Child),
        LookaheadNode l => HasAdjacentOverlap(l.Child),
        RepeatNode r => HasAdjacentOverlap(r.Child),
        ConcatNode c => ConcatHasAdjacentOverlap(c.Items) || c.Items.Any(HasAdjacentOverlap),
        AltNode a => a.Branches.Any(HasAdjacentOverlap),
        _ => false,
    };

    private static bool IsStartAnchored(RegexNode node) => node switch
    {
        AnchorNode { Anchor: AnchorKind.Start } => true,
        GroupNode g => IsStartAnchored(g.Child),
        ConcatNode c => c.Items.Count > 0 && IsStartAnchored(c.Items[0]),
        AltNode a => a.Branches.Count > 0 && a.Branches.All(IsStartAnchored),
        _ => false,
    };

    private static long EstimateBacktrackWork(RegexNode node, IReadOnlyList<CodePointRange> follow)
    {
        switch (node)
        {
            case EmptyNode or CharSetNode or AnchorNode:
                return 1;
            case GroupNode g:
                return EstimateBacktrackWork(g.Child, follow);
            case LookaheadNode l:
                return EstimateBacktrackWork(l.Child, []);
            case AltNode a:
                long maxBranch = 1;
                foreach (RegexNode branch in a.Branches)
                {
                    long branchWork = EstimateBacktrackWork(branch, follow);
                    if (branchWork > maxBranch)
                    {
                        maxBranch = branchWork;
                    }
                }

                return maxBranch;
            case ConcatNode c:
                long seqWork = 1;
                IReadOnlyList<CodePointRange> curFollow = follow;
                for (int i = c.Items.Count - 1; i >= 0; i--)
                {
                    RegexNode item = c.Items[i];
                    if (item is LookaheadNode l)
                    {
                        long laWork = EstimateBacktrackWork(l.Child, []);
                        if (laWork > seqWork)
                        {
                            seqWork = laWork;
                        }
                    }
                    else
                    {
                        long itemWork = EstimateBacktrackWork(item, curFollow);
                        seqWork = SaturatingMultiply(seqWork, itemWork, WorkSentinel);
                    }

                    if (seqWork >= WorkSentinel)
                    {
                        return WorkSentinel;
                    }

                    curFollow = PrependFollow(item, curFollow);
                }

                return seqWork;
            case RepeatNode r:
                if (r.Max == 0)
                {
                    return 1;
                }

                IReadOnlyList<CodePointRange> bodyFollow = r.Max is null or > 1
                    ? NormalizeRanges(follow.Concat(FirstWithLookahead(r.Child)))
                    : follow;
                long work = EstimateBacktrackWork(r.Child, bodyFollow);
                if (r.Max is null)
                {
                    if (RangesOverlap(Chars(r.Child), follow))
                    {
                        work = SaturatingMultiply(work, MaxRegexValueCodePoints, WorkSentinel);
                    }
                }
                else if (r.Max.Value > r.Min && RangesOverlap(Chars(r.Child), follow))
                {
                    work = SaturatingMultiply(work, r.Max.Value - r.Min + 1, WorkSentinel);
                }

                return work;
            default:
                return 1;
        }
    }

    private static bool ExceedsBacktrackBudget(RegexNode node)
    {
        if (Unwrap(node) is AltNode alt)
        {
            foreach (RegexNode branch in alt.Branches)
            {
                if (ExceedsBacktrackBudget(branch))
                {
                    return true;
                }
            }

            return false;
        }

        long startFactor = IsStartAnchored(node) ? 1 : MaxRegexValueCodePoints;
        long work = SaturatingMultiply(startFactor, EstimateBacktrackWork(node, []), WorkSentinel);
        return work > MaxBacktrackWork;
    }

    /// <summary>
    /// Checks the static A2UI regex safety rules on a parsed <see cref="RegexNode"/> AST.
    /// </summary>
    /// <returns>Rejection token if unsafe, or null if safe.</returns>
    internal static string? CheckRegexSafety(string pattern, RegexNode tree)
    {
        if (CountCodePoints(pattern) > MaxRegexPatternCodePoints)
        {
            return "PATTERN_TOO_LONG";
        }

        if (HasNestedQuantifier(tree, []))
        {
            return "NESTED_QUANTIFIER";
        }

        if (HasOverlappingAlternation(tree, []))
        {
            return "OVERLAPPING_ALTERNATION";
        }

        if (HasAdjacentOverlap(tree))
        {
            return "ADJACENT_OVERLAP";
        }

        if (ExceedsBacktrackBudget(tree))
        {
            return "BACKTRACK_BUDGET_EXCEEDED";
        }

        return null;
    }

    private static Regex GetOrCreateRegex(string pattern)
    {
        if (s_regexCache.TryGetValue(pattern, out var cached))
        {
            return cached;
        }

        string translated = TranslatePattern(pattern);
        var regex = new Regex(
            translated,
            RegexOptions.ECMAScript | RegexOptions.CultureInvariant,
            TimeSpan.FromSeconds(1)
        );

        if (s_regexCache.Count >= MaxCacheEntries)
        {
            s_regexCache.Clear();
        }

        s_regexCache[pattern] = regex;
        return regex;
    }
}
