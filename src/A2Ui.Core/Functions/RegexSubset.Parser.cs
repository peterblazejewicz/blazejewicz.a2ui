using System.Collections.Frozen;

namespace Blazejewicz.A2Ui.Core.Functions;

public static partial class RegexSubset
{
    private const int MaxQuantifierBound = 65535;

    private static readonly CodePointRange[] s_digitRanges = [new(0x30, 0x39)];

    private static readonly CodePointRange[] s_wordRanges =
    [
        new(0x30, 0x39),
        new(0x41, 0x5a),
        new(0x5f, 0x5f),
        new(0x61, 0x7a),
    ];

    private static readonly CodePointRange[] s_spaceRanges =
    [
        new(0x09, 0x0d),
        new(0x20, 0x20),
        new(0xa0, 0xa0),
        new(0x1680, 0x1680),
        new(0x2000, 0x200a),
        new(0x2028, 0x2029),
        new(0x202f, 0x202f),
        new(0x205f, 0x205f),
        new(0x3000, 0x3000),
        new(0xfeff, 0xfeff),
    ];

    private static readonly CodePointRange[] s_lineTerminatorRanges =
    [
        new(0x0a, 0x0a),
        new(0x0d, 0x0d),
        new(0x2028, 0x2029),
    ];

    private static readonly FrozenSet<int> s_syntaxChars = FrozenSet.ToFrozenSet(
        [
            0x5e, // ^
            0x24, // $
            0x5c, // \
            0x2e, // .
            0x2a, // *
            0x2b, // +
            0x3f, // ?
            0x28, // (
            0x29, // )
            0x5b, // [
            0x5d, // ]
            0x7b, // {
            0x7d, // }
            0x7c, // |
            0x2f, // /
        ]
    );

    private static readonly Dictionary<int, int> s_controlEscapes = new()
    {
        [0x74] = 0x09, // \t
        [0x6e] = 0x0a, // \n
        [0x76] = 0x0b, // \v
        [0x66] = 0x0c, // \f
        [0x72] = 0x0d, // \r
    };

    private static readonly List<CodePointRange> s_notDigitRanges = ComplementRanges(s_digitRanges);
    private static readonly List<CodePointRange> s_notWordRanges = ComplementRanges(s_wordRanges);
    private static readonly List<CodePointRange> s_notSpaceRanges = ComplementRanges(s_spaceRanges);
    private static readonly List<CodePointRange> s_dotRanges = ComplementRanges(s_lineTerminatorRanges);

    private static readonly Dictionary<int, IReadOnlyList<CodePointRange>> s_classEscapes = new()
    {
        [0x64] = s_digitRanges,
        [0x44] = s_notDigitRanges,
        [0x77] = s_wordRanges,
        [0x57] = s_notWordRanges,
        [0x73] = s_spaceRanges,
        [0x53] = s_notSpaceRanges,
    };

    private static int[] ToCodePoints(string pattern)
    {
        var cps = new List<int>();
        for (int i = 0; i < pattern.Length; i++)
        {
            char cu = pattern[i];
            if (char.IsHighSurrogate(cu))
            {
                char low = i + 1 < pattern.Length ? pattern[i + 1] : '\0';
                if (!char.IsLowSurrogate(low))
                {
                    throw new RegexSyntaxException("Lone high surrogate in pattern", unsupported: true);
                }

                cps.Add(char.ConvertToUtf32(cu, low));
                i++;
            }
            else if (char.IsLowSurrogate(cu))
            {
                throw new RegexSyntaxException("Lone low surrogate in pattern", unsupported: true);
            }
            else
            {
                cps.Add(cu);
            }
        }

        return [.. cps];
    }

    private sealed class Scanner(int[] cps)
    {
        private readonly int[] _cps = cps;
        private int _pos;

        public bool Eof => this._pos >= this._cps.Length;

        public int LookaheadDepth { get; set; }

        public int Peek(int offset = 0)
        {
            int idx = this._pos + offset;
            return idx >= 0 && idx < this._cps.Length ? this._cps[idx] : -1;
        }

        public int Next()
        {
            if (this._pos >= this._cps.Length)
            {
                throw new RegexSyntaxException("Unexpected end of pattern", unsupported: false);
            }

            return this._cps[this._pos++];
        }

        public bool Eat(int cp)
        {
            if (this._pos < this._cps.Length && this._cps[this._pos] == cp)
            {
                this._pos++;
                return true;
            }

            return false;
        }
    }

    private static bool IsAsciiDigit(int cp) => cp is >= 0x30 and <= 0x39;

    private static int HexValue(int cp) => cp switch
    {
        >= 0x30 and <= 0x39 => cp - 0x30,
        >= 0x41 and <= 0x46 => cp - 0x41 + 10,
        >= 0x61 and <= 0x66 => cp - 0x61 + 10,
        _ => -1,
    };

