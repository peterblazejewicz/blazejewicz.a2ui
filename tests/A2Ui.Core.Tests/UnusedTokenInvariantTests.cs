using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Blazejewicz.A2Ui.TokenGen;

namespace Blazejewicz.A2Ui.Core.Tests;

public sealed partial class UnusedTokenInvariantTests
{
    private static readonly string s_repoRoot = Program.FindRepoRoot()
        ?? throw new InvalidOperationException("Could not locate repository root containing A2Ui.slnx.");

    // Emitted Avalonia keys intentionally not wired in default renderer styles.
    private static readonly HashSet<string> s_avaloniaAllowlist = new(StringComparer.Ordinal)
    {
        "A2UiColorShadowCardBrush",
        "A2UiColorShadowModalBrush",
        "A2UiColorOverlayBackdropBrush",
        "A2UiFontFamilyBase",
        "A2UiStrokeWidthFocus",
        "A2UiFocusOffset",
        "A2UiSpaceXl",
        "A2UiColorFgSecondaryBrush",
        "A2UiFontWeightMedium",
        "A2UiFontWeightRegular",
    };

    // Emitted Blazor CSS properties intentionally reserved for custom catalogs/hosts.
    private static readonly HashSet<string> s_blazorAllowlist = new(StringComparer.Ordinal)
    {
        "--a2ui-color-fg-secondary",
        "--a2ui-space-xl",
    };

    [Fact]
    public void AvaloniaTokens_HaveNoUnallowlistedUnusedKeys_AndNoStaleAllowlistEntries()
    {
        // Arrange
        string tokensPath = Path.Combine(s_repoRoot, "src", "A2Ui.Avalonia", "Themes", "A2UiTokens.axaml");
        string avaloniaRoot = Path.Combine(s_repoRoot, "src", "A2Ui.Avalonia");
        HashSet<string> emitted = ExtractKeys(File.ReadAllText(tokensPath), AvaloniaKeyRegex());
        string consumerSource = ReadRendererSource(
            avaloniaRoot,
            extensions: [".axaml", ".cs"],
            excludedFileNames: ["A2UiTokens.axaml", "A2UiComposerTokens.axaml"]
        );

        // Act
        List<string> unused = [.. emitted
            .Where(key => !Regex.IsMatch(consumerSource, "(?<![A-Za-z0-9])" + Regex.Escape(key) + "(?![A-Za-z0-9])", RegexOptions.CultureInvariant))
            .OrderBy(static key => key, StringComparer.Ordinal)];
        List<string> unallowlisted = [.. unused.Where(key => !s_avaloniaAllowlist.Contains(key))];
        List<string> staleAllowlist = [.. s_avaloniaAllowlist
            .Where(key => !emitted.Contains(key) || !unused.Contains(key, StringComparer.Ordinal))
            .OrderBy(static key => key, StringComparer.Ordinal)];

        // Assert
        Assert.Equal(67, emitted.Count);
        Assert.Equal(57, emitted.Count - unused.Count);
        Assert.True(
            unallowlisted.Count == 0 && staleAllowlist.Count == 0,
            $"Avalonia token usage mismatch (emitted={emitted.Count}, wired={emitted.Count - unused.Count}, unused={unused.Count}).\n"
                + $"Unallowlisted unused: [{string.Join(", ", unallowlisted)}]\n"
                + $"Stale allowlist entries: [{string.Join(", ", staleAllowlist)}]"
        );
    }

    [Fact]
    public void BlazorTokens_HaveNoUnallowlistedUnusedProperties_AndNoStaleAllowlistEntries()
    {
        // Arrange
        string tokensPath = Path.Combine(s_repoRoot, "src", "A2Ui.Blazor", "wwwroot", "css", "a2ui-tokens.css");
        string blazorRoot = Path.Combine(s_repoRoot, "src", "A2Ui.Blazor");
        HashSet<string> emitted = ExtractKeys(File.ReadAllText(tokensPath), CssTokenRegex());
        string consumerSource = ReadRendererSource(
            blazorRoot,
            extensions: [".css", ".razor", ".cs", ".js"],
            excludedFileNames: ["a2ui-tokens.css", "a2ui-composer.css"]
        );

        // Act
        List<string> unused = [.. emitted
            .Where(prop => !Regex.IsMatch(consumerSource, Regex.Escape(prop) + "(?![a-z0-9-])", RegexOptions.CultureInvariant))
            .OrderBy(static prop => prop, StringComparer.Ordinal)];
        List<string> unallowlisted = [.. unused.Where(prop => !s_blazorAllowlist.Contains(prop))];
        List<string> staleAllowlist = [.. s_blazorAllowlist
            .Where(prop => !emitted.Contains(prop) || !unused.Contains(prop, StringComparer.Ordinal))
            .OrderBy(static prop => prop, StringComparer.Ordinal)];

        // Assert
        Assert.Equal(71, emitted.Count);
        Assert.Equal(69, emitted.Count - unused.Count);
        Assert.True(
            unallowlisted.Count == 0 && staleAllowlist.Count == 0,
            $"Blazor CSS token usage mismatch (emitted={emitted.Count}, wired={emitted.Count - unused.Count}, unused={unused.Count}).\n"
                + $"Unallowlisted unused: [{string.Join(", ", unallowlisted)}]\n"
                + $"Stale allowlist entries: [{string.Join(", ", staleAllowlist)}]"
        );
    }

    private static HashSet<string> ExtractKeys(string content, Regex regex)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (Match match in regex.Matches(content))
        {
            keys.Add(match.Groups[1].Value);
        }

        return keys;
    }

    private static string ReadRendererSource(string root, string[] extensions, string[] excludedFileNames)
    {
        var extSet = new HashSet<string>(extensions, StringComparer.OrdinalIgnoreCase);
        var excluded = new HashSet<string>(excludedFileNames, StringComparer.OrdinalIgnoreCase);
        var parts = new List<string>();
        foreach (string file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
                || file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!extSet.Contains(Path.GetExtension(file)) || excluded.Contains(Path.GetFileName(file)))
            {
                continue;
            }

            parts.Add(File.ReadAllText(file));
        }

        return string.Join('\n', parts);
    }

    [GeneratedRegex(@"x:Key=""(A2Ui[A-Za-z0-9]+)""", RegexOptions.CultureInvariant)]
    private static partial Regex AvaloniaKeyRegex();

    [GeneratedRegex(@"(--a2ui-[a-z0-9-]+)\s*:", RegexOptions.CultureInvariant)]
    private static partial Regex CssTokenRegex();
}
