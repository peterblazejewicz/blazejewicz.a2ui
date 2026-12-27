using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Blazejewicz.A2Ui.TokenGen;

/// <summary>
/// Parses, validates, and resolves the bounded W3C DTCG 2025.10 design-token JSON subset.
/// </summary>
public static partial class TokenParser
{
    private const string ModesExtensionKey = "a2ui.modes";
    private const string AliasModeLight = "light";
    private const string AliasModeDark = "dark";

    /// <summary>Parses a JSON token file from disk.</summary>
    /// <param name="fullPath">Absolute or relative file path.</param>
    /// <param name="role">Whether the file is a base theme or an overlay.</param>
    /// <param name="sourcePath">Repository-relative path used in error diagnostics.</param>
    /// <returns>The parsed <see cref="DesignTokenDocument"/>.</returns>
    public static DesignTokenDocument ParseFile(string fullPath, TokenDocumentRole role, string sourcePath)
    {
        string json = File.ReadAllText(fullPath);
        return ParseJson(json, role, sourcePath);
    }

    /// <summary>Parses a JSON token string.</summary>
    /// <param name="json">UTF-8 JSON content.</param>
    /// <param name="role">Whether the document is a base theme or an overlay.</param>
    /// <param name="sourcePath">Logical source path used in error diagnostics.</param>
    /// <returns>The parsed <see cref="DesignTokenDocument"/>.</returns>
    public static DesignTokenDocument ParseJson(string json, TokenDocumentRole role, string sourcePath)
    {
        using JsonDocument doc = JsonDocument.Parse(
            json,
            new JsonDocumentOptions
            {
                AllowTrailingCommas = false,
                CommentHandling = JsonCommentHandling.Disallow,
            }
        );

        if (doc.RootElement.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidOperationException($"{sourcePath}: root JSON value must be an object.");
        }

        List<TokenDefinition> tokens = [];
        HashSet<string> seenPaths = new(StringComparer.Ordinal);
        WalkGroup(doc.RootElement, prefix: string.Empty, inheritedType: null, sourcePath, tokens, seenPaths);

        if (tokens.Count == 0)
        {
            throw new InvalidOperationException($"{sourcePath}: token document contains no token definitions.");
        }

        return new DesignTokenDocument(role, sourcePath, tokens);
    }

    /// <summary>Resolves aliases, validates mode pairs and overlay constraints, and returns concrete tokens.</summary>
    /// <param name="document">The document to resolve.</param>
    /// <param name="baseDocument">Base document required when resolving an overlay document.</param>
    /// <returns>Resolved tokens in deterministic source traversal order.</returns>
    public static IReadOnlyList<ResolvedToken> Resolve(DesignTokenDocument document, DesignTokenDocument? baseDocument)
    {
        ArgumentNullException.ThrowIfNull(document);

        if (document.Role == TokenDocumentRole.Overlay && baseDocument is null)
        {
            throw new InvalidOperationException($"{document.SourcePath}: overlay resolution requires a base token document.");
        }

        Dictionary<string, TokenDefinition> localMap = BuildTokenMap(document);
        Dictionary<string, TokenDefinition>? baseMap = baseDocument is null ? null : BuildTokenMap(baseDocument);

        if (document.Role == TokenDocumentRole.Overlay && baseMap is not null)
        {
            foreach (TokenDefinition token in document.Tokens)
            {
                if (!baseMap.TryGetValue(token.Path, out TokenDefinition? baseToken))
                {
                    throw new InvalidOperationException($"{document.SourcePath}: overlay token '{token.Path}' does not exist in base document.");
                }

                if (baseToken.Type != token.Type)
                {
                    throw new InvalidOperationException(
                        $"{document.SourcePath}: overlay token '{token.Path}' has type '{token.Type}', expected '{baseToken.Type}'."
                    );
                }
            }
        }

        List<ResolvedToken> resolved = new(document.Tokens.Count);
        foreach (TokenDefinition token in document.Tokens)
        {
            ResolvedValue lightValue;
            ResolvedValue darkValue;
            bool isModeAware = token.Modes is not null;

            if (token.Modes is { } modes)
            {
                lightValue = ResolveElement(token.Path, token.Type, modes.Light, AliasModeLight, document.SourcePath, localMap, baseMap, []);
                darkValue = ResolveElement(token.Path, token.Type, modes.Dark, AliasModeDark, document.SourcePath, localMap, baseMap, []);

                ResolvedValue defaultValue = ResolveElement(
                    token.Path,
                    token.Type,
                    token.DefaultValue,
                    AliasModeLight,
                    document.SourcePath,
                    localMap,
                    baseMap,
                    []
                );
                if (!defaultValue.Equals(lightValue))
                {
                    throw new InvalidOperationException(
                        $"{document.SourcePath}: token '{token.Path}' $value must match $extensions[\"{ModesExtensionKey}\"].light."
                    );
                }
            }
            else
            {
                lightValue = ResolveElement(
                    token.Path,
                    token.Type,
                    token.DefaultValue,
                    AliasModeLight,
                    document.SourcePath,
                    localMap,
                    baseMap,
                    []
                );
                darkValue = lightValue;
            }

            resolved.Add(
                new ResolvedToken(
                    token.Path,
                    token.Type,
                    ToCssName(token.Path),
                    ToAvaloniaKey(token.Path, token.Type),
                    isModeAware,
                    lightValue,
                    darkValue
                )
            );
        }

        return resolved;
    }