    private static int ParseFixedHex(Scanner s, int digits)
    {
        int value = 0;
        for (int i = 0; i < digits; i++)
        {
            int hv = HexValue(s.Peek());
            if (hv < 0)
            {
                throw new RegexSyntaxException("Invalid hexadecimal escape", unsupported: false);
            }

            s.Next();
            value = (value << 4) | hv;
        }

        return value;
    }

    private static int ParseUnicodeEscape(Scanner s)
    {
        if (!s.Eat(0x7b)) // '{'
        {
            int cp = ParseFixedHex(s, 4);
            if (cp is >= SurrogateStart and <= SurrogateEnd)
            {
                throw new RegexSyntaxException("Surrogate code point escape is not supported", unsupported: true);
            }

            return cp;
        }

        int value = 0;
        int count = 0;
        while (!s.Eof && s.Peek() != 0x7d) // '}'
        {
            int hv = HexValue(s.Peek());
            if (hv < 0)
            {
                throw new RegexSyntaxException("Invalid braced Unicode escape", unsupported: false);
            }

            s.Next();
            value = (value * 16) + hv;
            count++;
            if (value > MaxCodePoint)
            {
                throw new RegexSyntaxException("Unicode escape exceeds U+10FFFF", unsupported: false);
            }
        }

        if (count == 0 || !s.Eat(0x7d))
        {
            throw new RegexSyntaxException("Malformed braced Unicode escape", unsupported: false);
        }

        if (value is >= SurrogateStart and <= SurrogateEnd)
        {
            throw new RegexSyntaxException("Surrogate code point escape is not supported", unsupported: true);
        }

        return value;
    }

    private readonly record struct EscapeResult
    {
        public int? Single { get; init; }
        public IReadOnlyList<CodePointRange>? Ranges { get; init; }
        public AnchorKind? Anchor { get; init; }
    }

    private static int? ParseNumericOrHexEscape(Scanner s, int cp)
    {
        if (cp == 0x30) // '0'
        {
            if (IsAsciiDigit(s.Peek()))
            {
                throw new RegexSyntaxException("Octal escape is not supported", unsupported: true);
            }

            return 0x00;
        }

        if (cp is >= 0x31 and <= 0x39)
        {
            throw new RegexSyntaxException("Backreference or octal escape is not supported", unsupported: true);
        }

        if (cp == 0x78) // 'x'
        {
            return ParseFixedHex(s, 2);
        }

        if (cp == 0x75) // 'u'
        {
            return ParseUnicodeEscape(s);
        }

        return null;
    }

    private static EscapeResult ParseEscape(Scanner s, bool inClass)
    {
        if (s.Eof)
        {
            throw new RegexSyntaxException("Trailing backslash in pattern", unsupported: false);
        }

        int cp = s.Next();
        if (cp == 0x62) // 'b'
        {
            return inClass
                ? new EscapeResult { Single = 0x08 }
                : new EscapeResult { Anchor = AnchorKind.WordBoundary };
        }

        if (cp == 0x42) // 'B'
        {
            if (inClass)
            {
                throw new RegexSyntaxException(@"\B is not supported inside a character class", unsupported: true);
            }

            return new EscapeResult { Anchor = AnchorKind.NotWordBoundary };
        }

        if (s_classEscapes.TryGetValue(cp, out var classRanges))
        {
            return new EscapeResult { Ranges = classRanges };
        }

        if (s_controlEscapes.TryGetValue(cp, out int controlCp))
        {
            return new EscapeResult { Single = controlCp };
        }

        int? numOrHex = ParseNumericOrHexEscape(s, cp);
        if (numOrHex.HasValue)
        {
            return new EscapeResult { Single = numOrHex.Value };
        }

        if (s_syntaxChars.Contains(cp) || (inClass && cp == 0x2d))
        {
            return new EscapeResult { Single = cp };
        }

        throw new RegexSyntaxException("Unsupported escape sequence", unsupported: true);
    }

    private readonly record struct ClassAtom(int? Single, IReadOnlyList<CodePointRange> Ranges);

    private static ClassAtom ParseClassAtom(Scanner s)
    {
        int cp = s.Peek();
        if (cp == 0x5c) // '\'
        {
            s.Next();
            EscapeResult esc = ParseEscape(s, inClass: true);
            if (esc.Single.HasValue)
            {
                return new ClassAtom(esc.Single.Value, [new CodePointRange(esc.Single.Value, esc.Single.Value)]);
            }

            if (esc.Ranges is not null)
            {
                return new ClassAtom(null, esc.Ranges);
            }

            throw new RegexSyntaxException("Assertions are not valid in a character class", unsupported: true);
        }

        if (cp == 0x5b) // '['
        {
            throw new RegexSyntaxException("Nested character class is not supported", unsupported: true);
        }

        if (cp == 0x26 && s.Peek(1) == 0x26) // '&&'
        {
            throw new RegexSyntaxException("Character class intersection is not supported", unsupported: true);
        }

        int lit = s.Next();
        return new ClassAtom(lit, [new CodePointRange(lit, lit)]);
    }

