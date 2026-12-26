using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Blazejewicz.A2Ui.Core.Functions;

/// <summary>
/// Implements the portable A2UI regex subset parser, linear-time static safety guard,
/// dialect translator, and evaluation engine per upstream specification.
/// </summary>
public static partial class RegexSubset
{
    /// <summary>Maximum allowed pattern length in Unicode code points.</summary>
    public const int MaxRegexPatternCodePoints = 256;

    /// <summary>Maximum allowed input value length in Unicode code points.</summary>
    public const int MaxRegexValueCodePoints = 4096;

    /// <summary>
    /// Exception thrown when an A2UI regex pattern violates subset syntax rules.
    /// </summary>
    public sealed class RegexSyntaxException : Exception
    {
        /// <summary>Whether the syntax error represents unsupported regex syntax.</summary>
        public bool Unsupported { get; }

        /// <summary>Initializes a new instance of <see cref="RegexSyntaxException"/>.</summary>
        public RegexSyntaxException()
        {
        }

        /// <summary>Initializes a new instance of <see cref="RegexSyntaxException"/> with a message.</summary>
        public RegexSyntaxException(string message) : base(message)
        {
        }

        /// <summary>Initializes a new instance of <see cref="RegexSyntaxException"/> with a message and inner exception.</summary>
        public RegexSyntaxException(string message, Exception innerException) : base(message, innerException)
        {
        }

        /// <summary>Initializes a new instance of <see cref="RegexSyntaxException"/> with unsupported flag.</summary>
        public RegexSyntaxException(string message, bool unsupported) : base(message)
        {
            this.Unsupported = unsupported;
        }
    }

    /// <summary>
    /// Counts Unicode code points (scalar values) in the given input string.
    /// </summary>
    /// <param name="input">The string whose code points to count.</param>
    /// <returns>The number of Unicode code points.</returns>
    public static int CountCodePoints(string input)
    {
        ArgumentNullException.ThrowIfNull(input);

        int count = 0;
        for (int i = 0; i < input.Length; i++)
        {
            char cu = input[i];
            if (char.IsHighSurrogate(cu) && i + 1 < input.Length && char.IsLowSurrogate(input[i + 1]))
            {
                i++;
            }

            count++;
        }

        return count;
    }

    /// <summary>
    /// Validates an A2UI regex pattern against maximum pattern length, supported syntax,
    /// and the static linear safety rules.
    /// </summary>
    /// <exception cref="A2UiEvaluationException">
    /// Thrown with appropriate rejection tokens (PATTERN_TOO_LONG, UNSUPPORTED_SYNTAX,
    /// NESTED_QUANTIFIER, OVERLAPPING_ALTERNATION, ADJACENT_OVERLAP, BACKTRACK_BUDGET_EXCEEDED) if invalid.
    /// </exception>
    public static void ValidatePattern(string pattern)
    {
        ArgumentNullException.ThrowIfNull(pattern);

        if (CountCodePoints(pattern) > MaxRegexPatternCodePoints)
        {
            throw new A2UiEvaluationException("Regex pattern exceeds maximum length (PATTERN_TOO_LONG).");
        }

        RegexNode tree;
        try
        {
            tree = ParseRegexSubset(pattern);
        }
        catch (RegexSyntaxException ex)
        {
            throw new A2UiEvaluationException($"Invalid regex syntax (UNSUPPORTED_SYNTAX): {ex.Message}", ex);
        }

        string? rejection = CheckRegexSafety(pattern, tree);
        if (rejection is not null)
        {
            throw new A2UiEvaluationException($"Unsafe regex pattern ({rejection}).");
        }
    }

    /// <summary>
    /// Translates a validated A2UI portable regex pattern to an equivalent .NET ECMAScript Regex pattern.
    /// </summary>
    public static string TranslatePattern(string pattern)
    {
        ArgumentNullException.ThrowIfNull(pattern);

        var sb = new StringBuilder();
        bool inClass = false;

        for (int i = 0; i < pattern.Length; i++)
        {
            char c = pattern[i];
            if (c == '\\')
            {
                if (i + 1 >= pattern.Length)
                {
                    sb.Append('\\');
                    break;
                }

                char next = pattern[i + 1];
                if (next == 'u' && i + 2 < pattern.Length && pattern[i + 2] == '{')
                {
                    int closeIndex = pattern.IndexOf('}', i + 3);
                    if (closeIndex != -1)
                    {
                        string hex = pattern.Substring(i + 3, closeIndex - (i + 3));
                        int cp = int.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                        if (cp > 0xFFFF)
                        {
                            string surrogate = char.ConvertFromUtf32(cp);
                            string escaped = $"\\u{(int)surrogate[0]:X4}\\u{(int)surrogate[1]:X4}";
                            if (inClass)
                            {
                                sb.Append(escaped);
                            }
                            else
                            {
                                sb.Append("(?:" + escaped + ")");
                            }
                        }
                        else
                        {
                            sb.Append($"\\u{cp:X4}");
                        }

                        i = closeIndex;
                        continue;
                    }
                }

                sb.Append('\\');
                sb.Append(next);
                i++;
                continue;
            }

            if (c == '[' && !inClass)
            {
                inClass = true;
                sb.Append(c);
                continue;
            }

            if (c == ']' && inClass)
            {
                inClass = false;
                sb.Append(c);
                continue;
            }

            if (!inClass)
            {
                if (c == '$')
                {
                    sb.Append(@"\z");
                    continue;
                }

                if (c == '.')
                {
                    sb.Append(@"(?:[^\r\n\uD800-\uDFFF]|[\uD800-\uDBFF][\uDC00-\uDFFF])");
                    continue;
                }
            }

            sb.Append(c);
        }

        return sb.ToString();
    }

    /// <summary>
    /// Validates the pattern and checks whether the value matches the pattern under A2UI regex semantics.
    /// If value exceeds <see cref="MaxRegexValueCodePoints"/>, returns false without throwing.
    /// </summary>
    /// <param name="pattern">The regex pattern to test.</param>
    /// <param name="value">The input string to match against.</param>
    /// <returns>True if the pattern matches the value; otherwise false.</returns>
    /// <exception cref="A2UiEvaluationException">Thrown when pattern is invalid or unsafe.</exception>
    public static bool IsMatch(string pattern, string value)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        ArgumentNullException.ThrowIfNull(value);

        ValidatePattern(pattern);

        if (CountCodePoints(value) > MaxRegexValueCodePoints)
        {
            return false;
        }

        Regex regex = GetOrCreateRegex(pattern);
        return regex.IsMatch(value);
    }
}