    internal static string ToCssName(string path) =>
        "--a2ui-" + CssSegmentSplitRegex().Replace(path, "$1-$2").Replace('.', '-').ToLowerInvariant();

    internal static string ToAvaloniaKey(string path, TokenType type)
    {
        string[] parts = path.Split(['.', '-'], StringSplitOptions.RemoveEmptyEntries);
        string pascal = string.Concat(parts.Select(CapitalizeFirstLetter));
        return type == TokenType.Color ? $"A2Ui{pascal}Brush" : $"A2Ui{pascal}";
    }

    private static string CapitalizeFirstLetter(string segment)
    {
        for (int i = 0; i < segment.Length; i++)
        {
            if (char.IsLetter(segment[i]))
            {
                return string.Concat(segment.AsSpan(0, i), char.ToUpperInvariant(segment[i]).ToString(), segment.AsSpan(i + 1));
            }
        }

        return segment;
    }

    private static void EnsureNoDuplicateProperties(JsonElement obj, string context, string sourcePath)
    {
        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach (JsonProperty prop in obj.EnumerateObject())
        {
            if (!seen.Add(prop.Name))
            {
                throw new InvalidOperationException($"{sourcePath}: duplicate property '{prop.Name}' at '{context}'.");
            }
        }
    }

    private static Dictionary<string, TokenDefinition> BuildTokenMap(DesignTokenDocument document)
    {
        Dictionary<string, TokenDefinition> map = new(document.Tokens.Count, StringComparer.Ordinal);
        foreach (TokenDefinition token in document.Tokens)
        {
            if (!map.TryAdd(token.Path, token))
            {
                throw new InvalidOperationException($"{document.SourcePath}: duplicate token path '{token.Path}'.");
            }
        }

        return map;
    }