    private static IReadOnlyList<CodePointRange> ParseClassItem(Scanner s)
    {
        ClassAtom firstAtom = ParseClassAtom(s);
        if (s.Peek() != 0x2d || s.Peek(1) == 0x5d) // '-' followed by ']'
        {
            return firstAtom.Ranges;
        }

        s.Next(); // consume '-'
        if (s.Peek() == 0x2d) // '--'
        {
            throw new RegexSyntaxException("Character class subtraction is not supported", unsupported: true);
        }

        ClassAtom secondAtom = ParseClassAtom(s);
        if (!firstAtom.Single.HasValue || !secondAtom.Single.HasValue)
        {
            throw new RegexSyntaxException("Character class escape cannot form a range", unsupported: false);
        }

        if (firstAtom.Single.Value > secondAtom.Single.Value)
        {
            throw new RegexSyntaxException("Character class range out of order", unsupported: false);
        }

        return [new CodePointRange(firstAtom.Single.Value, secondAtom.Single.Value)];
    }

    private static CharSetNode ParseClass(Scanner s)
    {
        bool negated = s.Eat(0x5e); // '^'
        var ranges = new List<CodePointRange>();
        while (!s.Eof && s.Peek() != 0x5d) // ']'
        {
            ranges.AddRange(ParseClassItem(s));
        }

        if (!s.Eat(0x5d))
        {
            throw new RegexSyntaxException("Unclosed character class", unsupported: false);
        }

        if (ranges.Count == 0)
        {
            throw new RegexSyntaxException("Empty character class", unsupported: false);
        }

        var normalized = NormalizeRanges(ranges);
        return new CharSetNode(negated ? ComplementRanges(normalized) : normalized);
    }

    private static int? ParseDecimalInt(Scanner s)
    {
        if (!IsAsciiDigit(s.Peek()))
        {
            return null;
        }

        long value = 0;
        while (IsAsciiDigit(s.Peek()))
        {
            value = (value * 10) + (s.Next() - 0x30);
            if (value > MaxQuantifierBound + 1)
            {
                value = MaxQuantifierBound + 1;
            }
        }

        return (int)value;
    }

    private static (int Min, int? Max) ParseBracedBounds(Scanner s)
    {
        int? min = ParseDecimalInt(s);
        if (!min.HasValue)
        {
            throw new RegexSyntaxException("Malformed brace quantifier", unsupported: true);
        }

        if (min.Value > MaxQuantifierBound)
        {
            throw new RegexSyntaxException($"Quantifier lower bound {min.Value} exceeds {MaxQuantifierBound}", unsupported: false);
        }

        if (s.Eat(0x7d)) // '}'
        {
            return (min.Value, min.Value);
        }

        if (!s.Eat(0x2c)) // ','
        {
            throw new RegexSyntaxException("Malformed brace quantifier", unsupported: true);
        }

        if (s.Eat(0x7d)) // '}'
        {
            return (min.Value, null);
        }

        int? max = ParseDecimalInt(s);
        if (!max.HasValue || !s.Eat(0x7d))
        {
            throw new RegexSyntaxException("Malformed brace quantifier", unsupported: true);
        }

        if (max.Value > MaxQuantifierBound)
        {
            throw new RegexSyntaxException($"Quantifier upper bound {max.Value} exceeds {MaxQuantifierBound}", unsupported: false);
        }

        if (max.Value < min.Value)
        {
            throw new RegexSyntaxException("Quantifier minimum exceeds maximum", unsupported: false);
        }

        return (min.Value, max.Value);
    }

    private static bool IsQuantifierStart(int cp) => cp is 0x2a or 0x2b or 0x3f or 0x7b; // '*', '+', '?', '{'

    private static RepeatNode ParseQuantifier(Scanner s, RegexNode child)
    {
        int q = s.Next();
        int min;
        int? max;

        if (q == 0x2a) // '*'
        {
            min = 0;
            max = null;
        }
        else if (q == 0x2b) // '+'
        {
            min = 1;
            max = null;
        }
        else if (q == 0x3f) // '?'
        {
            min = 0;
            max = 1;
        }
        else
        {
            (min, max) = ParseBracedBounds(s);
        }

        bool lazy = s.Eat(0x3f);
        if (IsQuantifierStart(s.Peek()))
        {
            throw new RegexSyntaxException("Possessive or chained quantifiers are not supported", unsupported: true);
        }

        return new RepeatNode(child, min, max, lazy);
    }

