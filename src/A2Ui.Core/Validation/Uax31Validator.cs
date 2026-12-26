using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using Blazejewicz.A2Ui.Core.Messages;

namespace Blazejewicz.A2Ui.Core.Validation;

/// <summary>
/// Validates catalog entity identifiers (components, functions, argument keys, extension keys)
/// against Unicode Standard Annex 31 (UAX 31) and protocol reservation rules.
/// </summary>
public static class Uax31Validator
{
    /// <summary>Returns true if the string matches the UAX 31 identifier pattern (including supplementary-plane runes).</summary>
    public static bool IsValidIdentifier(string? name)
    {
        return !string.IsNullOrEmpty(name) && IsValidNonEmptyIdentifier(name);
    }

    private static bool IsValidNonEmptyIdentifier(string name)
    {
        bool isFirst = true;
        foreach (Rune rune in name.EnumerateRunes())
        {
            if (isFirst)
            {
                if (!IsIdStart(rune))
                {
                    return false;
                }

                isFirst = false;
            }
            else if (!IsIdContinue(rune))
            {
                return false;
            }
        }

        return true;
    }

    internal static bool IsIdStart(Rune rune)
    {
        return rune.Value == '_' || IsIdStartCategory(Rune.GetUnicodeCategory(rune));
    }

    internal static bool IsIdContinue(Rune rune)
    {
        UnicodeCategory category = Rune.GetUnicodeCategory(rune);
        return IsIdStartCategory(category)
            || category is
                UnicodeCategory.NonSpacingMark or
                UnicodeCategory.SpacingCombiningMark or
                UnicodeCategory.DecimalDigitNumber or
                UnicodeCategory.ConnectorPunctuation;
    }

    private static bool IsIdStartCategory(UnicodeCategory category)
    {
        return category is
            UnicodeCategory.UppercaseLetter or
            UnicodeCategory.LowercaseLetter or
            UnicodeCategory.TitlecaseLetter or
            UnicodeCategory.ModifierLetter or
            UnicodeCategory.OtherLetter or
            UnicodeCategory.LetterNumber;
    }

    /// <summary>Validates that the given identifier adheres to UAX 31 syntax.</summary>
    /// <exception cref="A2UiMessageValidationException">Thrown if invalid.</exception>
    public static void ValidateIdentifier([NotNull] string? name, string fieldName = "Identifier")
    {
        if (string.IsNullOrEmpty(name))
        {
            throw new A2UiMessageValidationException($"{fieldName} cannot be empty. [{A2UiErrorCodes.ValidationFailed}]");
        }

        if (!IsValidNonEmptyIdentifier(name))
        {
            throw new A2UiMessageValidationException(
                $"{fieldName} '{name}' does not conform to UAX 31 identifier syntax. [{A2UiErrorCodes.ValidationFailed}]"
            );
        }
    }

    /// <summary>
    /// Validates a catalog-defined component name.
    /// Conforms to UAX 31 and rejects the reserved keyword "Surface".
    /// </summary>
    public static void ValidateComponentName(string? componentName)
    {
        ValidateIdentifier(componentName, "Component name");

        if (string.Equals(componentName, "Surface", StringComparison.Ordinal))
        {
            throw new A2UiMessageValidationException(
                $"Component name 'Surface' is reserved and cannot be defined as a catalog component. [{A2UiErrorCodes.ValidationFailed}]"
            );
        }
    }

    private static readonly FrozenSet<string> s_officialExtensions = FrozenSet.ToFrozenSet(
        [
            "a2ui_telemetry",
            "a2ui_experimental",
            "a2ui_theme",
        ],
        StringComparer.Ordinal
    );

    /// <summary>
    /// Validates a metadata extension key.
    /// Conforms to UAX 31 and rejects custom keys prefixed with "a2ui_".
    /// </summary>
    public static void ValidateExtensionKey(string? key)
    {
        ValidateIdentifier(key, "Extension key");

        if (key.StartsWith("a2ui_", StringComparison.Ordinal) && !s_officialExtensions.Contains(key))
        {
            throw new A2UiMessageValidationException(
                $"Extension key '{key}' starts with reserved prefix 'a2ui_'. [{A2UiErrorCodes.InvalidReservedKey}]"
            );
        }
    }
}