    private static void WalkGroup(
        JsonElement obj,
        string prefix,
        TokenType? inheritedType,
        string sourcePath,
        List<TokenDefinition> tokens,
        HashSet<string> seenPaths
    )
    {
        string groupContext = prefix.Length == 0 ? "<root>" : prefix;
        EnsureNoDuplicateProperties(obj, groupContext, sourcePath);

        TokenType? groupType = inheritedType;
        if (obj.TryGetProperty("$type", out JsonElement typeElement))
        {
            groupType = ParseType(typeElement, groupContext, sourcePath);
        }

        foreach (JsonProperty property in obj.EnumerateObject())
        {
            if (property.Name.StartsWith('$'))
            {
                continue;
            }

            string path = prefix.Length == 0 ? property.Name : $"{prefix}.{property.Name}";
            if (property.Value.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidOperationException($"{sourcePath}: '{path}' must be a JSON object.");
            }

            if (property.Value.TryGetProperty("$value", out JsonElement valueElement))
            {
                EnsureNoDuplicateProperties(property.Value, path, sourcePath);
                foreach (JsonProperty child in property.Value.EnumerateObject())
                {
                    if (!child.Name.StartsWith('$'))
                    {
                        throw new InvalidOperationException($"{sourcePath}: token '{path}' cannot contain both $value and child key '{child.Name}'.");
                    }
                }

                TokenType? tokenType = groupType;
                if (property.Value.TryGetProperty("$type", out JsonElement tokenTypeElement))
                {
                    tokenType = ParseType(tokenTypeElement, path, sourcePath);
                }

                if (tokenType is null)
                {
                    throw new InvalidOperationException($"{sourcePath}: token '{path}' is missing $type (no group $type inherited).");
                }

                ModeValues? modes = ParseModes(property.Value, path, sourcePath);
                string? description = null;
                if (property.Value.TryGetProperty("$description", out JsonElement descElement))
                {
                    if (descElement.ValueKind != JsonValueKind.String)
                    {
                        throw new InvalidOperationException($"{sourcePath}: token '{path}' $description must be a string.");
                    }

                    description = descElement.GetString();
                }

                if (!seenPaths.Add(path))
                {
                    throw new InvalidOperationException($"{sourcePath}: duplicate token path '{path}'.");
                }

                tokens.Add(new TokenDefinition(path, tokenType.Value, valueElement.Clone(), modes, description));
            }
            else
            {
                WalkGroup(property.Value, path, groupType, sourcePath, tokens, seenPaths);
            }
        }
    }

    private static TokenType ParseType(JsonElement element, string path, string sourcePath)
    {
        if (element.ValueKind != JsonValueKind.String)
        {
            throw new InvalidOperationException($"{sourcePath}: $type at '{path}' must be a string.");
        }

        string raw = element.GetString() ?? string.Empty;
        return raw switch
        {
            "color" => TokenType.Color,
            "dimension" => TokenType.Dimension,
            "fontFamily" => TokenType.FontFamily,
            "fontWeight" => TokenType.FontWeight,
            "number" => TokenType.Number,
            _ => throw new InvalidOperationException($"{sourcePath}: unsupported $type '{raw}' at '{path}'."),
        };
    }

    private static ModeValues? ParseModes(JsonElement tokenObject, string path, string sourcePath)
    {
        if (!tokenObject.TryGetProperty("$extensions", out JsonElement extensions))
        {
            return null;
        }

        if (extensions.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidOperationException($"{sourcePath}: token '{path}' $extensions must be an object.");
        }

        EnsureNoDuplicateProperties(extensions, $"{path}.$extensions", sourcePath);

        if (!extensions.TryGetProperty(ModesExtensionKey, out JsonElement modes))
        {
            return null;
        }

        if (modes.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidOperationException($"{sourcePath}: token '{path}' $extensions[\"{ModesExtensionKey}\"] must be an object.");
        }

        EnsureNoDuplicateProperties(modes, $"{path}.$extensions[\"{ModesExtensionKey}\"]", sourcePath);

        JsonElement? light = null;
        JsonElement? dark = null;
        foreach (JsonProperty prop in modes.EnumerateObject())
        {
            switch (prop.Name)
            {
                case AliasModeLight:
                    light = prop.Value.Clone();
                    break;
                case AliasModeDark:
                    dark = prop.Value.Clone();
                    break;
                default:
                    throw new InvalidOperationException(
                        $"{sourcePath}: token '{path}' has unexpected mode key '{prop.Name}' (only 'light' and 'dark' are allowed)."
                    );
            }
        }

        if (light is null || dark is null)
        {
            throw new InvalidOperationException(
                $"{sourcePath}: token '{path}' $extensions[\"{ModesExtensionKey}\"] must define both 'light' and 'dark'."
            );
        }

        return new ModeValues(light.Value, dark.Value);
    }