    private static RegexNode ParseGroup(Scanner s)
    {
        if (!s.Eat(0x3f)) // '?'
        {
            RegexNode body = ParseDisjunction(s);
            if (!s.Eat(0x29)) // ')'
            {
                throw new RegexSyntaxException("Unclosed group", unsupported: false);
            }

            return new GroupNode(Capturing: true, body);
        }

        int modifier = s.Peek();
        if (modifier is not (0x3a or 0x3d or 0x21)) // ':', '=', '!'
        {
            throw new RegexSyntaxException("Unsupported group extension", unsupported: true);
        }

        bool isLookahead = modifier is 0x3d or 0x21;
        if (isLookahead && s.LookaheadDepth > 0)
        {
            throw new RegexSyntaxException("Nested lookahead is not supported", unsupported: true);
        }

        s.Next();
        if (isLookahead)
        {
            s.LookaheadDepth++;
        }

        RegexNode childBody;
        try
        {
            childBody = ParseDisjunction(s);
        }
        finally
        {
            if (isLookahead)
            {
                s.LookaheadDepth--;
            }
        }

        if (!s.Eat(0x29))
        {
            throw new RegexSyntaxException("Unclosed group", unsupported: false);
        }

        if (modifier == 0x3a) // ':'
        {
            return new GroupNode(Capturing: false, childBody);
        }

        return new LookaheadNode(Negated: modifier == 0x21, childBody);
    }

    private static RegexNode ParseAtom(Scanner s)
    {
        int cp = s.Next();
        if (cp == 0x5e)
        {
            return new AnchorNode(AnchorKind.Start);
        }

        if (cp == 0x24)
        {
            return new AnchorNode(AnchorKind.End);
        }

        if (cp == 0x2e)
        {
            return new CharSetNode(s_dotRanges);
        }

        if (cp == 0x5b)
        {
            return ParseClass(s);
        }

        if (cp == 0x28)
        {
            return ParseGroup(s);
        }

        if (cp == 0x5c)
        {
            EscapeResult esc = ParseEscape(s, inClass: false);
            if (esc.Anchor.HasValue)
            {
                return new AnchorNode(esc.Anchor.Value);
            }

            if (esc.Ranges is not null)
            {
                return new CharSetNode(esc.Ranges);
            }

            return new CharSetNode([new CodePointRange(esc.Single!.Value, esc.Single.Value)]);
        }

        if (cp is 0x7b or 0x7d or 0x5d) // '{', '}', ']'
        {
            throw new RegexSyntaxException("Unescaped brace or bracket is not supported", unsupported: true);
        }

        if (cp is 0x2a or 0x2b or 0x3f) // '*', '+', '?'
        {
            throw new RegexSyntaxException("Nothing to repeat", unsupported: false);
        }

        return new CharSetNode([new CodePointRange(cp, cp)]);
    }

    private static RegexNode ParseTerm(Scanner s)
    {
        RegexNode atom = ParseAtom(s);
        if (!IsQuantifierStart(s.Peek()))
        {
            return atom;
        }

        if (atom is AnchorNode or LookaheadNode)
        {
            throw new RegexSyntaxException("Quantifier on an assertion is not supported", unsupported: true);
        }

        return ParseQuantifier(s, atom);
    }

    private static RegexNode ParseAlternative(Scanner s)
    {
        var items = new List<RegexNode>();
        while (!s.Eof && s.Peek() != 0x7c && s.Peek() != 0x29) // '|', ')'
        {
            items.Add(ParseTerm(s));
        }

        if (items.Count == 0)
        {
            return new EmptyNode();
        }

        if (items.Count == 1)
        {
            return items[0];
        }

        return new ConcatNode(items);
    }

    private static RegexNode ParseDisjunction(Scanner s)
    {
        var branches = new List<RegexNode> { ParseAlternative(s) };
        while (s.Eat(0x7c)) // '|'
        {
            branches.Add(ParseAlternative(s));
        }

        if (branches.Count == 1)
        {
            return branches[0];
        }

        return new AltNode(branches);
    }

    /// <summary>
    /// Parses an A2UI regex pattern into a <see cref="RegexNode"/> AST.
    /// </summary>
    internal static RegexNode ParseRegexSubset(string pattern)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        var s = new Scanner(ToCodePoints(pattern));
        RegexNode tree = ParseDisjunction(s);
        if (!s.Eof)
        {
            throw new RegexSyntaxException("Unmatched closing parenthesis", unsupported: false);
        }

        return tree;
    }
}