    private static ResolvedValue ResolveElement(
        string currentPath,
        TokenType expectedType,
        JsonElement element,
        string mode,
        string sourcePath,
        Dictionary<string, TokenDefinition> localMap,
        Dictionary<string, TokenDefinition>? baseMap,
        List<string> stack
    )
    {
        if (element.ValueKind == JsonValueKind.String)
        {
            string raw = element.GetString() ?? string.Empty;
            if (raw.StartsWith('{') || raw.EndsWith('}'))
            {
                Match match = AliasRegex().Match(raw);
                if (!match.Success)
                {
                    throw new InvalidOperationException($"{sourcePath}: token '{currentPath}' has malformed alias '{raw}'.");
                }

                string targetPath = match.Groups[1].Value;
                string cycleKey = $"{currentPath}:{mode}";
                if (stack.Contains(cycleKey, StringComparer.Ordinal))
                {
                    throw new InvalidOperationException(
                        $"{sourcePath}: cyclic alias detected: {string.Join(" -> ", stack)} -> {cycleKey}."
                    );
                }

                if (!localMap.TryGetValue(targetPath, out TokenDefinition? target)
                    && (baseMap is null || !baseMap.TryGetValue(targetPath, out target)))
                {
                    throw new InvalidOperationException(
                        $"{sourcePath}: token '{currentPath}' references unresolved alias '{{{targetPath}}}'."
                    );
                }

                if (target.Type != expectedType)
                {
                    throw new InvalidOperationException(
                        $"{sourcePath}: token '{currentPath}' ({expectedType}) aliases '{targetPath}' ({target.Type})."
                    );
                }

                JsonElement nextElement = target.Modes is { } targetModes
                    ? (mode == AliasModeDark ? targetModes.Dark : targetModes.Light)
                    : target.DefaultValue;

                stack.Add(cycleKey);
                ResolvedValue result = ResolveElement(target.Path, expectedType, nextElement, mode, sourcePath, localMap, baseMap, stack);
                stack.RemoveAt(stack.Count - 1);
                return result;
            }
        }

        return ParseLiteral(expectedType, element, currentPath, sourcePath);
    }

    private static ResolvedValue ParseLiteral(TokenType type, JsonElement element, string path, string sourcePath) =>
        type switch
        {
            TokenType.Color => ParseColor(element, path, sourcePath),
            TokenType.Dimension => ParseDimension(element, path, sourcePath),
            TokenType.FontFamily => ParseFontFamily(element, path, sourcePath),
            TokenType.FontWeight => ParseFontWeight(element, path, sourcePath),
            TokenType.Number => ParseNumber(element, path, sourcePath),
            _ => throw new InvalidOperationException($"{sourcePath}: unsupported type '{type}' at '{path}'."),
        };

    private static ColorValue ParseColor(JsonElement element, string path, string sourcePath)
    {
        if (element.ValueKind != JsonValueKind.String)
        {
            throw new InvalidOperationException($"{sourcePath}: color token '{path}' must be an sRGB hex string (#rrggbb or #rrggbbaa).");
        }

        string hex = element.GetString() ?? string.Empty;
        if (!HexColorRegex().IsMatch(hex))
        {
            throw new InvalidOperationException(
                $"{sourcePath}: color token '{path}' has invalid value '{hex}' (expected #rrggbb or #rrggbbaa)."
            );
        }

        byte r = byte.Parse(hex.AsSpan(1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        byte g = byte.Parse(hex.AsSpan(3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        byte b = byte.Parse(hex.AsSpan(5, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        byte a = hex.Length == 9
            ? byte.Parse(hex.AsSpan(7, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture)
            : byte.MaxValue;

        return new ColorValue(r, g, b, a);
    }

    private static DimensionValue ParseDimension(JsonElement element, string path, string sourcePath)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidOperationException(
                $"{sourcePath}: dimension token '{path}' must be an object with 'value' and 'unit' ('px' or 'rem')."
            );
        }

        double? value = null;
        string? unit = null;
        EnsureNoDuplicateProperties(element, path, sourcePath);
        foreach (JsonProperty prop in element.EnumerateObject())
        {
            switch (prop.Name)
            {
                case "value":
                    if (prop.Value.ValueKind != JsonValueKind.Number || !prop.Value.TryGetDouble(out double parsed) || !double.IsFinite(parsed))
                    {
                        throw new InvalidOperationException($"{sourcePath}: dimension token '{path}' value must be a finite number.");
                    }

                    value = parsed;
                    break;
                case "unit":
                    if (prop.Value.ValueKind != JsonValueKind.String)
                    {
                        throw new InvalidOperationException($"{sourcePath}: dimension token '{path}' unit must be 'px' or 'rem'.");
                    }

                    unit = prop.Value.GetString();
                    break;
                default:
                    throw new InvalidOperationException($"{sourcePath}: dimension token '{path}' has unexpected property '{prop.Name}'.");
            }
        }

        if (value is null || unit is not ("px" or "rem"))
        {
            throw new InvalidOperationException(
                $"{sourcePath}: dimension token '{path}' must specify numeric 'value' and 'unit' ('px' or 'rem')."
            );
        }

        return new DimensionValue(value.Value, unit);
    }

    private static FontFamilyValue ParseFontFamily(JsonElement element, string path, string sourcePath)
    {
        if (element.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidOperationException($"{sourcePath}: fontFamily token '{path}' must be a non-empty array of strings.");
        }

        List<string> families = [];
        foreach (JsonElement item in element.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String)
            {
                throw new InvalidOperationException($"{sourcePath}: fontFamily token '{path}' entries must be strings.");
            }

            string family = item.GetString() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(family))
            {
                throw new InvalidOperationException($"{sourcePath}: fontFamily token '{path}' contains an empty font name.");
            }

            if (family.Any(char.IsControl)
                || family.IndexOfAny([';', '{', '}', '\\', '"']) >= 0
                || family.Contains("//", StringComparison.Ordinal)
                || family.Contains("data:", StringComparison.OrdinalIgnoreCase)
                || family.Contains("http:", StringComparison.OrdinalIgnoreCase)
                || family.Contains("https:", StringComparison.OrdinalIgnoreCase)
                || family.Contains("url(", StringComparison.OrdinalIgnoreCase)
                || family.Contains("@import", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"{sourcePath}: fontFamily token '{path}' entry '{family}' contains disallowed characters or external font references."
                );
            }

            families.Add(family);
        }

        if (families.Count == 0)
        {
            throw new InvalidOperationException($"{sourcePath}: fontFamily token '{path}' must contain at least one font name.");
        }

        return new FontFamilyValue(families);
    }

    private static FontWeightValue ParseFontWeight(JsonElement element, string path, string sourcePath)
    {
        if (element.ValueKind != JsonValueKind.Number || !element.TryGetInt32(out int weight)
            || weight < 100 || weight > 900 || weight % 100 != 0)
        {
            throw new InvalidOperationException(
                $"{sourcePath}: fontWeight token '{path}' must be an integer multiple of 100 between 100 and 900."
            );
        }

        return new FontWeightValue(weight);
    }

    private static NumberValue ParseNumber(JsonElement element, string path, string sourcePath)
    {
        if (element.ValueKind != JsonValueKind.Number || !element.TryGetDouble(out double value) || !double.IsFinite(value))
        {
            throw new InvalidOperationException($"{sourcePath}: number token '{path}' must be a finite JSON number.");
        }

        return new NumberValue(value);
    }

    [GeneratedRegex(@"^\{([a-zA-Z0-9-]+(?:\.[a-zA-Z0-9-]+)*)\}\z")]
    private static partial Regex AliasRegex();

    [GeneratedRegex(@"^#[0-9a-fA-F]{6}([0-9a-fA-F]{2})?\z")]
    private static partial Regex HexColorRegex();

    [GeneratedRegex(@"([a-z0-9])([A-Z])")]
    private static partial Regex CssSegmentSplitRegex();
}
